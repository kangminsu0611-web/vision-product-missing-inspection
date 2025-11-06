from typing import List
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(prefix="/recipes", tags=["Proxy - Recipes"])


# ----------- 프록시 엔드포인트 : Recipes -----------
@router.post("/", response_model=schemas.Recipe)
async def proxy_create_recipe(recipe_create: schemas.RecipeCreate):
    ''' [게이트웨이] 새로운 레시피 생성하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="POST",
            path=f"/recipes/",
            json_data=recipe_create.model_dump()
        )
    
@router.get("/", response_model=List[schemas.Recipe])
async def proxy_read_recipes(model_id: int, skip: int = 0, limit: int = 100):
    ''' [게이트웨이] 모델 ID로 해당 모델의 레시피들 조회하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/recipes/",
            params={"model_id": model_id, "skip": skip, "limit": limit}
        )
    
@router.get("/{recipe_id}", response_model=schemas.Recipe)
async def proxy_read_recipe(recipe_id: int):
    ''' [게이트웨이] 레시피 ID로 단일 레시피 정보 조회하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/recipes/{recipe_id}"
        )

@router.put("/{recipe_id}", response_model=schemas.Recipe)
async def proxy_update_recipe(recipe_id: int, recipe_update: schemas.RecipeUpdate):
    ''' [게이트웨이] 레시피 ID로 단일 레시피 정보 수정하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="PUT",
            path=f"/recipes/{recipe_id}",
            json_data=recipe_update.model_dump()
        )
    
@router.delete("/{recipe_id}", response_model=schemas.Recipe)
async def proxy_delete_recipe(recipe_id: int):
    ''' [게이트웨이] 레시피 ID로 단일 레시피 정보 삭제하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="DELETE",
            path=f"/recipes/{recipe_id}"
        )