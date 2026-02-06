from typing import Optional, List, Dict
from pydantic import BaseModel


class ROISetting(BaseModel):
    """ROI 설정 정보 - Saturation 전용"""
    roi_id: Optional[int] = None
    name: str
    x: float
    y: float
    width: float
    height: float
    sat_min: int
    sat_max: int
    is_selected: bool = True

class ROIResult(BaseModel):
    """ROI별 검사 결과"""
    roi_id: Optional[int] = None
    name: str
    result: str  # "OK" or "NG"
    position: Dict  # {"x": int, "y": int, "width": int, "height": int}
    # 실제 채도값 추가
    mean_sat: float
    message: str

class SaturationInspectionRequest(BaseModel):
    """Saturation 검사 요청"""
    inspection_id: int
    test_image_path: str  # 테스트 이미지 경로 (컬러 이미지 필요)
    roi_settings: List[ROISetting]  # ROI 설정 리스트

class SaturationInspectionResponse(BaseModel):
    """Saturation 검사 응답"""
    inspection_id: int
    roi_results: List[ROIResult]
    final_result: str  # "OK" or "NG"
    result_image_path: Optional[str] = None