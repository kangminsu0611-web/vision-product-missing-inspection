from pydantic import BaseModel, Field
from typing import List, Optional
from datetime import datetime, date


# ----- Models Schema -----
class ModelBase(BaseModel):
    model_name : str = Field(..., example="XD-Nozzle")

# 생성용 스키마 (클라이언트 -> 서버)
class ModelCreate(ModelBase):
    pass                        # 상속받은 ModelBase의 규칙을 모두 복사해서 사용한다는 의미

class ModelUpdate(BaseModel):
    model_name : Optional[str] = None

# 응답/조회용 스키마 (서버 -> 클라이언트)
class Model(ModelBase):         # ModelBase 상속
    model_id : int

    class Config:
        from_attributes = True



# ----- Recipes Schema -----
class RecipeBase(BaseModel):
    recipe_name : str = Field(..., example="settings_1")

class RecipeCreate(RecipeBase):
    model_id : int

class RecipeUpdate(BaseModel):
    recipe_name : Optional[str] = None

class Recipe(RecipeBase):
    recipe_id : int
    model_id : int

    class Config:
        from_attributes = True



# ----- Parts Schema -----
class PartBase(BaseModel):
    part_name : str = Field(..., example="spanner_1")

class PartCreate(PartBase):
    model_id : int

class PartUpdate(BaseModel):
    part_name : Optional[str] = None

class Part(PartBase):
    part_id : int
    model_id : int

    class Config:
        from_attributes = True



# ----- InspectionInfo Schema -----
class InspectionInfoBase(BaseModel):
    inspection_type : str = Field(..., example="Pattern Matching")
    inspection_name : str = Field(..., example="Spanner Inspection")
    camera_id : int = Field(..., example=1)
    parameters: Optional[dict] = Field(None, example={"threshold":128, "roi":[10, 20, 100, 150]})

class InspectionInfoCreate(InspectionInfoBase):
    part_id : int
    recipe_id : int

class InspectionInfoUpdate(BaseModel):
    inspection_type : Optional[str] = None
    inspection_name : Optional[str] = None
    camera_id : Optional[int] = None
    parameters : Optional[dict] = None

class InspectionInfo(InspectionInfoBase):
    inspection_id : int
    part_id : int
    recipe_id : int
    
    class Config:
        from_attributes = True



# ----- InspectionRuns Schema -----
class InspectionRunCreate(BaseModel):
    recipe_id : int
    test_image_path : Optional[str] = None  # 테스트 이미지 경로 (선택사항)
    test_only : bool = False  # 테스트 전용 모드 (True면 DB 저장/통계 업데이트 스킵)

class InspectionRun(BaseModel):
    run_id : int
    recipe_id : int
    overall_result : Optional[bool]
    inspection_time : datetime
    result_image_data : Optional[str] = None  # base64로 인코딩된 결과 이미지 (선택사항)
    execution_logs : Optional[List[str]] = None  # 실행 로그 (선택사항)
    results: Optional[List[dict]] = None  # 개별 검사 결과 리스트 (선택사항)

    class Config:
        from_attributes = True



# ----- InspectionResults Schema -----
class InspectionResultBase(BaseModel):
    result:bool
    details: Optional[dict] = Field(None, examples={"measured_value": 12.5, "min": 12.0})

class InspectionResultCreate(InspectionResultBase):
    pass

class InspectionResult(InspectionResultBase):
    single_inspec_id: int
    run_id: int
    inspection_id: int
    result_time: datetime

    class Config:
        from_attributes = True



# ----- ResultSummaries Schema -----
class ResultSummaryBase(BaseModel):
    hour : datetime
    ok_count : int
    ng_count : int

class ResultSummaryUpdate(BaseModel):
    ok_count : Optional[int] = None
    ng_count : Optional[int] = None

class ResultSummary(ResultSummaryBase):
    summary_id : int
    model_id : int

    class Config:
        from_attributes = True

class DailySummary(BaseModel):
    day : datetime
    total_ok_count : int
    total_ng_count : int
    
    class Config:
        from_attributes = True


class RoiNgCount(BaseModel):
    """ROI별 NG 건수 집계 응답용"""
    inspection_id: int
    roi_name: str
    ng_count: int


# ----- 복합 스키마 -----
class ModelWithRecipes(Model):
    recipes: List[Recipe] = []

class RecipeWithInfos(Recipe):
    inspection_infos : List[InspectionInfo] = []