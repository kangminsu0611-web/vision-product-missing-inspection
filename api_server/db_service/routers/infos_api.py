from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from typing import List

import database, crud
from common import schemas

''' 검사 셋팅 정보 테이블에 접근하여 데이터 처리하는 API 목록 '''

# 라우터 설정 : /infos 로 시작
router = APIRouter(
    prefix="/infos",
    tags=["Infos"]    # 해당 테이블의 API들을 하나의 그룹으로 모아줌
)

@router.get("/", response_model=List[schemas.InspectionInfo])
def read_inspection_infos(recipe_id: int, skip: int = 0, limit: int = 100, db: Session = Depends(database.get_db)):
    db_infos = crud.get_inspection_infos_by_recipe(db, recipe_id=recipe_id, skip=skip, limit=limit)

    return db_infos

@router.get("/{inspection_id}", response_model=schemas.InspectionInfo)
def read_inspection_info(inspection_id: int, db: Session = Depends(database.get_db)):
    db_info = crud.get_inspection_info(db, inspection_id=inspection_id)

    if db_info is None:
        raise HTTPException(status_code=404, detail="해당 검사 정보가 존재하지 않습니다.")

    return db_info

@router.post("/", response_model=schemas.InspectionInfo)
def create_inspection_info(info: schemas.InspectionInfoCreate, db: Session = Depends(database.get_db)):
    db_info = crud.get_inspection_info_by_recipe_name(db, recipe_id=info.recipe_id, inspection_name=info.inspection_name)
    if db_info:
        raise HTTPException(status_code=400, detail="레시피에 해당 이름의 검사가 이미 존재합니다.")
    
    return crud.create_inspection_info(db, info)

@router.put("/{inspection_id}", response_model=schemas.InspectionInfo)
def update_inspection_info(inspection_id: int, info: schemas.InspectionInfoUpdate, db: Session = Depends(database.get_db)):
    db_info = crud.update_inspection_info(db, inspection_id=inspection_id, info_update=info)
    if db_info is None:
        raise HTTPException(status_code=404, detail="해당 검사 정보가 존재하지 않습니다.")
    
    return db_info

@router.delete("/{inspection_id}", response_model=schemas.InspectionInfo)
def deltete_inspection_info(inspection_id: int, db: Session = Depends(database.get_db)):
    db_info = crud.delete_inspection_info(db, inspection_id=inspection_id)
    if db_info is None:
        raise HTTPException(status_code=404, detail="해당 검사 정보가 존재하지 않습니다.")
    
    return db_info