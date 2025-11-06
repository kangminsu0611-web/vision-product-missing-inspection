from typing import List
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(prefix="/infos", tags=["Proxy - Infos"])


# ----------- 프록시 엔드포인트 : Infos -----------
@router.get("/", response_model=List[schemas.InspectionInfo])
async def proxy_read_inspection_infos(recipe_id: int, skip: int = 0, limit: int = 100):
    ''' [게이트웨이] 레시피 ID로 해당 레시피의 검사 정보들 조회하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service='database',
            method='GET',
            path=f"/infos/",
            params={"recipe_id": recipe_id, "skip": skip, "limit": limit}
        )
    
@router.get("/{inspection_id}", response_model=schemas.InspectionInfo)
async def proxy_read_inspection_info(inspection_id: int):
    ''' [게이트웨이] 검사 ID로 단일 검사 정보 조회하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/infos/{inspection_id}"
        )
    
@router.post("/", response_model=schemas.InspectionInfo)
async def proxy_create_inspection_info(info_create: schemas.InspectionInfoCreate):
    ''' [게이트웨이] 새로운 검사를 생성하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service='database',
            method="POST",
            path=f"/infos/",
            json_data=info_create.model_dump()
        )
    
@router.put("/{inspection_id}", response_model=schemas.InspectionInfo)
async def proxy_update_inspection_info(inspection_id: int, update_info: schemas.InspectionInfoUpdate):
    ''' [게이트웨이] 검사 ID로 기존 검사 정보 수정하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="PUT",
            path=f"/infos/{inspection_id}",
            json_data=update_info.model_dump()
        )
    
@router.delete("/{inspection_id}", response_model=schemas.InspectionInfo)
async def proxy_delete_inspection_info(inspection_id: int):
    ''' [게이트웨이] 검사 ID로 기존 검사 정보 삭제하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="DELETE",
            path=f"/infos/{inspection_id}"
        )