from typing import List, Optional
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(tags=["Proxy - Infos"])


# ----------- 프록시 엔드포인트 : Infos -----------
@router.get("/", response_model=List[schemas.InspectionInfo])
async def proxy_read_inspection_infos(recipe_id: int, skip: int = 0, limit: int = 100):
    ''' [게이트웨이] recipe_id에 속한 검사 정보 목록 조회 '''
    params = {"recipe_id": recipe_id, "skip": skip, "limit": limit}

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service='database',
            method='GET',
            path=f"/infos/",
            params=params
        )
    
@router.get("/{inspection_id}", response_model=schemas.InspectionInfo)
async def proxy_read_inspection_info(inspection_id: int, recipe_id: Optional[int] = None):
    ''' [게이트웨이] nested:recipe_id, inspection_id로 검증. direct: inspection_id만 '''
    params = {}
    if recipe_id is not None:
        params["recipe_id"] = recipe_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/infos/{inspection_id}",
            params=params if params else None
        )
    
@router.post("/", response_model=schemas.InspectionInfo)
async def proxy_create_inspection_info(recipe_id: int, info_create: schemas.InspectionInfoCreate):
    ''' [게이트웨이] 새로운 검사를 생성하는 요청을 'db_service'로 전달(프록시)
    - nested: /recipes/{recipe_id}/infos → recipe_id 검증
    - direct: /infos → recipe_id만 사용
    '''
    data = info_create.model_dump()
    data["recipe_id"] = recipe_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service='database',
            method="POST",
            path=f"/infos/",
            json_data=data
        )
    
@router.put("/{inspection_id}", response_model=schemas.InspectionInfo)
async def proxy_update_inspection_info(inspection_id: int, update_info: schemas.InspectionInfoUpdate, recipe_id: Optional[int] = None):
    ''' [게이트웨이] nested: recipe_id, inspection_id로 검증. direct: inspection_id만 '''
    params = {}
    if recipe_id is not None:
        params["recipe_id"] = recipe_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="PUT",
            path=f"/infos/{inspection_id}",
            json_data=update_info.model_dump(),
            params=params if params else None
        )
    
@router.delete("/{inspection_id}", response_model=schemas.InspectionInfo)
async def proxy_delete_inspection_info(inspection_id: int, recipe_id: Optional[int] = None):
    ''' [게이트웨이] nested: model_id, recipe_id, inspection_id로 검증. direct: inspection_id만 '''
    params = {}
    if recipe_id is not None:
        params["recipe_id"] = recipe_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="DELETE",
            path=f"/infos/{inspection_id}",
            params=params if params else None
        )