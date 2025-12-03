from fastapi import Depends, HTTPException
from sqlalchemy.orm import Session
from typing import Optional

import crud, database, tables

def get_verified_inspection_info(
    inspection_id: int,
    recipe_id: Optional[int] = None,
    model_id: Optional[int] = None,
    db: Session = Depends(database.get_db)
) -> tables.InspectionInfo:
    '''
    Info의 존재 여부와 부모(Model/Recipe)의 관계를 검증하고,
    실패 시 에러 발생 및 처리
    성공 시 db_info 객체 반환
    '''
    db_info = None
    
    # model_id 전달받을 시, 해당 모델의 레시피인지 검증
    if model_id is not None and recipe_id is not None:
        db_recipe = crud.get_recipe_by_id_and_model(db, recipe_id=recipe_id, model_id=model_id)
        if db_recipe is None:
            # 해당 레시피가 존재하는지 혹은 해당 모델에 속하는지 검증
            if crud.get_recipe(db, recipe_id=recipe_id) is None:
                raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")
            else:
                raise HTTPException(status_code=403, detail="요청한 모델에 속하지 않는 레시피입니다.")
        # 해당 레시피에 검사 정보가 존재하는지 검증
        db_info = crud.get_inspection_info_by_id_and_recipe(db, inspection_id=inspection_id, recipe_id=recipe_id)
        if db_info is None:
            if crud.get_inspection_info(db, inspection_id=inspection_id) is None:
                raise HTTPException(status_code=404, detail="해당 검사 정보가 존재하지 않습니다.")
            else:
                raise HTTPException(status_code=403, detail="요청한 레시피에 해당 검사 정보가 존재하지 않습니다.")
    # model_id 없이 recipe_id만 전달 받았을 때,
    elif recipe_id is not None:
        db_info = crud.get_inspection_info_by_id_and_recipe(db, inspection_id=inspection_id, recipe_id=recipe_id)
        if db_info is None:
            raise HTTPException(status_code=404, detail="해당 검사 정보가 존재하지 않습니다.")
        else:
            raise HTTPException(status_code=403, detail="요청한 레시피에 해당 검사 정보가 존재하지 않습니다.")
    # inspection_id로 검사 정보 Direct 조회
    else:
        db_info = crud.get_inspection_info(db, inspection_id=inspection_id)
        if db_info is None:
            raise HTTPException(status_code=404, detail="해당 검사 정보가 존재하지 않습니다.") 
    
    return db_info

def get_verified_roi_setting(
    roi_id: int,
    inspection_id: Optional[int] = None,
    recipe_id: Optional[int] = None,
    model_id: Optional[int] = None,
    db: Session = Depends(database.get_db)
) -> tables.ROISettings:
    '''
    ROI 설정의 존재 여부와 부모(InspectionInfo/Recipe/Model)의 관계를 검증하고,
    실패 시 에러 발생 및 처리
    성공 시 db_roi 객체 반환
    '''
    db_roi = crud.get_roi_setting(db, roi_id=roi_id)
    if db_roi is None:
        raise HTTPException(status_code=404, detail="해당 ROI 설정이 존재하지 않습니다.")
    
    # inspection_id로 검증
    if inspection_id is not None:
        if db_roi.inspection_id != inspection_id:
            raise HTTPException(status_code=403, detail="요청한 검사 정보에 해당 ROI 설정이 존재하지 않습니다.")
    
    # recipe_id 또는 model_id로 추가 검증 (선택적)
    if recipe_id is not None or model_id is not None:
        db_info = crud.get_inspection_info(db, inspection_id=db_roi.inspection_id)
        if db_info is None:
            raise HTTPException(status_code=404, detail="ROI 설정과 연결된 검사 정보를 찾을 수 없습니다.")
        
        if recipe_id is not None:
            if db_info.recipe_id != recipe_id:
                raise HTTPException(status_code=403, detail="요청한 레시피에 해당 ROI 설정이 존재하지 않습니다.")
        
        if model_id is not None:
            db_recipe = crud.get_recipe(db, recipe_id=db_info.recipe_id)
            if db_recipe is None:
                raise HTTPException(status_code=404, detail="레시피를 찾을 수 없습니다.")
            if db_recipe.model_id != model_id:
                raise HTTPException(status_code=403, detail="요청한 모델에 해당 ROI 설정이 존재하지 않습니다.")
    
    return db_roi