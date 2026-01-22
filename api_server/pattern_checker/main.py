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
    # 2단계 ROI 방식: 검색 ROI (첫 번째 ROI - 제품을 찾을 영역)
    search_roi_x: Optional[int] = None
    search_roi_y: Optional[int] = None
    search_roi_width: Optional[int] = None
    search_roi_height: Optional[int] = None
    # 2단계 ROI 방식: 템플릿 ROI (두 번째 ROI - 검색 ROI 내부 상대 좌표, 제품 형상)
    template_roi_x: Optional[int] = None
    template_roi_y: Optional[int] = None
    template_roi_width: Optional[int] = None
    template_roi_height: Optional[int] = None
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
    """이미지 전처리 (EX 파일의 _preprocess_image 로직) - 전처리 강화 버전"""
    try:
        # 타입 확인 및 변환
        if img.dtype != np.uint8:
            img = img.astype(np.uint8)
        
        # 1. 노이즈 제거 강화
        # 양방향 필터: 엣지는 유지하면서 노이즈만 제거 (작은 이미지에서만 사용)
        if img.shape[0] * img.shape[1] < 1000000:  # 1000x1000 이하
            blurred = cv2.bilateralFilter(img, 5, 50, 50)
        else:
            # 큰 이미지는 가우시안 블러만 사용 (속도 고려)
            blurred = cv2.GaussianBlur(img, (3, 3), 0)
        
        # 추가 가우시안 블러로 노이즈 완전 제거
        blurred = cv2.GaussianBlur(blurred, (3, 3), 0)
        
        # 2. CLAHE 강화 (더 적응적인 파라미터)
        mean_val = np.mean(blurred)
        if mean_val < 80:  # 매우 어두운 이미지
            clahe = cv2.createCLAHE(clipLimit=4.0, tileGridSize=(8, 8))
        elif mean_val > 200:  # 매우 밝은 이미지
            clahe = cv2.createCLAHE(clipLimit=2.0, tileGridSize=(8, 8))
        else:  # 일반적인 이미지
            clahe = cv2.createCLAHE(clipLimit=3.0, tileGridSize=(8, 8))
        
        enhanced = clahe.apply(blurred)
        
        # 3. 대비 향상 강화 (더 정밀한 적응적 처리)
        mean_val = np.mean(enhanced)
        std_val = np.std(enhanced)
        
        if mean_val < 100:  # 어두운 이미지
            # 대비가 낮으면 더 강하게 향상
            if std_val < 30:
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.4, beta=25)
            else:
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.3, beta=20)
        elif mean_val > 180:  # 밝은 이미지
            # 대비가 낮으면 더 강하게 향상
            if std_val < 30:
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.15, beta=8)
            else:
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.1, beta=5)
        else:  # 일반적인 이미지
            # 대비가 낮으면 더 강하게 향상
            if std_val < 25:
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.25, beta=15)
            else:
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.2, beta=10)
        
        # 4. 샤프닝 강화 (더 부드러운 엣지 강화)
        kernel = np.array([[-1, -1, -1], [-1, 9, -1], [-1, -1, -1]])
        sharpened = cv2.filter2D(enhanced, -1, kernel)
        # 가중치 조정: 더 자연스러운 샤프닝
        enhanced = cv2.addWeighted(enhanced, 0.75, sharpened, 0.25, 0)
        
        # 5. 히스토그램 스트레칭 강화 (더 정밀한 정규화)
        # 최소/최대값을 1%씩 제외하여 이상치 제거
        p1, p99 = np.percentile(enhanced, [1, 99])
        if p99 > p1:
            enhanced = np.clip(enhanced, p1, p99)
            enhanced = cv2.normalize(enhanced, None, 0, 255, cv2.NORM_MINMAX)
        else:
            enhanced = cv2.normalize(enhanced, None, 0, 255, cv2.NORM_MINMAX)
        
        return enhanced.astype(np.uint8)
    except Exception as e:
        print(f"전처리 오류: {e}")
        return img


def similarity_template_matching(template: np.ndarray, test_roi: np.ndarray) -> float:
    """템플릿 매칭 유사도 계산 (고정 위치 비교)"""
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


