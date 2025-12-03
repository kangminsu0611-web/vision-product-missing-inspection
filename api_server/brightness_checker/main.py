from fastapi import FastAPI, HTTPException
from pydantic import BaseModel
from typing import List, Optional, Dict
import cv2
import numpy as np

app = FastAPI()


class ROISetting(BaseModel):
    """ROI 설정 정보"""
    roi_id: Optional[int] = None
    name: str
    x: int
    y: int
    width: int
    height: int
    rgb_min: float = 0.0
    rgb_max: float = 60.0
    is_selected: bool = True


class BrightnessInspectionRequest(BaseModel):
    """Brightness 검사 요청"""
    inspection_id: int
    test_image_path: str  # 테스트 이미지 경로 (컬러 이미지 필요)
    roi_settings: List[ROISetting]  # ROI 설정 리스트
    parameters: Optional[Dict] = None


class ROIResult(BaseModel):
    """ROI별 검사 결과"""
    roi_id: Optional[int] = None
    name: str
    mean_rgb: float
    mean_r: float
    mean_g: float
    mean_b: float
    result: str  # "OK" or "NG"
    position: Dict  # {"x": int, "y": int, "width": int, "height": int}


class BrightnessInspectionResponse(BaseModel):
    """Brightness 검사 응답"""
    inspection_id: int
    roi_results: List[ROIResult]
    final_result: str  # "OK" or "NG"
    result_image_path: Optional[str] = None


def load_image_from_path(image_path: str, color: bool = True) -> Optional[np.ndarray]:
    """파일 경로에서 이미지 로드"""
    try:
        # 컬러 이미지 로드
        if color:
            img = cv2.imread(image_path, cv2.IMREAD_COLOR)
            if img is None:
                # 한글 경로 처리 시도
                img_array = np.fromfile(image_path, np.uint8)
                img = cv2.imdecode(img_array, cv2.IMREAD_COLOR)
        else:
            img = cv2.imread(image_path, cv2.IMREAD_GRAYSCALE)
            if img is None:
                img_array = np.fromfile(image_path, np.uint8)
                img = cv2.imdecode(img_array, cv2.IMREAD_GRAYSCALE)
        return img
    except Exception as e:
        print(f"이미지 로드 오류: {image_path}, {e}")
        return None


def run_brightness_for_roi(image_bgr: np.ndarray, roi: ROISetting) -> Optional[ROIResult]:
    """ROI별 Brightness 검사 (EX 파일의 _run_brightness_for_roi 로직)"""
    try:
        x, y, w, h = roi.x, roi.y, roi.width, roi.height
        h_img, w_img = image_bgr.shape[:2]
        
        if y + h > h_img or x + w > w_img:
            return None
        
        # ROI 자르기
        patch = image_bgr[y:y+h, x:x+w]
        
        # RGB 채널 분리
        b, g, r = cv2.split(patch)
        
        # RGB 평균값 계산
        mean_r = float(np.mean(r))
        mean_g = float(np.mean(g))
        mean_b = float(np.mean(b))
        mean_rgb = (mean_r + mean_g + mean_b) / 3.0
        
        # ROI별 RGB 범위 판정
        rgb_min = roi.rgb_min
        rgb_max = roi.rgb_max
        result = 'OK' if (rgb_min <= mean_rgb <= rgb_max) else 'NG'
        
        return ROIResult(
            roi_id=roi.roi_id,
            name=roi.name,
            mean_rgb=mean_rgb,
            mean_r=mean_r,
            mean_g=mean_g,
            mean_b=mean_b,
            result=result,
            position={"x": x, "y": y, "width": w, "height": h}
        )
    except Exception as e:
        print(f"Brightness 검사 오류: {e}")
        return None


@app.post("/inspect", response_model=BrightnessInspectionResponse)
async def inspect_brightness(request: BrightnessInspectionRequest):
    """Brightness 검사 실행"""
    try:
        # 테스트 이미지 로드 (컬러 이미지)
        test_image_bgr = load_image_from_path(request.test_image_path, color=True)
        if test_image_bgr is None:
            raise HTTPException(status_code=400, detail=f"테스트 이미지를 로드할 수 없습니다: {request.test_image_path}")
        
        # ROI별 검사 수행
        roi_results = []
        for roi_setting in request.roi_settings:
            # 선택된 ROI만 검사
            if not roi_setting.is_selected:
                continue
            
            roi_result = run_brightness_for_roi(test_image_bgr, roi_setting)
            if roi_result is not None:
                roi_results.append(roi_result)
        
        # 최종 판정 (모든 ROI가 OK면 최종 OK)
        final_result = 'OK' if all(r.result == 'OK' for r in roi_results) else 'NG'
        
        return BrightnessInspectionResponse(
            inspection_id=request.inspection_id,
            roi_results=roi_results,
            final_result=final_result
        )
        
    except HTTPException:
        raise
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"검사 실행 중 오류 발생: {str(e)}")


@app.get("/")
async def read_root():
    return {"service": "brightness_checker", "status": "running"}
