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
    """검사 정보 검증 및 반환"""
    # model_id와 recipe_id 모두 전달받은 경우
    if model_id is not None and recipe_id is not None:
        db_info = crud.get_inspection_info_by_id_and_recipe(db, inspection_id, recipe_id)
        if not db_info:
            # 레시피 검증
            db_recipe = crud.get_recipe_by_id_and_model(db, recipe_id, model_id)
            if not db_recipe:
                if not crud.get_recipe(db, recipe_id):
                    raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")
                raise HTTPException(status_code=403, detail="요청한 모델에 속하지 않는 레시피입니다.")
            # 검사 정보 검증
            if not crud.get_inspection_info(db, inspection_id):
                raise HTTPException(status_code=404, detail="해당 검사 정보가 존재하지 않습니다.")
            raise HTTPException(status_code=403, detail="요청한 레시피에 해당 검사 정보가 존재하지 않습니다.")
        return db_info
    
    # recipe_id만 전달받은 경우
    elif recipe_id is not None:
        db_info = crud.get_inspection_info_by_id_and_recipe(db, inspection_id, recipe_id)
        if not db_info:
            if not crud.get_inspection_info(db, inspection_id):
                raise HTTPException(status_code=404, detail="해당 검사 정보가 존재하지 않습니다.")
            raise HTTPException(status_code=403, detail="요청한 레시피에 해당 검사 정보가 존재하지 않습니다.")
        return db_info
    
    # inspection_id만으로 조회
    else:
        db_info = crud.get_inspection_info(db, inspection_id)
        if not db_info:
            raise HTTPException(status_code=404, detail="해당 검사 정보가 존재하지 않습니다.")
        return db_info
