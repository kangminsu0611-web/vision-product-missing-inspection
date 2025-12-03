from typing import List, Optional
from fastapi import APIRouter, HTTPException
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(tags=["Proxy - ROIs"])


# ----------- 프록시 엔드포인트 : ROIs -----------
@router.get("/", response_model=List[schemas.ROISettings])
async def proxy_read_roi_settings(
    inspection_id: Optional[int] = None,
    skip: int = 0,
    limit: int = 100
):
    ''' [게이트웨이] inspection_id에 속한 ROI 설정 목록 조회 
    - nested: /infos/{inspection_id}/rois → inspection_id는 path parameter
    - direct: /rois?inspection_id=... → inspection_id는 query parameter
    '''
    if inspection_id is None:
        raise HTTPException(status_code=400, detail="'inspection_id'는 필수 파라미터입니다.")
    
    params = {"inspection_id": inspection_id, "skip": skip, "limit": limit}

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service='database',
            method='GET',
            path=f"/rois/",
            params=params
        )

@router.get("/{roi_id}", response_model=schemas.ROISettings)
async def proxy_read_roi_setting(
    roi_id: int,
    inspection_id: Optional[int] = None,
    recipe_id: Optional[int] = None,
    model_id: Optional[int] = None
):
    ''' [게이트웨이] ROI 설정 단일 조회 (검증 옵션) '''
    params = {}
    if inspection_id is not None:
        params["inspection_id"] = inspection_id
    if recipe_id is not None:
        params["recipe_id"] = recipe_id
    if model_id is not None:
        params["model_id"] = model_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/rois/{roi_id}",
            params=params if params else None
        )

@router.post("/", response_model=schemas.ROISettings)
async def proxy_create_roi_setting(
    inspection_id: Optional[int] = None,
    roi_create: Optional[schemas.ROISettingsCreate] = None
):
    ''' [게이트웨이] 새로운 ROI 설정을 생성하는 요청을 'db_service'로 전달(프록시)
    - nested: /infos/{inspection_id}/rois → inspection_id는 path parameter
    - direct: /rois → inspection_id는 body에 포함
    '''
    if roi_create is None:
        raise HTTPException(status_code=400, detail="요청 본문이 필요합니다.")
    
    data = roi_create.model_dump()
    
    # nested 경로에서 받은 inspection_id가 있으면 우선 사용
    if inspection_id is not None:
        data["inspection_id"] = inspection_id
    elif "inspection_id" not in data:
        raise HTTPException(status_code=400, detail="'inspection_id'는 필수 파라미터입니다.")

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service='database',
            method="POST",
            path=f"/rois/",
            json_data=data
        )

@router.put("/{roi_id}", response_model=schemas.ROISettings)
async def proxy_update_roi_setting(
    roi_id: int,
    roi_update: schemas.ROISettingsUpdate,
    inspection_id: Optional[int] = None,
    recipe_id: Optional[int] = None,
    model_id: Optional[int] = None
):
    ''' [게이트웨이] ROI 설정 수정 (검증 옵션) '''
    params = {}
    if inspection_id is not None:
        params["inspection_id"] = inspection_id
    if recipe_id is not None:
        params["recipe_id"] = recipe_id
    if model_id is not None:
        params["model_id"] = model_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="PUT",
            path=f"/rois/{roi_id}",
            json_data=roi_update.model_dump(),
            params=params if params else None
        )

@router.delete("/{roi_id}", response_model=schemas.ROISettings)
async def proxy_delete_roi_setting(
    roi_id: int,
    inspection_id: Optional[int] = None,
    recipe_id: Optional[int] = None,
    model_id: Optional[int] = None
):
    ''' [게이트웨이] ROI 설정 삭제 (검증 옵션) '''
    params = {}
    if inspection_id is not None:
        params["inspection_id"] = inspection_id
    if recipe_id is not None:
        params["recipe_id"] = recipe_id
    if model_id is not None:
        params["model_id"] = model_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="DELETE",
            path=f"/rois/{roi_id}",
            params=params if params else None
        )

