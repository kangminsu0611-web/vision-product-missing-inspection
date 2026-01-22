from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from sqlalchemy.exc import IntegrityError
from typing import List, Optional

import crud, database, tables
from common import schemas

''' 레시피 테이블에 접근하여 데이터 처리하는 API 목록 '''

# 라우터 설정 : /recipes 로 시작
router = APIRouter(
    prefix="/recipes",
    tags=["Recipes"]     # 해당 테이블의 API들을 하나의 그룹으로 모아줌
)

@router.post("/", response_model=schemas.Recipe)
def create_recipe(recipe: schemas.RecipeCreate, db: Session = Depends(database.get_db)):
    # 모델이 존재하는지 확인
    db_model = crud.get_model(db, model_id=recipe.model_id)
    if not db_model:
        raise HTTPException(status_code=404, detail="해당 모델이 존재하지 않습니다.")

    db_recipe = crud.get_recipe_by_model(db, model_id=recipe.model_id, recipe_name=recipe.recipe_name)
    if db_recipe:
        raise HTTPException(status_code=400, detail="모델에 해당 이름의 레시피가 이미 존재합니다.")
    
    return crud.create_recipe(db=db, recipe=recipe)

@router.get("/", response_model=List[schemas.Recipe])
def read_recipes(model_id: int, skip: int = 0, limit: int = 100, db: Session = Depends(database.get_db)):
    db_model = crud.get_model(db, model_id=model_id)
    if not db_model:
        raise HTTPException(status_code=404, detail="해당 모델이 존재하지 않습니다.")

    db_recipes = crud.get_recipes_by_model(db, model_id=model_id, skip=skip, limit=limit)
    
    return db_recipes

@router.get("/{recipe_id}", response_model=schemas.Recipe)
def read_recipe(recipe_id: int, model_id: Optional[int] = None, db: Session = Depends(database.get_db)):
    # model_id 전달받을 시, 해당 모델의 레시피인지 검증
    if model_id is not None:
        db_recipe = crud.get_recipe_by_id_and_model(db, recipe_id=recipe_id, model_id=model_id)
        if db_recipe is None:
            # 해당 레시피가 존재하는지 혹은 해당 모델에 속하는지 검증
            if crud.get_recipe(db, recipe_id=recipe_id) is None:
                raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")
            else:
                raise HTTPException(status_code=403, detail="요청한 모델에 속하지 않는 레시피입니다.")
        return db_recipe

    # recipe_id로 바로 조회
    db_recipe = crud.get_recipe(db, recipe_id=recipe_id)
    if db_recipe is None:
        raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")
    
    return db_recipe

@router.put("/{recipe_id}", response_model=schemas.Recipe)
def update_recipe(recipe_id: int, recipe: schemas.RecipeUpdate, model_id: Optional[int] = None, db: Session = Depends(database.get_db)):
    # model_id 전달받을 시, 해당 모델의 레시피인지 검증
    print(f"[디버그] model_id : {model_id}, recipe_id : {recipe_id}")
    if model_id is not None:
        db_recipe = crud.get_recipe_by_id_and_model(db, recipe_id=recipe_id, model_id=model_id)
        if db_recipe is None:
            if crud.get_recipe(db, recipe_id=recipe_id) is None:
                raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")
            else:
                raise HTTPException(status_code=403, detail="요청한 모델에 속하지 않는 레시피입니다.")
    else:
        db_recipe = crud.get_recipe(db, recipe_id=recipe_id)
        if db_recipe is None:
            raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")

    # 데이터 업데이트 후 반환
    updated = crud.update_recipe(db, recipe_id=recipe_id, recipe_update=recipe)
    return updated

@router.delete("/{recipe_id}", response_model=schemas.Recipe)
def delete_recipe(recipe_id: int, model_id: Optional[int] = None, db: Session = Depends(database.get_db)):
    # model_id 전달받을 시, 해당 모델의 레시피인지 검증
    if model_id is not None:
        db_recipe = crud.get_recipe_by_id_and_model(db, recipe_id=recipe_id, model_id=model_id)
        if db_recipe is None:
            if crud.get_recipe(db, recipe_id=recipe_id) is None:
                raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")
            else:
                raise HTTPException(status_code=403, detail="요청한 모델에 속하지 않는 레시피입니다.")
    else:
        db_recipe = crud.get_recipe(db, recipe_id=recipe_id)
        if db_recipe is None:
            raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")

    try:
        # 트랜잭션으로 묶기 - 계단식 삭제
        # 1. 검사 정보 조회
        inspection_infos = crud.get_inspection_infos_by_recipe(db, recipe_id=recipe_id)
        inspection_ids = [info.inspection_id for info in inspection_infos]
        
        # 2. 실행 기록 조회
        run_ids = db.query(tables.InspectionRuns.run_id).filter(
            tables.InspectionRuns.recipe_id == recipe_id
        ).all()
        run_ids = [r[0] for r in run_ids]
        
        # 3. 실행 기록의 결과 삭제 (InspectionResults)
        if run_ids:
            db.query(tables.InspectionResults).filter(
                tables.InspectionResults.run_id.in_(run_ids)
            ).delete(synchronize_session=False)
        
        # 4. 실행 기록 삭제 (InspectionRuns)
        if run_ids:
            db.query(tables.InspectionRuns).filter(
                tables.InspectionRuns.recipe_id == recipe_id
            ).delete(synchronize_session=False)
        
        # 5. 검사 정보 삭제 (InspectionInfo)
        for info in inspection_infos:
            db.delete(info)
        
        # 6. 레시피 삭제
        db.delete(db_recipe)
        
        # 한 번에 commit
        db.commit()
        
        return db_recipe
    except Exception as e:
        db.rollback()
        raise HTTPException(
            status_code=500, detail=f"레시피 삭제 중 오류 발생: {str(e)}"
        )