def search_template_in_roi(template: np.ndarray, search_area: np.ndarray) -> tuple[float, tuple[int, int, int, int]]:
    """검색 영역 내에서 템플릿을 찾고 최적 매칭 위치와 점수 반환"""
    """
    Args:
        template: 찾을 템플릿 이미지 (작은 ROI)
        search_area: 검색할 영역 (큰 ROI)
    
    Returns:
        (score, (x, y, width, height)): 매칭 점수와 찾은 위치
    """
    try:
        # 템플릿이 검색 영역보다 크면 검색 불가
        if template.shape[0] > search_area.shape[0] or template.shape[1] > search_area.shape[1]:
            return (0.0, (0, 0, 0, 0))
        
        # 여러 매칭 방법 시도
        methods = [cv2.TM_CCOEFF_NORMED, cv2.TM_CCORR_NORMED, cv2.TM_SQDIFF_NORMED]
        best_score = 0.0
        best_location = None
        
        for method in methods:
            res = cv2.matchTemplate(search_area, template, method)
            min_val, max_val, min_loc, max_loc = cv2.minMaxLoc(res)
            
            if method == cv2.TM_SQDIFF_NORMED:
                # SQDIFF는 낮을수록 좋음
                score = 1.0 - float(min_val)
                location = min_loc
            else:
                # CCOEFF, CCORR는 높을수록 좋음
                score = float(max_val)
                location = max_loc
            
            if score > best_score:
                best_score = score
                best_location = location
        
        if best_location is None:
            return (0.0, (0, 0, 0, 0))
        
        # 찾은 위치의 바운딩 박스 반환
        found_x, found_y = best_location
        found_w, found_h = template.shape[1], template.shape[0]
        
        return (best_score, (found_x, found_y, found_w, found_h))
        
    except Exception as e:
        print(f"템플릿 검색 오류: {e}")
        return (0.0, (0, 0, 0, 0))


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


from result_image_generator import generate_result_image, generate_sliding_window_result_image, generate_feature_based_result_image


# ============= 슬라이딩 윈도우 ==============
from sliding_window_matcher import (
    sliding_window_match,
    sliding_window_match_with_expansion,
    multi_scale_sliding_window_match,
    preprocess_for_matching,
    SlidingWindowResult
)


class PolygonPoint(BaseModel):
    """폴리곤 포인트"""
    x: int
    y: int


class SlidingWindowROISetting(BaseModel):
    """슬라이딩 윈도우용 ROI 설정"""
    roi_id: Optional[int] = None
    name: str
    # 검색 영역 (패턴을 찾을 범위)
    search_x: int
    search_y: int
    search_width: int
    search_height: int
    # 패턴 영역 (템플릿에서 찾을 패턴) - 폴리곤 포인트 사용
    pattern_polygon_points: Optional[List[PolygonPoint]] = None
    # 판정 기준
    ok_min: Optional[float] = None
    ok_max: Optional[float] = None
    threshold: Optional[float] = None
    is_selected: bool = True
    # 추가 옵션
    use_multi_scale: bool = False  # 멀티 스케일 검색 사용 여부


class SlidingWindowInspectionRequest(BaseModel):
    """슬라이딩 윈도우 패턴 검사 요청"""
    inspection_id: int
    template_image_path: str
    test_image_path: str
    roi_settings: List[SlidingWindowROISetting]


class SlidingWindowROIResult(BaseModel):
    """슬라이딩 윈도우 ROI별 검사 결과"""
    roi_id: Optional[int] = None
    name: str
    score: float
    result: str  # "OK" or "NG"
    # 찾은 위치 정보
    found_position: Dict  # {"x": int, "y": int, "width": int, "height": int}
    # 검색 영역 정보
    search_area: Dict  # {"x": int, "y": int, "width": int, "height": int}
    # 각 매칭 방법별 점수
    method_scores: Dict[str, float]


class SlidingWindowInspectionResponse(BaseModel):
    """슬라이딩 윈도우 패턴 검사 응답"""
    inspection_id: int
    roi_results: List[SlidingWindowROIResult]
    final_result: str
    result_image_path: Optional[str] = None


