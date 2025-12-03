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
        orm_mode = True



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
        orm_mode = True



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
        orm_mode = True



# ----- InspectionInfo Schema -----
class InspectionInfoBase(BaseModel):
    inspection_type : str = Field(..., example="Pattern Match")
    inspection_name : str = Field(..., example="Spanner Inspection")
    camera_id : int = Field(..., example=1)
    parameters: Optional[dict] = Field(None, example={"threshold":128, "roi":[10, 20, 100, 150]})
    template_image_path: Optional[str] = Field(None, example="/shared/images/models/1/recipes/1/templates/template.jpg")

class InspectionInfoCreate(InspectionInfoBase):
    part_id : int
    recipe_id : int

class InspectionInfoUpdate(BaseModel):
    inspection_type : Optional[str] = None
    inspection_name : Optional[str] = None
    camera_id : Optional[int] = None
    parameters : Optional[dict] = None
    template_image_path : Optional[str] = None

class InspectionInfo(InspectionInfoBase):
    inspection_id : int
    part_id : int
    recipe_id : int
    
    class Config:
        orm_mode = True



# ----- InspectionRuns Schema -----
class InspectionRunCreate(BaseModel):
    recipe_id : int

class InspectionRun(BaseModel):
    run_id : int
    recipe_id : int
    overall_result : Optional[bool]
    inspection_time : datetime

    class Config:
        orm_mode = True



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
        orm_mode = True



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
        orm_mode = True

class DailySummary(BaseModel):
    day : datetime
    total_ok_count : int
    total_ng_count : int
    
    class Config:
        orm_mode = True



# ----- 복합 스키마 -----
class ModelWithRecipes(Model):
    recipes: List[Recipe] = []

class RecipeWithInfos(Recipe):
    inspection_infos : List[InspectionInfo] = []


# ----- ROI세팅 스키마 -----
class ROISettingsBase(BaseModel):
    name: str = Field(..., example="ROI_1")
    x: int = Field(..., example=10)
    y: int = Field(..., example=20)
    width: int = Field(..., example=100)
    height: int = Field(..., example=150)
    threshold: Optional[float] = Field(None, example=0.8)
    ok_min: Optional[float] = Field(None, example=0.8)
    ok_max: Optional[float] = Field(None, example=1.0)
    rgb_min: Optional[int] = Field(None, example=0)
    rgb_max: Optional[int] = Field(None, example=60)
    is_selected: bool = Field(True, example=True)

class ROISettingsCreate(ROISettingsBase):
    inspection_id: int

class ROISettingsUpdate(BaseModel):
    name: Optional[str] = None
    x: Optional[int] = None
    y: Optional[int] = None
    width: Optional[int] = None
    height: Optional[int] = None
    threshold: Optional[float] = None
    ok_min: Optional[float] = None
    ok_max: Optional[float] = None
    rgb_min: Optional[int] = None
    rgb_max: Optional[int] = None
    is_selected: Optional[bool] = None

class ROISettings(ROISettingsBase):
    roi_id: int
    inspection_id: int

    class Config:
        orm_mode = True