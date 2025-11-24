from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from typing import List, Optional

import database, crud
from common import schemas

''' 결과 테이블에 접근하여 데이터 처리하는 API 목록 '''

# 라우터 설정 : /results 로 시작
router = APIRouter(
    prefix="/results",
    tags=["Results"]    # 해당 테이블의 API들을 하나의 그룹으로 모아줌
)

@router.get("/", response_model=List[schemas.InspectionResult])
def read_results_by_run(run_id: int, skip: int = 0, limit: int = 100, db: Session = Depends(database.get_db)):
    db_results = crud.get_inspection_results_by_run(db, run_id=run_id, skip=skip, limit=limit)

    return db_results

@router.get("/{single_inspec_id}", response_model=schemas.InspectionResult)
def read_result(single_inspec_id: int, db: Session = Depends(database.get_db)):
    db_result = crud.get_inspection_result(db, single_inspec_id=single_inspec_id)
    if db_result is None:
        raise HTTPException(status_code=404, detail="해당 검사 결과가 존재하지 않습니다.")
    
    return db_result

@router.get("/", response_model=List[schemas.InspectionResult])
def read_results(run_id: Optional[int] = None, recipe_id: Optional[int] = None, model_id: Optional[int] = None,
                skip: int = 0, limit: int = 100, db: Session = Depends(database.get_db)):
    
    db_results = crud.get_inspection_results(
        db,
        run_id=run_id,
        recipe_id=recipe_id,
        model_id=model_id,
        skip=skip,
        limit=limit
    )
    return db_results