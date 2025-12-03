from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from sqlalchemy.exc import IntegrityError
from typing import List, Optional

import database, crud, dependencies, tables
from common import schemas

''' ROI 설정 테이블에 접근하여 데이터 처리하는 API 목록 '''

# 라우터 설정 : /rois 로 시작
router = APIRouter(
    prefix="/rois",
    tags=["ROIs"]    # 해당 테이블의 API들을 하나의 그룹으로 모아줌
)

@router.get("/", response_model=List[schemas.ROISettings])
def read_roi_settings(inspection_id: Optional[int] = None, skip: int = 0, limit: int = 100, db: Session = Depends(database.get_db)):
    """
    ROI 설정 목록 조회
    inspection_id 필수 쿼리 파라미터
    """
    if inspection_id is None:
        raise HTTPException(
            status_code=400, 
            detail="필터가 없습니다. 'inspection_id' 쿼리 파라미터가 필수입니다."
        )
    
    db_rois = crud.get_roi_settings_by_inspection(db, inspection_id=inspection_id, skip=skip, limit=limit)
    return db_rois

@router.get("/{roi_id}", response_model=schemas.ROISettings)
def read_roi_setting(
    roi_id: int,
    inspection_id: Optional[int] = None,
    recipe_id: Optional[int] = None,
    model_id: Optional[int] = None,
    db: Session = Depends(database.get_db)
):
    """
    ROI 설정 단일 조회
    """
    db_roi = dependencies.get_verified_roi_setting(
        db=db,
        roi_id=roi_id,
        inspection_id=inspection_id,
        recipe_id=recipe_id,
        model_id=model_id
    )
    return db_roi

@router.post("/", response_model=schemas.ROISettings)
def create_roi_setting(roi: schemas.ROISettingsCreate, db: Session = Depends(database.get_db)):
    """
    ROI 설정 생성
    """
    # InspectionInfo가 존재하는지 확인
    db_info = crud.get_inspection_info(db, inspection_id=roi.inspection_id)
    if not db_info:
        raise HTTPException(status_code=404, detail="해당 검사 정보가 존재하지 않습니다.")
    
    db_roi = crud.create_roi_setting(db, roi)
    return db_roi

@router.put("/{roi_id}", response_model=schemas.ROISettings)
def update_roi_setting(
    roi_id: int,
    roi_update: schemas.ROISettingsUpdate,
    inspection_id: Optional[int] = None,
    recipe_id: Optional[int] = None,
    model_id: Optional[int] = None,
    db: Session = Depends(database.get_db)
):
    """
    ROI 설정 수정
    """
    # ROI 존재 및 권한 검증
    db_roi = dependencies.get_verified_roi_setting(
        db=db,
        roi_id=roi_id,
        inspection_id=inspection_id,
        recipe_id=recipe_id,
        model_id=model_id
    )
    
    updated = crud.update_roi_setting(db, roi_id=roi_id, roi_update=roi_update)
    return updated

@router.delete("/{roi_id}", response_model=schemas.ROISettings)
def delete_roi_setting(
    roi_id: int,
    inspection_id: Optional[int] = None,
    recipe_id: Optional[int] = None,
    model_id: Optional[int] = None,
    db: Session = Depends(database.get_db)
):
    """
    ROI 설정 삭제
    """
    # ROI 존재 및 권한 검증
    db_roi = dependencies.get_verified_roi_setting(
        db=db,
        roi_id=roi_id,
        inspection_id=inspection_id,
        recipe_id=recipe_id,
        model_id=model_id
    )
    
    deleted = crud.delete_roi_setting(db, roi_id=roi_id)
    return deleted

