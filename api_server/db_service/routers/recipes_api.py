from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from typing import List

import crud, database
from common import schemas

''' 레시피 테이블에 접근하여 데이터 처리하는 API 목록 '''

# 라우터 설정 : /recipes 로 시작
router = APIRouter(
    prefix="/recipes",
    tags=["Recipes"]     # 해당 테이블의 API들을 하나의 그룹으로 모아줌
)

@router.post("/", response_model=schemas.Recipe)
def create_recipe(recipe: schemas.RecipeCreate, db: Session = Depends(database.get_db)):
    db_recipe = crud.get_recipe_by_model(db, model_id=recipe.model_id, recipe_name=recipe.recipe_name)
    if db_recipe:
        raise HTTPException(status_code=400, detail="모델에 해당 이름의 레시피가 이미 존재합니다.")
    
    return crud.create_recipe(db=db, recipe=recipe)

@router.get("/", response_model=List[schemas.Recipe])
def read_recipes(model_id: int, skip: int = 0, limit: int = 100, db: Session = Depends(database.get_db)):
    db_recipes = crud.get_recipes_by_model(db, model_id=model_id, skip=skip, limit=limit)
    
    return db_recipes

@router.get("/{recipe_id}", response_model=schemas.Recipe)
def read_recipe(recipe_id: int, db: Session = Depends(database.get_db)):
    db_recipe = crud.get_recipe(db, recipe_id=recipe_id)
    if db_recipe is None:
        raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")
    
    return db_recipe

@router.put("/{recipe_id}", response_model=schemas.Recipe)
def update_recipe(recipe_id: int, recipe: schemas.RecipeUpdate , db: Session = Depends(database.get_db)):
    db_recipe = crud.update_recipe(db, recipe_id=recipe_id, recipe_update=recipe)
    if db_recipe is None:
        raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")
    
    return db_recipe

@router.delete("/{recipe_id}", response_model=schemas.Recipe)
def delete_recipe(recipe_id: int, db: Session = Depends(database.get_db)):
    db_recipe = crud.delete_recipe(db, recipe_id=recipe_id)
    if db_recipe is None:
        raise HTTPException(status_code=404, detail="해당 레시피가 존재하지 않습니다.")
    
    return db_recipe