from fastapi import FastAPI, HTTPException, Request
from pydantic import BaseModel
from typing import List, Optional, Dict
import cv2
import numpy as np

app = FastAPI()


class ROISetting(BaseModel):
    """ROI 설정 정보"""
    roi_id: Optional[int] = None
    name: str
    x: float  # 테스트 이미지용 좌표 (보정된 좌표)
    y: float
    width: float
    height: float
    # 원본 좌표 (템플릿 이미지용) - 없으면 x, y 사용
    orig_x: Optional[float] = None
    orig_y: Optional[float] = None
    orig_width: Optional[float] = None
    orig_height: Optional[float] = None
    ok_min: Optional[float] = None
    ok_max: Optional[float] = None
    threshold: Optional[float] = None
    is_selected: bool = True


class PatternInspectionRequest(BaseModel):
    """패턴 검사 요청"""
    inspection_id: int
    template_image_path: str  # 템플릿 이미지 경로
    test_image_path: str  # 테스트 이미지 경로
    roi_settings: List[ROISetting]  # ROI 설정 리스트


class ROIResult(BaseModel):
    """ROI별 검사 결과"""
    roi_id: Optional[int] = None
    name: str
    score: float
    result: str  # "OK" or "NG"
    position: Dict  # {"x": int, "y": int, "width": int, "height": int}


class PatternInspectionResponse(BaseModel):
    """패턴 검사 응답"""
    inspection_id: int
    roi_results: List[ROIResult]
    final_result: str  # "OK" or "NG"
    result_image_path: Optional[str] = None


def preprocess_image(img: np.ndarray) -> np.ndarray:
    """이미지 전처리 (EX 파일의 _preprocess_image 로직)"""
    try:
        # 1. 노이즈 제거 (가우시안 블러)
        blurred = cv2.GaussianBlur(img, (3, 3), 0)
        
        # 2. CLAHE (Contrast Limited Adaptive Histogram Equalization) 적용
        clahe = cv2.createCLAHE(clipLimit=3.0, tileGridSize=(8, 8))
        enhanced = clahe.apply(blurred)
        
        # 3. 대비 향상 (적응적)
        mean_val = np.mean(enhanced)
        if mean_val < 100:  # 어두운 이미지
            enhanced = cv2.convertScaleAbs(enhanced, alpha=1.3, beta=20)
        elif mean_val > 180:  # 밝은 이미지
            enhanced = cv2.convertScaleAbs(enhanced, alpha=1.1, beta=5)
        else:  # 일반적인 이미지
            enhanced = cv2.convertScaleAbs(enhanced, alpha=1.2, beta=10)
        
        # 4. 샤프닝 적용 (엣지 강화)
        kernel = np.array([[-1, -1, -1], [-1, 9, -1], [-1, -1, -1]])
        sharpened = cv2.filter2D(enhanced, -1, kernel)
        enhanced = cv2.addWeighted(enhanced, 0.7, sharpened, 0.3, 0)
        
        # 5. 히스토그램 스트레칭
        enhanced = cv2.normalize(enhanced, None, 0, 255, cv2.NORM_MINMAX)
        
        return enhanced
    except Exception:
        return img


def similarity_template_matching(template: np.ndarray, test_roi: np.ndarray) -> float:
    """템플릿 매칭 유사도 계산"""
    try:
        # 크기 정규화
        if template.shape[0] > test_roi.shape[0] or template.shape[1] > test_roi.shape[1]:
            scale = min(test_roi.shape[0] / template.shape[0], test_roi.shape[1] / template.shape[1])
            new_w = max(1, int(template.shape[1] * scale))
            new_h = max(1, int(template.shape[0] * scale))
            template = cv2.resize(template, (new_w, new_h))
        
        # 여러 매칭 방법 시도
        methods = [cv2.TM_CCOEFF_NORMED, cv2.TM_CCORR_NORMED, cv2.TM_SQDIFF_NORMED]
        scores = []
        
        for method in methods:
            res = cv2.matchTemplate(test_roi, template, method)
            if method == cv2.TM_SQDIFF_NORMED:
                score = 1.0 - float(cv2.minMaxLoc(res)[0])
            else:
                score = float(cv2.minMaxLoc(res)[1])
            scores.append(max(0.0, score))
        
        return float(np.mean(scores))
        
    except Exception as e:
        print(f"템플릿 매칭 오류: {e}")
        return 0.0


def load_image_from_path(image_path: str) -> Optional[np.ndarray]:
    """파일 경로에서 이미지 로드"""
    try:
        # 한국어 경로 지원을 위해 numpy로 직접 읽기
        img = cv2.imread(image_path, cv2.IMREAD_GRAYSCALE)
        if img is None:
            # 한글 경로 처리 시도
            img_array = np.fromfile(image_path, np.uint8)
            img = cv2.imdecode(img_array, cv2.IMREAD_GRAYSCALE)
        return img
    except Exception as e:
        print(f"이미지 로드 오류: {image_path}, {e}")
        return None


