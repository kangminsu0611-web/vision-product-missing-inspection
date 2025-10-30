from pydantic import BaseModel, Field
from typing import List, Optional
from datetime import datetime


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
    pass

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
class InspectionResult(BaseModel):
    single_inspec_id: int
    run_id: int
    inspection_id: int
    result: Optional[bool]
    result_time: datetime
    details: Optional[dict]

    class Config:
        orm_mode = True



# ----- ResultSummaries Schema -----
class ResultSummary(BaseModel):
    summary_id : int
    hour : datetime
    ok_count : int
    ng_count : int
    model_id : int

    class Config:
        orm_mode = True



# ----- 복합 스키마 -----
class ModelWithRecipes(Model):
    recipes: List[Recipe] = []

class RecipeWithInfos(Recipe):
    inspection_infos : List[InspectionInfo] = []