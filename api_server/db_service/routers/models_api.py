from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from typing import List

import crud, database
from common import schemas

''' 모델 테이블에 접근하여 데이터 처리하는 API 목록 '''

# 라우터 경로 설정 : /models 로 시작
router = APIRouter(
    prefix="/models",
    tags=["Models"]     # 해당 테이블의 API들을 하나의 그룹으로 모아줌
)                     

@router.post("/", response_model=schemas.Model)
def create_model(model: schemas.ModelCreate, db: Session = Depends(database.get_db)):
    ''' 모델 존재 유무 확인 후 새로운 모델 생성 '''
    db_model = crud.get_model_by_name(db, name=model.model_name)
    if db_model:
        raise HTTPException(status_code=400, detail="해당 이름의 모델이 이미 존재합니다.")
    
    return crud.create_model(db=db, model=model)

@router.get("/", response_model=List[schemas.Model])
def read_models(skip: int = 0, limit: int = 100, db: Session = Depends(database.get_db)):
    ''' 모든 모델 조회 '''
    models = crud.get_models(db, skip=skip, limit=limit)
    if models is None:
        raise HTTPException(status_code=404, detail="해당 모델이 존재하지 않습니다.")
    
    return models

@router.get("/{model_id}", response_model=schemas.Model)
def read_model(model_id: int, db: Session = Depends(database.get_db)):
    ''' 모델 ID로 단일 모델 조회 '''
    db_model = crud.get_model(db, model_id=model_id)
    if db_model is None:
        raise HTTPException(status_code=404, detail="해당 모델이 존재하지 않습니다.")
    
    return db_model

@router.put("/{model_id}", response_model=schemas.Model)
def update_model(model_id: int, model: schemas.ModelUpdate, db: Session = Depends(database.get_db)):
    ''' 모델 ID로 단일 모델 수정'''
    db_model = crud.update_model(db, model_id=model_id, model_update=model)
    
    if db_model is None:
        raise HTTPException(status_code=404, detail="모델을 찾을 수 없습니다.")
    
    return db_model

@router.delete("/{model_id}", response_model=schemas.Model)
def delete_model(model_id: int, db: Session = Depends(database.get_db)):
    ''' 모델 ID로 단일 모델 삭제 '''
    db_model = crud.delete_model(db, model_id=model_id)
    if db_model is None:
        raise HTTPException(status_code=404, detail="해당 모델을 찾을 수 없습니다.")
    
    return db_model
    