# ============= 특징점 기반 매칭 ==============
class FeatureBasedROISetting(BaseModel):
    """특징점 기반 매칭용 ROI 설정"""
    roi_id: Optional[int] = None
    name: str
    # 검색 영역 (패턴을 찾을 범위)
    search_x: int
    search_y: int
    search_width: int
    search_height: int
    # 패턴 영역 (템플릿에서 찾을 패턴) - 폴리곤 포인트 사용
    pattern_polygon_points: Optional[List[PolygonPoint]] = None
    # 판정 기준
    ok_min: Optional[float] = None
    ok_max: Optional[float] = None
    threshold: Optional[float] = None
    is_selected: bool = True
    
    # 특징점 매칭 옵션
    feature_detector: str = "ORB"  # "ORB" or "SIFT" (회전이 많으면 "SIFT" 권장)
    min_match_count: int = 8       # 최소 매칭 특징점 수 (10 -> 8, 회전 대응)
    min_inlier_ratio: float = 0.2  # 최소 inlier 비율 (0.3 -> 0.2, 회전 대응)
    ransac_threshold: float = 10.0  # RANSAC 임계값 (5.0 -> 10.0, 회전 대응)
    
    # 2차 검증 옵션
    use_template_verification: bool = True  # 템플릿 검증 사용 여부
    verification_threshold: float = 0.7     # 검증 점수 임계값
    verification_method: str = "TM_CCORR_NORMED"  # "TM_CCORR_NORMED" or "SSIM"


class FeatureBasedInspectionRequest(BaseModel):
    """특징점 기반 패턴 검사 요청"""
    inspection_id: int
    template_image_path: str
    test_image_path: str
    roi_settings: List[FeatureBasedROISetting]


class FeatureBasedROIResult(BaseModel):
    """특징점 기반 ROI별 검사 결과"""
    roi_id: Optional[int] = None
    name: str
    score: float
    result: str  # "OK" or "NG"
    # 찾은 위치 정보
    found_position: Dict  # {"x": int, "y": int, "width": int, "height": int, "angle_deg": float, "scale": float, "polygon": Optional[List]}
    # 검색 영역 정보
    search_area: Dict  # {"x": int, "y": int, "width": int, "height": int}
    # 원래 패턴 ROI 정보 (NG일 때 X 표시 위치용)
    original_pattern_roi: Optional[Dict] = None  # {"x": int, "y": int, "width": int, "height": int, "polygon": Optional[List]}
    # 매칭 품질 정보
    method_scores: Dict[str, float]  # {"match_count": int, "inlier_count": int, "inlier_ratio": float, "verification_score": float}
    # 회전 정보
    found_angle_deg: Optional[float] = None  # 찾은 회전 각도 (도)


class FeatureBasedInspectionResponse(BaseModel):
    """특징점 기반 패턴 검사 응답"""
    inspection_id: int
    roi_results: List[FeatureBasedROIResult]
    final_result: str
    result_image_path: Optional[str] = None

