from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from typing import List

import crud, database
from common import schemas

''' 부품 테이블에 접근하여 데이터 처리하는 API 목록 '''

# 라우터 설정 : /parts 로 시작
router = APIRouter(
    prefix="/parts",
    tags=["Parts"]     # 해당 테이블의 API들을 하나의 그룹으로 모아줌
)

@router.post("/", response_model=schemas.Part)
def create_part(part: schemas.PartCreate, db: Session = Depends(database.get_db)):
    db_part = crud.get_part_by_name_and_model(db, model_id=part.model_id, part_name=part.part_name)
    if db_part:
        raise HTTPException(status_code=400, detail="해당 부품이 이미 존재합니다.")
    
    return crud.create_part(db=db, part=part)

@router.get("/", response_model=List[schemas.Part])
def read_parts(model_id: int, skip: int = 0, limit: int = 100, db: Session = Depends(database.get_db)):
    db_parts = crud.get_parts_by_model(db, model_id=model_id, skip=skip, limit=limit)
    
    return db_parts

@router.get("/{part_id}", response_model=schemas.Part)
def read_part(part_id: int, db: Session = Depends(database.get_db)):
    db_part = crud.get_part(db, part_id=part_id)
    print(db_part)
    if db_part is None:
        raise HTTPException(status_code=404, detail="[parts] 해당 부품이 존재하지 않습니다.")
    
    return db_part

@router.put("/{part_id}", response_model=schemas.Part)
def update_part(part_id: int, part: schemas.PartUpdate, db: Session = Depends(database.get_db)):
    db_part = crud.update_part(db, part_id=part_id, part_update=part)
    if db_part is None:
        raise HTTPException(status_code=404, detail="해당 부품이 존재하지 않습니다.")
    
    return db_part

@router.delete("/{part_id}", response_model=schemas.Part)
def delete_part(part_id: int, db: Session = Depends(database.get_db)):
    db_part = crud.delete_part(db, part_id=part_id)
    if db_part is None:
        raise HTTPException(status_code=404, detail="해당 부품이 존재하지 않습니다.")
     
    return db_part
