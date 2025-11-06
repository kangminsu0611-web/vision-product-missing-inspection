from typing import List
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(prefix="/parts", tags=["Proxy - Parts"])


# ----------- 프록시 엔드포인트 : Parts -----------
@router.post("/", response_model=schemas.Part)
async def proxy_create_part(part_create: schemas.PartCreate):

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="POST",
            path=f"/parts/",
            json_data=part_create.model_dump()
        )
    
@router.get("/", response_model=List[schemas.Part])
async def proxy_get_parts(model_id: int, skip: int = 0, limit: int = 100):

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/parts/",
            params={"model_id": model_id, "skip": skip, "limit": limit}
        )

@router.get("/{part_id}", response_model=schemas.Part)
async def proxy_get_part(part_id: int):

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/parts/{part_id}"
        )
    
@router.put("/{part_id}", response_model=schemas.Part)
async def proxy_update_part(part_id: int, part_update: schemas.PartUpdate):

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="PUT",
            path=f"/parts/{part_id}",
            json_data=part_update.model_dump()
        )
    
@router.delete("/{part_id}", response_model=schemas.Part)
async def proxy_delete_part(part_id: int):

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="DELETE",
            path=f"/parts/{part_id}"
        )