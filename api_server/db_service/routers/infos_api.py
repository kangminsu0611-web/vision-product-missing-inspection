from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from sqlalchemy.exc import IntegrityError
from typing import List, Optional

import database, crud, dependencies, tables
from common import schemas

''' 검사 셋팅 정보 테이블에 접근하여 데이터 처리하는 API 목록 '''

# 라우터 설정 : /infos 로 시작
router = APIRouter(
    prefix="/infos",
    tags=["Infos"]    # 해당 테이블의 API들을 하나의 그룹으로 모아줌
)

@router.get("/", response_model=List[schemas.InspectionInfo])
def read_inspection_infos(recipe_id: Optional[int] = None, model_id: Optional[int] = None, skip: int = 0, limit: int = 100, db: Session = Depends(database.get_db)):
    
    if recipe_id is None and model_id is None:
        raise HTTPException(
            status_code=400, 
            detail="필터가 없습니다. 'recipe_id' 또는 'model_id' 쿼리 파라미터가 필수입니다."
        )
    
    # 모든 인자 넘기되 model_id, recipe_id는 Optinal이기 때문에 없으면 None 넘김
    db_infos = crud.get_inspection_infos(db, recipe_id=recipe_id, model_id=model_id, skip=skip, limit=limit)

    return db_infos

@router.get("/{inspection_id}", response_model=schemas.InspectionInfo)
def read_inspection_info(db_info: tables.InspectionInfo = Depends(dependencies.get_verified_inspection_info)):

    return db_info

@router.post("/", response_model=schemas.InspectionInfo)
def create_inspection_info(info: schemas.InspectionInfoCreate, model_id: Optional[int] = None, recipe_id: Optional[int] = None, db: Session = Depends(database.get_db)):
    recipe_id = info.recipe_id

    if model_id is not None:
        db_recipe = crud.get_recipe_by_id_and_model(db, recipe_id=recipe_id, model_id=model_id)
        if db_recipe is None:
            if crud.get_recipe(db, recipe_id=recipe_id) is None:
                raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")
            else:
                raise HTTPException(status_code=403, detail="요청한 모델에 속하지 않는 레시피입니다.")

    else:
        if crud.get_recipe(db, recipe_id=recipe_id) is None:
            raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")

    db_info = crud.get_inspection_info_by_recipe_name(db, recipe_id=info.recipe_id, inspection_name=info.inspection_name)
    if db_info:
        raise HTTPException(status_code=400, detail="레시피에 해당 이름의 검사가 이미 존재합니다.")
    
    return crud.create_inspection_info(db, info)

@router.put("/{inspection_id}", response_model=schemas.InspectionInfo)
def update_inspection_info(info: schemas.InspectionInfoUpdate, db_info: tables.InspectionInfo = Depends(dependencies.get_verified_inspection_info), db: Session = Depends(database.get_db)):
    # 유효성 검증된 db_info의 정보로 업데이트 진행

    updated = crud.update_inspection_info(db, inspection_id=db_info.inspection_id, info_update=info)
    return updated

@router.delete("/{inspection_id}", response_model=schemas.InspectionInfo)
def delete_inspection_info(db_info: tables.InspectionInfo = Depends(dependencies.get_verified_inspection_info), db: Session = Depends(database.get_db)):
    
    # 검사 정보가 존재한다면 삭제 시도, 에러 발생 시 롤백처리
    try:
        deleted = crud.delete_inspection_info(db, inspection_id=db_info.inspection_id)
        return deleted
    except IntegrityError:
        db.rollback()
        raise HTTPException(status_code=409, detail="해당 검사 정보를 참조하는 '실행 기록'이 존재하여 삭제할 수 없습니다.")
