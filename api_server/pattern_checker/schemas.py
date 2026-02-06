from pydantic import BaseModel
from typing import List, Optional, Dict

# 수정사항 확인하고 작업하기. 01.27 기록.!!!!!!!!!!!!

# class PolygonPoint(BaseModel):
#     x: int
#     y: int

class ROISetting(BaseModel):
    """
    ROI 설정 정보

    - 이 모델의 인스턴스는 클라이언트(예: UI, 레시피 관리 시스템) 또는 상위 서비스
        (예: API Gateway 또는 DB 서비스)에서 `POST /inspect` 요청의 본문으로 전달됨.

    전달 형태 및 유효성:
    - 전달 경로: API 요청(JSON) → Pydantic(`PatternInspectionRequest`)으로 파싱.
    - 타입: 대부분 수치형(float/int). 내부에서 좌표 계산/경계 체크 후 `int`로 변경해 사용.
"""
    roi_id: Optional[int] = None                # ROI ID
    name: str                                   # ROI 이름
    # 실제 검사 이미지 ROI 좌표 (위치보정값 적용됨)
    x: float                                    # x
    y: float                                    # y
    width: float                                # w
    height: float                               # h
    # 기준 이미지 ROI 좌표 (원본 이미지) - 없으면 x, y 사용
    orig_x: Optional[float] = None
    orig_y: Optional[float] = None
    orig_width: Optional[float] = None
    orig_height: Optional[float] = None

    # 2단계 ROI 방식: 검색 ROI (첫 번째 ROI - 제품을 찾을 영역)
    search_roi_x: Optional[int] = None
    search_roi_y: Optional[int] = None
    search_roi_width: Optional[int] = None
    search_roi_height: Optional[int] = None
    # 2단계 ROI 방식: 템플릿 ROI (두 번째 ROI - 검색 ROI 내부의 제품 형상)
    template_roi_x: Optional[int] = None
    template_roi_y: Optional[int] = None
    template_roi_width: Optional[int] = None
    template_roi_height: Optional[int] = None
    # # 패턴 폴리곤 포인트 (검색 ROI 기준의 상대 좌표 리스트)
    # pattern_polygon_points: Optional[List[PolygonPoint]] = None

    ok_min: Optional[float] = None              # 합격 점수 하한선
    ok_max: Optional[float] = None              # 합격 점수 상한선
    threshold: Optional[float] = None           # 합격 임계값
    is_selected: bool = True                    # 선택되었는지 여부

# 1. [NEW] 위치 보정 정보를 담을 그릇
class AlignmentData(BaseModel):
    dx: float = 0.0             # X 이동량
    dy: float = 0.0             # Y 이동량
    rotation_deg: float = 0.0   # 회전 각도 (중요!)
    center_x: float = 0.0       # 회전 중심 X (이미지 중심 등)
    center_y: float = 0.0       # 회전 중심 Y

class PatternInspectionRequest(BaseModel):
    """패턴 검사 요청"""
    """ 아래 정보들을 클라이언트로부터 전달받음 """
    inspection_id: int                          # 검사 ID
    template_image_path: str                    # 템플릿 이미지 경로
    test_image_path: str                        # 검사할 이미지 경로
    roi_settings: List[ROISetting]              # 지정한 ROI 영역들이 담긴 리스트
    alignment: Optional[AlignmentData] = None

class ROIResult(BaseModel):
    """ROI별 검사 결과"""
    roi_id: Optional[int] = None                # ROI ID
    name: str                                   # ROI 이름
    score: float                                # 정확도(유사도) 점수
    result: str                                 # "OK" or "NG"
    # position: 기본적으로 사각형 좌표를 포함. 폴리곤이 있으면 "polygon" 키에 좌표 리스트 추가.
    position: Dict  # {"x": int, "y": int, "width": int, "height": int, "polygon": Optional[List]}


class PatternInspectionResponse(BaseModel):
    """패턴 검사 응답"""
    inspection_id: int                          # 검사 ID
    roi_results: List[ROIResult]                # ROIResult의 형식으로 결과 반환
    final_result: str  # "OK" or "NG"           # 최종 검사 결과 
    result_image_path: Optional[str] = None     # 검사 결과 이미지 경로