# =====================================================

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
            
            # 2단계 ROI 방식인지 확인 (search_roi와 template_roi가 모두 설정되어 있으면)
            is_two_stage_roi = (
                roi_setting.search_roi_x is not None and
                roi_setting.search_roi_y is not None and
                roi_setting.search_roi_width is not None and
                roi_setting.search_roi_height is not None and
                roi_setting.template_roi_x is not None and
                roi_setting.template_roi_y is not None and
                roi_setting.template_roi_width is not None and
                roi_setting.template_roi_height is not None
            )
            
            if is_two_stage_roi:
                # 2단계 ROI 방식: 검색 ROI 내에서 템플릿 ROI 찾기
                # 검색 ROI 추출 (템플릿 이미지)
                search_x = roi_setting.search_roi_x
                search_y = roi_setting.search_roi_y
                search_w = roi_setting.search_roi_width
                search_h = roi_setting.search_roi_height
                
                if search_y + search_h > template_image.shape[0] or search_x + search_w > template_image.shape[1]:
                    continue
                
                template_search_area = template_image[search_y:search_y+search_h, search_x:search_x+search_w]
                
                # 템플릿 ROI 추출 (검색 영역 내 상대 좌표)
                template_rel_x = roi_setting.template_roi_x
                template_rel_y = roi_setting.template_roi_y
                template_w = roi_setting.template_roi_width
                template_h = roi_setting.template_roi_height
                
                # 상대 좌표 범위 체크
                if template_rel_y + template_h > template_search_area.shape[0] or template_rel_x + template_w > template_search_area.shape[1]:
                    continue
                
                template_roi = template_search_area[template_rel_y:template_rel_y+template_h, template_rel_x:template_rel_x+template_w]
                
                # 테스트 이미지에서 검색 ROI 추출
                if search_y + search_h > test_image.shape[0] or search_x + search_w > test_image.shape[1]:
                    continue
                
                test_search_area = test_image[search_y:search_y+search_h, search_x:search_x+search_w]
                
                # 검색 영역 내에서 템플릿 찾기
                score, (matched_x, matched_y, matched_w, matched_h) = search_template_in_roi(template_roi, test_search_area)
                
                # 절대 좌표로 변환 (검색 ROI 기준)
                matched_abs_x = search_x + matched_x
                matched_abs_y = search_y + matched_y
                
                # 판정
                result = _determine_result(score, roi_setting)
                
                roi_results.append(ROIResult(
                    roi_id=roi_setting.roi_id,
                    name=roi_setting.name,
                    score=score,
                    result=result,
                    position={"x": matched_abs_x, "y": matched_abs_y, "width": matched_w, "height": matched_h}
                ))
                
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



