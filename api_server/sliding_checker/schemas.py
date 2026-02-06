from pydantic import BaseModel
from typing import List, Optional, Dict

# ============= 슬라이딩 윈도우 ==============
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


# 패턴 검사 관련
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