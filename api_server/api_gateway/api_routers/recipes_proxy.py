from typing import List, Optional
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(tags=["Proxy - Recipes"])


# ----------- 프록시 엔드포인트 : Recipes -----------
@router.post("/", response_model=schemas.Recipe)
async def proxy_create_recipe(recipe_create: schemas.RecipeCreate, model_id: Optional[int] = None):
    """프록시: 새로운 레시피 생성. model_id(쿼리파라미터)와 recipe_create(바디)를 조합해 DB 서비스로 전달"""
    data = recipe_create.model_dump()   # Body의 데이터들을 받아옴
    
    if model_id is not None:
        data["model_id"] = model_id         # 경로에 model_id가 포함되어 있다면 해당 model_id로 덮어씀

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="POST",
            path="/recipes/",
            json_data=data
        )
    
@router.get("/", response_model=List[schemas.Recipe])
async def proxy_read_recipes(model_id: int, skip: int = 0, limit: int = 100):
    """프록시: 모델 ID로 해당 레시피들 목록 조회. model_id는 필수 쿼리 파라미터"""
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path="/recipes/",
            params={"model_id": model_id, "skip": skip, "limit": limit}
        )
    
@router.get("/{recipe_id}", response_model=schemas.Recipe)
async def proxy_read_recipe(recipe_id: int, model_id: Optional[int] = None):
    """
    프록시: 단일 레시피 조회
    - 중첩 (/models/{model_id}/recipes/{recipe_id}): model_id와 recipe_id 둘 다 전달 → DB에서 검증
    - 직접 (/recipes/{recipe_id}): recipe_id만 전달 (model_id 생략)
    """
    params = {}
    if model_id is not None:
        params["model_id"] = model_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/recipes/{recipe_id}",
            params=params if params else None
        )

@router.put("/{recipe_id}", response_model=schemas.Recipe)
async def proxy_update_recipe(recipe_id: int, recipe_update: schemas.RecipeUpdate, model_id: Optional[int] = None):
    """
    프록시: 레시피 수정
    - 중첩: model_id와 recipe_id 둘 다 전달 → DB에서 검증
    - 직접: recipe_id만 전달
    """
    params = {}
    if model_id is not None:
        params["model_id"] = model_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="PUT",
            path=f"/recipes/{recipe_id}",
            json_data=recipe_update.model_dump(),
            params=params if params else None
        )
    
@router.delete("/{recipe_id}", response_model=schemas.Recipe)
async def proxy_delete_recipe(recipe_id: int, model_id: Optional[int] = None):
    """
    프록시: 레시피 삭제
    - 중첩: model_id와 recipe_id 둘 다 전달 → DB에서 검증
    - 직접: recipe_id만 전달
    """
    params = {}
    if model_id is not None:
        params["model_id"] = model_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="DELETE",
            path=f"/recipes/{recipe_id}",
            params=params if params else None
        )