# ================= 슬라이딩 윈도우 ====================
@app.post("/inspect/sliding-window", response_model=SlidingWindowInspectionResponse)
async def inspect_pattern_sliding_window(request: SlidingWindowInspectionRequest, http_request: Request = None):
    """
    슬라이딩 윈도우 방식 패턴 검사
    
    기존 /inspect와의 차이점:
    - 기존: 동일 좌표의 ROI를 1:1 고정 위치 비교
    - 슬라이딩 윈도우: 검색 영역 내에서 패턴을 찾아 최적 위치와 점수 반환
    
    사용 시나리오:
    - 검사 대상의 위치가 약간씩 변할 수 있는 경우
    - 패턴의 존재 여부와 위치를 동시에 확인해야 하는 경우
    """
    try:
        correlation_id = http_request.headers.get("X-Correlation-ID", "unknown") if http_request else "unknown"
        print(f"[pattern_checker] [cid={correlation_id}] 슬라이딩 윈도우 검사 진입: inspection_id={request.inspection_id}")
        
        # 템플릿 이미지 로드
        template_image = load_image_from_path(request.template_image_path)
        if template_image is None:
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
            if not roi_setting.is_selected:
                continue
            
            # 테스트 이미지에서 검색 영역 추출 (먼저 검색 ROI 좌표 가져오기)
            sx, sy = roi_setting.search_x, roi_setting.search_y
            sw, sh = roi_setting.search_width, roi_setting.search_height
            
            if sy + sh > test_image.shape[0] or sx + sw > test_image.shape[1]:
                print(f"[pattern_checker] 검색 영역이 테스트 이미지 범위를 벗어남: {roi_setting.name}")
                continue
            
            search_roi = test_image[sy:sy+sh, sx:sx+sw]
            
            # 템플릿에서 패턴 추출 (폴리곤 사용)
            # 패턴 폴리곤 포인트는 검색 ROI 내부 상대 좌표로 저장되어 있음
            if not roi_setting.pattern_polygon_points or len(roi_setting.pattern_polygon_points) < 3:
                print(f"[pattern_checker] 패턴 폴리곤 포인트가 부족함 (최소 3개 필요): {roi_setting.name}")
                continue
            
            # 폴리곤 포인트를 numpy 배열로 변환 (검색 ROI 내부 상대 좌표)
            relative_polygon_points = np.array([[p.x, p.y] for p in roi_setting.pattern_polygon_points], dtype=np.int32)
            
            # 폴리곤의 바운딩 박스 계산 (상대 좌표 기준)
            rel_min_x = int(np.min(relative_polygon_points[:, 0]))
            rel_max_x = int(np.max(relative_polygon_points[:, 0]))
            rel_min_y = int(np.min(relative_polygon_points[:, 1]))
            rel_max_y = int(np.max(relative_polygon_points[:, 1]))
            
            # 템플릿 이미지에서 패턴 추출 위치 계산 (검색 ROI와 동일한 위치에 패턴이 있다고 가정)
            template_pattern_x = sx + rel_min_x
            template_pattern_y = sy + rel_min_y
            template_pattern_x2 = sx + rel_max_x + 1
            template_pattern_y2 = sy + rel_max_y + 1
            
            # 템플릿 이미지 범위 체크
            if template_pattern_x < 0 or template_pattern_y < 0 or \
               template_pattern_x2 > template_image.shape[1] or template_pattern_y2 > template_image.shape[0]:
                print(f"[pattern_checker] 패턴 폴리곤이 템플릿 범위를 벗어남: {roi_setting.name} "
                      f"(템플릿 크기: {template_image.shape[1]}x{template_image.shape[0]}, "
                      f"패턴 위치: {template_pattern_x},{template_pattern_y}~{template_pattern_x2},{template_pattern_y2})")
                continue
            
            # 바운딩 박스 크기 계산
            bbox_width = rel_max_x - rel_min_x + 1
            bbox_height = rel_max_y - rel_min_y + 1
            
            # 템플릿 이미지에서 패턴 영역 추출
            pattern_roi = template_image[template_pattern_y:template_pattern_y2, template_pattern_x:template_pattern_x2].copy()
            
            # 폴리곤 마스크 생성 (바운딩 박스 기준 상대 좌표) - 마스킹 영역 최적화 버전
            mask = np.zeros((bbox_height, bbox_width), dtype=np.uint8)
            mask_relative_polygon = relative_polygon_points - [rel_min_x, rel_min_y]
            
            # 기본 마스크 생성
            cv2.fillPoly(mask, [mask_relative_polygon], 255)
            
            # 안티앨리어싱: 가장자리 부드럽게 처리
            # 작은 가우시안 블러로 가장자리 부드럽게 (노이즈 제거 효과도 있음)
            mask_blurred = cv2.GaussianBlur(mask.astype(np.float32), (3, 3), 0.5)
            mask = mask_blurred.astype(np.uint8)
            
            # 배경 완전 제거: 마스크 외부 영역을 0으로 강제 설정
            pattern_roi_masked = pattern_roi.copy()
            pattern_roi_masked[mask == 0] = 0
            
            # 마스크를 가중치로 사용하여 배경 영향 완전 제거
            # 마스크를 0~1 범위로 정규화
            mask_normalized = mask.astype(np.float32) / 255.0
            
            # 가중치 적용: 마스크 영역만 유효하게 처리
            pattern_roi = (pattern_roi_masked * mask_normalized).astype(np.uint8)
            
            # 슬라이딩 윈도우 매칭 수행
            if roi_setting.use_multi_scale:
                match_result = multi_scale_sliding_window_match(
                    search_image=search_roi,
                    pattern_image=pattern_roi,
                    search_offset=(sx, sy)
                )
            else:
                match_result = sliding_window_match(
                    search_image=search_roi,
                    pattern_image=pattern_roi,
                    search_offset=(sx, sy)
                )
            
            # 판정
            result = _determine_result(match_result.score, roi_setting)
            
            # 폴리곤의 바운딩 박스 크기 계산 (found_position에 사용)
            # 상대 좌표 기준으로 이미 계산된 값 사용
            pattern_width = bbox_width
            pattern_height = bbox_height
            
            roi_results.append(SlidingWindowROIResult(
                roi_id=roi_setting.roi_id,
                name=roi_setting.name,
                score=match_result.score,
                result=result,
                found_position={
                    "x": match_result.found_x_global,
                    "y": match_result.found_y_global,
                    "width": pattern_width,
                    "height": pattern_height
                },
                search_area={
                    "x": sx, "y": sy, "width": sw, "height": sh
                },
                method_scores=match_result.method_scores
            ))
        
        # 최종 판정
        final_result = 'OK' if all(r.result == 'OK' for r in roi_results) else 'NG'
        
        # 결과 이미지 생성
        result_image_path = None
        try:
            result_image_path = generate_sliding_window_result_image(
                test_image_path=request.test_image_path,
                roi_results=roi_results,
                final_result=final_result
            )
        except Exception as e:
            print(f"[pattern_checker] [cid={correlation_id}] 슬라이딩 윈도우 결과 이미지 생성 실패: {e}")
        
        print(f"[pattern_checker] [cid={correlation_id}] 슬라이딩 윈도우 결과: final_result={final_result} roi_count={len(roi_results)} result_image={result_image_path}")
        
        return SlidingWindowInspectionResponse(
            inspection_id=request.inspection_id,
            roi_results=roi_results,
            final_result=final_result,
            result_image_path=result_image_path
        )
        
    except HTTPException:
        raise
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"슬라이딩 윈도우 검사 중 오류 발생: {str(e)}")

