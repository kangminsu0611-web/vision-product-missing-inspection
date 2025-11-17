from typing import List, Optional
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(tags=["Proxy - Parts"])


# ----------- 프록시 엔드포인트 : Parts -----------
@router.post("/", response_model=schemas.Part)
async def proxy_create_part(part_create: schemas.PartCreate, model_id: Optional[int] = None):
    ''' [게이트웨이] 단일 부품 생성하는 요청을 'db_service'로 전달(프록시) '''
    # 전달받은 정보를 딕셔너리로 변환 후 model_id에 맞게 지정
    data = part_create.model_dump()
    
    if model_id is not None:
        data["model_id"] = model_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="POST",
            path=f"/parts/",
            json_data=data
        )
    
@router.get("/", response_model=List[schemas.Part])
async def proxy_get_parts(model_id: int, skip: int = 0, limit: int = 100):
    ''' [게이트웨이] 모델 ID로 해당 모델 부품 정보들 조회하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/parts/",
            params={"model_id": model_id, "skip": skip, "limit": limit}
        )

@router.get("/{part_id}", response_model=schemas.Part)
async def proxy_get_part(part_id: int, model_id: Optional[int] = None):
    ''' [게이트웨이] nested: model_id와 part_id로 검증. direct: part_id만 '''
    params = {}
    if model_id is not None:
        params["model_id"] = model_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/parts/{part_id}",
            params=params if params else None
        )
    
@router.put("/{part_id}", response_model=schemas.Part)
async def proxy_update_part(part_id: int, part_update: schemas.PartUpdate, model_id: Optional[int] = None):
    ''' [게이트웨이] nested: model_id와 part_id로 검증. direct: part_id만 '''
    params = {}
    if model_id is not None:
        params["model_id"] = model_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="PUT",
            path=f"/parts/{part_id}",
            json_data=part_update.model_dump(),
            params=params if params else None
        )
    
@router.delete("/{part_id}", response_model=schemas.Part)
async def proxy_delete_part(part_id: int, model_id: Optional[int] = None):
    ''' [게이트웨이] nested: model_id와 part_id로 검증. direct: part_id만 '''
    params = {}
    if model_id is not None:
        params["model_id"] = model_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="DELETE",
            path=f"/parts/{part_id}",
            params=params if params else None
        )