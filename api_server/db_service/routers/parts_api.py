from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from sqlalchemy.exc import IntegrityError
from typing import List, Optional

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
    db_model = crud.get_model(db, model_id=model_id)
    if not db_model:
        raise HTTPException(status_code=404, detail="해당 모델이 존재하지 않습니다.")
    
    db_parts = crud.get_parts_by_model(db, model_id=model_id, skip=skip, limit=limit)
    
    return db_parts

@router.get("/{part_id}", response_model=schemas.Part)
def read_part(part_id: int, model_id: Optional[int] = None, db: Session = Depends(database.get_db)):
    # model_id 전달받을 시, 해당 모델의 부품인지 검증
    if model_id is not None:
        db_part = crud.get_part_by_id_and_model(db, part_id=part_id, model_id=model_id)
        if db_part is None:
            # 해당 부품이 존재하는지 혹은 해당 모델에 속하는지 검증
            if crud.get_part(db, part_id=part_id) is None:
                raise HTTPException(status_code=404, detail="해당 부품이 존재하지 않습니다.")
            else:
                raise HTTPException(status_code=403, detail="요청한 모델에 속하지 않는 부품입니다.")
        return db_part

    # part_id로 바로 조회
    db_part = crud.get_part(db, part_id=part_id)
    print(db_part)
    if db_part is None:
        raise HTTPException(status_code=404, detail="[parts] 해당 부품이 존재하지 않습니다.")
    
    return db_part

@router.put("/{part_id}", response_model=schemas.Part)
def update_part(part_id: int, part: schemas.PartUpdate, model_id: Optional[int] = None, db: Session = Depends(database.get_db)):
    # model_id 전달받을 시, 해당 모델의 부품인지 검증
    if model_id is not None:
        db_part = crud.get_part_by_id_and_model(db, part_id=part_id, model_id=model_id)
        if db_part is None:
            # 해당 부품이 존재하는지 혹은 해당 모델에 속하는지 검증
            if crud.get_part(db, part_id=part_id) is None:
                raise HTTPException(status_code=404, detail="해당 부품이 존재하지 않습니다.")
            else:
                raise HTTPException(status_code=403, detail="요청한 모델에 속하지 않는 부품입니다.")
    else:
        db_part = crud.get_part(db, part_id=part_id)
        if db_part is None:
            raise HTTPException(status_code=404, detail="해당 부품이 존재하지 않습니다.")
    
    db_part = crud.update_part(db, part_id=part_id, part_update=part)
    if db_part is None:
        raise HTTPException(status_code=404, detail="해당 부품이 존재하지 않습니다.")
    
    return db_part

@router.delete("/{part_id}", response_model=schemas.Part)
def delete_part(part_id: int, model_id: Optional[int] = None, db: Session = Depends(database.get_db)):
    # model_id 전달받을 시, 해당 모델의 부품인지 검증
    if model_id is not None:
        db_part = crud.get_part_by_id_and_model(db, part_id=part_id, model_id=model_id)
        if db_part is None:
            # 해당 부품이 존재하는지 혹은 해당 모델에 속하는지 검증
            if crud.get_part(db, part_id=part_id) is None:
                raise HTTPException(status_code=404, detail="해당 부품이 존재하지 않습니다.")
            else:
                raise HTTPException(status_code=403, detail="요청한 모델에 속하지 않는 부품입니다.")
                
    try:
        db_part = crud.delete_part(db, part_id=part_id)

        if db_part is None:
            raise HTTPException(status_code=404, detail="해당 부품이 존재하지 않습니다.")

        return db_part
    except IntegrityError:
        db.rollback()
        raise HTTPException(
            status_code=409, detail="이 부품을 참조하는 '검사 정보'가 존재하여 삭제할 수 없습니다."
        )