# ====================================================

@app.post("/inspect/expansion", response_model=SlidingWindowInspectionResponse)
async def inspect_pattern_with_expansion(
    request: PatternInspectionRequest,
    expansion_pixels: int = 50,
    http_request: Request = None
):
    """
    확장 검색 영역 패턴 검사
    
    기존 ROI 좌표 기준으로 상하좌우 expansion_pixels만큼 확장하여 검색
    기존 /inspect API와 동일한 요청 형식 사용 가능
    
    Args:
        expansion_pixels: 검색 영역 확장 크기 (기본 50픽셀)
    """
    try:
        correlation_id = http_request.headers.get("X-Correlation-ID", "unknown") if http_request else "unknown"
        print(f"[pattern_checker] [cid={correlation_id}] 확장 검색 검사 진입: expansion={expansion_pixels}px")
        
        # 이미지 로드
        template_image = load_image_from_path(request.template_image_path)
        if template_image is None:
            raise HTTPException(status_code=400, detail=f"템플릿 이미지 로드 실패")
        
        test_image = load_image_from_path(request.test_image_path)
        if test_image is None:
            raise HTTPException(status_code=400, detail=f"테스트 이미지 로드 실패")
        
        # 전처리
        template_image = preprocess_image(template_image)
        test_image = preprocess_image(test_image)
        
        roi_results = []
        for roi_setting in request.roi_settings:
            if not roi_setting.is_selected:
                continue
            
            x, y, w, h = roi_setting.x, roi_setting.y, roi_setting.width, roi_setting.height
            
            # 템플릿에서 패턴 추출
            if y + h > template_image.shape[0] or x + w > template_image.shape[1]:
                continue
            pattern_roi = template_image[y:y+h, x:x+w]
            
            # 확장된 검색 영역으로 슬라이딩 윈도우 매칭
            match_result = sliding_window_match_with_expansion(
                full_image=test_image,
                pattern_image=pattern_roi,
                pattern_origin=(x, y),
                expansion_pixels=expansion_pixels
            )
            
            # 판정
            result = _determine_result(match_result.score, roi_setting)
            
            # 검색 영역 계산 (결과에 포함)
            h_img, w_img = test_image.shape[:2]
            search_x = max(0, x - expansion_pixels)
            search_y = max(0, y - expansion_pixels)
            search_w = min(w_img, x + w + expansion_pixels) - search_x
            search_h = min(h_img, y + h + expansion_pixels) - search_y
            
            roi_results.append(SlidingWindowROIResult(
                roi_id=roi_setting.roi_id,
                name=roi_setting.name,
                score=match_result.score,
                result=result,
                found_position={
                    "x": match_result.found_x_global,
                    "y": match_result.found_y_global,
                    "width": match_result.pattern_width,
                    "height": match_result.pattern_height
                },
                search_area={
                    "x": search_x, "y": search_y,
                    "width": search_w, "height": search_h
                },
                method_scores=match_result.method_scores
            ))
        
        final_result = 'OK' if all(r.result == 'OK' for r in roi_results) else 'NG'
        
        return SlidingWindowInspectionResponse(
            inspection_id=request.inspection_id,
            roi_results=roi_results,
            final_result=final_result,
            result_image_path=None
        )
        
    except HTTPException:
        raise
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"확장 검색 검사 중 오류: {str(e)}")


