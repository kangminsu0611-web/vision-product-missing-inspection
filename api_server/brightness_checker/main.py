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
    x: float
    y: float
    width: float
    height: float
    rgb_min: int
    rgb_max: int
    is_selected: bool = True
    # 채도값 추가
    sat_threshold: float = 30.0


class BrightnessInspectionRequest(BaseModel):
    """Brightness 검사 요청"""
    inspection_id: int
    test_image_path: str  # 테스트 이미지 경로 (컬러 이미지 필요)
    roi_settings: List[ROISetting]  # ROI 설정 리스트


class ROIResult(BaseModel):
    """ROI별 검사 결과"""
    roi_id: Optional[int] = None
    name: str
    result: str  # "OK" or "NG"
    position: Dict  # {"x": int, "y": int, "width": int, "height": int}
    # 실제 채도값 추가
    mean_sat: float
    message: str


class BrightnessInspectionResponse(BaseModel):
    """Brightness 검사 응답"""
    inspection_id: int
    roi_results: List[ROIResult]
    final_result: str  # "OK" or "NG"
    result_image_path: Optional[str] = None


def load_image_from_path(image_path: str, color: bool = True) -> Optional[np.ndarray]:
    """파일 경로에서 이미지 로드 (한글 경로 지원)"""
    try:
        flags = cv2.IMREAD_COLOR if color else cv2.IMREAD_GRAYSCALE
        img = cv2.imread(image_path, flags)
        
        if img is None:
            # 한글 경로 처리
            img_array = np.fromfile(image_path, np.uint8)
            img = cv2.imdecode(img_array, flags)
        
        return img
    except Exception as e:
        print(f"이미지 로드 오류: {image_path}, {e}")
        return None
    

def sanitize(value):
    """[중요] NumPy 데이터를 순수 Python float로 변환 (에러 방지용)"""
    try:
        if hasattr(value, 'item'):
            return float(value.item())
        return float(value)
    except:
        return 0.0
    
# =============================================================================


def run_brightness_for_roi(image_bgr: np.ndarray, roi: ROISetting) -> Optional[ROIResult]:
    """ROI별 Brightness 검사"""
    try:
        x = int(roi.x)
        y = int(roi.y)
        w = int(roi.width)
        h = int(roi.height)
        
        # 경계 체크
        x1 = max(0, x)
        y1 = max(0, y)
        x2 = min(image_bgr.shape[1], x + w)
        y2 = min(image_bgr.shape[0], y + h)
        
        if x2 <= x1 or y2 <= y1:
            return None
        
        # ROI 추출 (단순 슬라이싱)
        patch = image_bgr[y1:y2, x1:x2]
        if patch is None or patch.size == 0:
            return None
        
        # RGB 채널 분리
        b, g, r = cv2.split(patch)
        
        # RGB 평균값 계산
        mean_r = float(np.mean(r))
        mean_g = float(np.mean(g))
        mean_b = float(np.mean(b))
        
        # 휘도(Luminance) 계산: ITU-R BT.601 표준 가중 평균 사용
        # 인간의 눈이 인지하는 밝기를 더 정확하게 반영
        # 가중치: R=0.299, G=0.587, B=0.114 (초록이 밝기 인지에 가장 큰 영향)
        mean_rgb = 0.299 * mean_r + 0.587 * mean_g + 0.114 * mean_b
        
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



def run_color_inspection(image_bgr: np.ndarray, roi: ROISetting) -> Optional[ROIResult]:
    try:
        # [Step 1] 좌표 변환
        # 안전하게 정수로 변환하여 소수점 문제 원천 봉쇄
        x = int(sanitize(roi.x))
        y = int(sanitize(roi.y))
        width = int(sanitize(roi.width))
        height = int(sanitize(roi.height))
        
        # 경계 체크: 좌표가 이미지 밖인지 확인
        if x < 0 or y < 0 or x + width > image_bgr.shape[1] or y + height > image_bgr.shape[0]:
            return None
            
        # [Step 2] 이미지 자르기 (ROI Slicing)
        patch = image_bgr[y:y+height, x:x+width]
        
        # 잘라낸 게 없으면(좌표 오류 등) 중단
        if patch is None or patch.size == 0:
            return None

        # [Step 3] 핵심: 색상(채도) 추출
        # BGR 이미지를 HSV로 변환
        hsv = cv2.cvtColor(patch, cv2.COLOR_BGR2HSV)
        
        # H, S, V 채널 중 S(채도)만 뽑아냄
        # S값이 높을수록 "색깔이 진하다(유채색)"는 뜻
        h, s, v = cv2.split(hsv)
        
        # [Step 4] 수치화 (평균 계산)
        # S채널의 평균값을 구함 -> 이것이 우리의 '판정 점수'가 됨
        raw_sat = np.mean(s)
        print("[명도 체크] raw_sat : ", raw_sat)
        mean_sat = sanitize(raw_sat) # float 변환으로 안전하게
        print("[명도 체크] mean_sat : ", mean_sat)
        print("[명도 체크] mean_sat=round(mean_sat, 2) : ", round(mean_sat, 2))

        # [Step 5] 판정 (Thresholding)
        # 기준값(sat_threshold)보다 높으면 제품 감지(OK)
        rgb_min = roi.rgb_min
        rgb_max = roi.rgb_max
        result = 'OK' if (rgb_min <= mean_sat <= rgb_max) else 'NG'
        msg = f"No Message"
        
        # if mean_sat > roi.sat_threshold:
        #     result = "OK"
        #     msg = f"Color Detected (Sat: {mean_sat:.1f})"
        # else:
        #     result = "NG"
        #     msg = f"Low Saturation (Sat: {mean_sat:.1f})"

        # 결과 포장해서 반환
        return ROIResult(
            roi_id=roi.roi_id,
            name=roi.name,
            result=result,
            mean_sat=round(mean_sat, 2), # 소수점 2자리로 깔끔하게
            message=msg,
            position={"x": x, "y": y, "width": width, "height": height}
        )

    except Exception as e:
        print(f"Logic Error: {e}")
        return None



from result_image_generator import generate_result_image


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
            
            roi_result = run_color_inspection(test_image_bgr, roi_setting)
            if roi_result is not None:
                roi_results.append(roi_result)
        
        # 최종 판정 (모든 ROI가 OK면 최종 OK)
        final_result = 'OK' if all(r.result == 'OK' for r in roi_results) else 'NG'
        
        # 테스트 실행을 위한 결과 이미지 생성
        result_image_path = None
        try:
            result_image_path = generate_result_image(
                test_image_path=request.test_image_path,
                roi_results=roi_results,
                final_result=final_result
            )
        except Exception as e:
            print(f"[brightness_checker] 결과 이미지 생성 실패: {e}")
        
        return BrightnessInspectionResponse(
            inspection_id=request.inspection_id,
            roi_results=roi_results,
            final_result=final_result,
            result_image_path=result_image_path
        )
        
    except HTTPException:
        raise
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"검사 실행 중 오류 발생: {str(e)}")


@app.get("/")
async def read_root():
    return {"service": "brightness_checker", "status": "running"}