def _determine_result(score: float, roi_setting: ROISetting) -> str:
    """검사 판정 로직"""
    if roi_setting.ok_min is not None or roi_setting.ok_max is not None:
        lower = roi_setting.ok_min if roi_setting.ok_min is not None else (roi_setting.threshold if roi_setting.threshold is not None else 0.0)
        upper = roi_setting.ok_max if roi_setting.ok_max is not None else 1.0
        return 'OK' if (lower <= score <= upper) else 'NG'
    else:
        th = roi_setting.threshold if roi_setting.threshold is not None else 0.8
        return 'OK' if score >= th else 'NG'


from result_image_generator import generate_result_image

@app.post("/inspect", response_model=PatternInspectionResponse)
async def inspect_pattern(request: PatternInspectionRequest, http_request: Request = None):
    """패턴 검사 실행"""
    try:
        correlation_id = http_request.headers.get("X-Correlation-ID", "unknown") if http_request else "unknown"
        print(f"[pattern_checker] [cid={correlation_id}] 진입: /inspect inspection_id={request.inspection_id} template={request.template_image_path} test={request.test_image_path} roi_count={len(request.roi_settings)}")
        # 템플릿 이미지 로드
        template_image = load_image_from_path(request.template_image_path)
        if template_image is None:
            print(f"[pattern_checker] [cid={correlation_id}] 템플릿 로드 실패: {request.template_image_path}")
            raise HTTPException(status_code=400, detail=f"템플릿 이미지를 로드할 수 없습니다: {request.template_image_path}")
        
        # 테스트 이미지 로드
        test_image = load_image_from_path(request.test_image_path)
        if test_image is None:
            raise HTTPException(status_code=400, detail=f"테스트 이미지를 로드할 수 없습니다: {request.test_image_path}")
        
        # 이미지 전처리
        template_image = preprocess_image(template_image)
        test_image = preprocess_image(test_image)
        
        # ROI별 검사 수행
        roi_results = []
        for roi_setting in request.roi_settings:
            # 선택된 ROI만 검사
            if not roi_setting.is_selected:
                continue
            
            # 템플릿용 좌표 (원본 좌표 사용, 없으면 보정된 좌표) - int로 변환
            tmpl_x = int(roi_setting.orig_x if roi_setting.orig_x is not None else roi_setting.x)
            tmpl_y = int(roi_setting.orig_y if roi_setting.orig_y is not None else roi_setting.y)
            tmpl_w = int(roi_setting.orig_width if roi_setting.orig_width is not None else roi_setting.width)
            tmpl_h = int(roi_setting.orig_height if roi_setting.orig_height is not None else roi_setting.height)
            
            # 테스트용 좌표 (보정된 좌표) - int로 변환
            test_x = int(roi_setting.x)
            test_y = int(roi_setting.y)
            test_w = int(roi_setting.width)
            test_h = int(roi_setting.height)
            
            # 템플릿 이미지에서 ROI 추출 (경계 체크)
            tmpl_x1 = max(0, tmpl_x)
            tmpl_y1 = max(0, tmpl_y)
            tmpl_x2 = min(template_image.shape[1], tmpl_x + tmpl_w)
            tmpl_y2 = min(template_image.shape[0], tmpl_y + tmpl_h)
            
            if tmpl_x2 <= tmpl_x1 or tmpl_y2 <= tmpl_y1:
                print(f"[pattern_checker] 템플릿 ROI 범위 초과: {roi_setting.name}")
                continue
            
            template_roi = template_image[tmpl_y1:tmpl_y2, tmpl_x1:tmpl_x2]
            if template_roi is None or template_roi.size == 0:
                print(f"[pattern_checker] 템플릿 ROI 추출 실패: {roi_setting.name}")
                continue
            
            # 테스트 이미지에서 ROI 영역 추출 (경계 체크)
            test_x1 = max(0, test_x)
            test_y1 = max(0, test_y)
            test_x2 = min(test_image.shape[1], test_x + test_w)
            test_y2 = min(test_image.shape[0], test_y + test_h)
            
            if test_x2 <= test_x1 or test_y2 <= test_y1:
                print(f"[pattern_checker] 테스트 ROI 범위 초과: {roi_setting.name}")
                continue
            
            test_roi = test_image[test_y1:test_y2, test_x1:test_x2]
            if test_roi is None or test_roi.size == 0:
                print(f"[pattern_checker] 테스트 ROI 추출 실패: {roi_setting.name}")
                continue
            
            # 유사도 계산
            score = similarity_template_matching(template_roi, test_roi)
            
            # 판정
            result = _determine_result(score, roi_setting)
            
            roi_results.append(ROIResult(
                roi_id=roi_setting.roi_id,
                name=roi_setting.name,
                score=score,
                result=result,
                # position은 테스트 이미지 기준 (보정된 좌표) - 결과 이미지에 그릴 때 사용
                position={"x": test_x, "y": test_y, "width": test_w, "height": test_h}
            ))
        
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
            print(f"[pattern_checker] [cid={correlation_id}] 결과 이미지 생성 실패: {e}")
        
        print(f"[pattern_checker] [cid={correlation_id}] 결과 준비: inspection_id={request.inspection_id} final_result={final_result} roi_count={len(roi_results)} result_image={result_image_path}")
        return PatternInspectionResponse(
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
    return {"service": "pattern_checker", "status": "running"}