# ================= 특징점 기반 매칭 ====================
@app.post("/inspect/feature-based", response_model=FeatureBasedInspectionResponse)
async def inspect_pattern_feature_based(
    request: FeatureBasedInspectionRequest,
    http_request: Request = None
):
    """
    특징점 기반 패턴 검사 (회전 + 이동 + 스케일 대응)
    
    기존 /inspect/sliding-window와의 차이점:
    - 특징점 기반으로 360° 회전 대응
    - 위치/회전/스케일을 한 번에 추정
    - 처리 시간이 훨씬 빠름 (0.25~0.5초)
    
    사용 시나리오:
    - 검사 대상이 회전할 수 있는 경우
    - 위치와 각도를 동시에 확인해야 하는 경우
    - 실시간 검사가 필요한 경우
    """
    try:
        correlation_id = http_request.headers.get("X-Correlation-ID", "unknown") if http_request else "unknown"
        print(f"[pattern_checker] [cid={correlation_id}] 특징점 기반 검사 진입: inspection_id={request.inspection_id}")
        
        # 이미지 로드
        template_image = load_image_from_path(request.template_image_path)
        test_image = load_image_from_path(request.test_image_path)
        
        if template_image is None:
            raise HTTPException(status_code=400, detail=f"템플릿 이미지를 로드할 수 없습니다: {request.template_image_path}")
        
        if test_image is None:
            raise HTTPException(status_code=400, detail=f"테스트 이미지를 로드할 수 없습니다: {request.test_image_path}")
        
        # 이미지 전처리
        template_image = preprocess_image(template_image)
        test_image = preprocess_image(test_image)
        
        # 특징점 매칭 모듈 import
        from feature_matcher import feature_based_match_with_verification
        
        roi_results = []
        for roi_setting in request.roi_settings:
            if not roi_setting.is_selected:
                continue
            
            # 검색 영역 추출
            sx, sy = roi_setting.search_x, roi_setting.search_y
            sw, sh = roi_setting.search_width, roi_setting.search_height
            
            if sy + sh > test_image.shape[0] or sx + sw > test_image.shape[1]:
                print(f"[pattern_checker] 검색 영역이 테스트 이미지 범위를 벗어남: {roi_setting.name}")
                continue
            
            search_roi = test_image[sy:sy+sh, sx:sx+sw]
            
            # 템플릿에서 패턴 및 마스크 추출
            if not roi_setting.pattern_polygon_points or len(roi_setting.pattern_polygon_points) < 3:
                print(f"[pattern_checker] 패턴 폴리곤 포인트가 부족함 (최소 3개 필요): {roi_setting.name}")
                continue
            
            # 폴리곤 포인트를 numpy 배열로 변환 (검색 ROI 내부 상대 좌표)
            relative_polygon_points = np.array(
                [[p.x, p.y] for p in roi_setting.pattern_polygon_points], 
                dtype=np.int32
            )
            
            # 폴리곤의 바운딩 박스 계산 (상대 좌표 기준)
            rel_min_x = int(np.min(relative_polygon_points[:, 0]))
            rel_max_x = int(np.max(relative_polygon_points[:, 0]))
            rel_min_y = int(np.min(relative_polygon_points[:, 1]))
            rel_max_y = int(np.max(relative_polygon_points[:, 1]))
            
            # 템플릿 이미지에서 패턴 추출 위치 계산
            template_pattern_x = sx + rel_min_x
            template_pattern_y = sy + rel_min_y
            template_pattern_x2 = sx + rel_max_x + 1
            template_pattern_y2 = sy + rel_max_y + 1
            
            # 템플릿 이미지 범위 체크
            if (template_pattern_x < 0 or template_pattern_y < 0 or
                template_pattern_x2 > template_image.shape[1] or 
                template_pattern_y2 > template_image.shape[0]):
                print(f"[pattern_checker] 패턴 폴리곤이 템플릿 범위를 벗어남: {roi_setting.name}")
                continue
            
            # 바운딩 박스 크기 계산
            bbox_width = rel_max_x - rel_min_x + 1
            bbox_height = rel_max_y - rel_min_y + 1
            
            # 템플릿 이미지에서 패턴 영역 추출
            pattern_roi = template_image[
                template_pattern_y:template_pattern_y2,
                template_pattern_x:template_pattern_x2
            ].copy()
            
            # 마스크 생성
            mask = np.zeros((bbox_height, bbox_width), dtype=np.uint8)
            mask_relative_polygon = relative_polygon_points - [rel_min_x, rel_min_y]
            cv2.fillPoly(mask, [mask_relative_polygon], 255)
            # 안티앨리어싱
            mask_blurred = cv2.GaussianBlur(mask.astype(np.float32), (3, 3), 0.5)
            mask = mask_blurred.astype(np.uint8)
            
            # 특징점 기반 매칭 수행
            match_result = feature_based_match_with_verification(
                search_image=search_roi,
                template_image=pattern_roi,
                template_mask=mask,
                search_offset=(sx, sy),
                detector_type=roi_setting.feature_detector,
                min_match_count=roi_setting.min_match_count,
                min_inlier_ratio=roi_setting.min_inlier_ratio,
                ransac_threshold=roi_setting.ransac_threshold,
                use_verification=roi_setting.use_template_verification,
                verification_method=roi_setting.verification_method,
                verification_threshold=roi_setting.verification_threshold
            )
            
            # 판정 (inlier 비율과 검증 점수 모두 고려)
            final_score = match_result.score
            if match_result.template_verification_score is not None:
                final_score = (final_score * 0.6 + match_result.template_verification_score * 0.4)
            
            result = _determine_result(final_score, roi_setting)
            
            # 변환된 폴리곤 좌표 계산
            polygon_global = None
            if match_result.transformed_polygon is not None:
                polygon_global = (match_result.transformed_polygon + [sx, sy]).tolist()
            
            # 원래 패턴 ROI 위치 계산 (절대 좌표)
            original_pattern_x = sx + rel_min_x
            original_pattern_y = sy + rel_min_y
            original_pattern_polygon = None
            if relative_polygon_points is not None and len(relative_polygon_points) > 0:
                # 상대 좌표를 절대 좌표로 변환
                original_pattern_polygon = (relative_polygon_points + [sx, sy]).tolist()
            
            roi_results.append(FeatureBasedROIResult(
                roi_id=roi_setting.roi_id,
                name=roi_setting.name,
                score=final_score,
                result=result,
                found_position={
                    "x": match_result.found_x_global,
                    "y": match_result.found_y_global,
                    "width": bbox_width,
                    "height": bbox_height,
                    "angle_deg": match_result.found_angle_deg,
                    "scale": match_result.scale,
                    "polygon": polygon_global
                },
                search_area={
                    "x": sx, "y": sy, "width": sw, "height": sh
                },
                original_pattern_roi={
                    "x": original_pattern_x,
                    "y": original_pattern_y,
                    "width": bbox_width,
                    "height": bbox_height,
                    "polygon": original_pattern_polygon
                },
                method_scores={
                    "match_count": match_result.match_count,
                    "inlier_count": match_result.inlier_count,
                    "inlier_ratio": match_result.inlier_ratio,
                    "verification_score": match_result.template_verification_score or 0.0
                },
                found_angle_deg=match_result.found_angle_deg
            ))
        
        # 최종 판정
        final_result = 'OK' if all(r.result == 'OK' for r in roi_results) else 'NG'
        
        # 결과 이미지 생성
        result_image_path = None
        try:
            result_image_path = generate_feature_based_result_image(
                test_image_path=request.test_image_path,
                roi_results=roi_results,
                final_result=final_result
            )
        except Exception as e:
            print(f"[pattern_checker] [cid={correlation_id}] 특징점 기반 결과 이미지 생성 실패: {e}")
        
        print(f"[pattern_checker] [cid={correlation_id}] 특징점 기반 결과: final_result={final_result} roi_count={len(roi_results)} result_image={result_image_path}")
        
        return FeatureBasedInspectionResponse(
            inspection_id=request.inspection_id,
            roi_results=roi_results,
            final_result=final_result,
            result_image_path=result_image_path
        )
        
    except HTTPException:
        raise
    except Exception as e:
        import traceback
        print(f"[pattern_checker] 특징점 기반 검사 오류: {str(e)}")
        print(traceback.format_exc())
        raise HTTPException(status_code=500, detail=f"특징점 기반 검사 중 오류 발생: {str(e)}")

# ====================================================
