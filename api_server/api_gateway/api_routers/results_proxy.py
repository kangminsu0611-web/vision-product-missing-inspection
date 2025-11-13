from typing import List, Optional
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(tags=["Proxy - Results"])


# ----------- 프록시 엔드포인트 : Results -----------
@router.get("/", response_model=List[schemas.InspectionResult])
async def proxy_read_results_by_run(model_id: Optional[int] = None, recipe_id: Optional[int] = None, run_id: Optional[int] = None, skip: int = 0, limit: int = 100):
    ''' [게이트웨이] 모든 부모 ID로 해당 기록의 모든 검사 결과 조회하는 요청을 'db_service'로 전달(프록시) 
        GET /models/{model_id}/recipes/{recipe_id}/runs/{run_id}/results/ '''
    params = {
        "skip": skip,
        "limit": limit
    }
    if run_id is not None:
        params["run_id"] = run_id
    if recipe_id is not None:
        params["recipe_id"] = recipe_id
    if model_id is not None:
        params["model_id"] = model_id
    
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/results/",
            params=params if params else None
        )
    
@router.get("/{single_inspec_id}", response_model=schemas.InspectionResult)
async def proxy_read_result(single_inspec_id: int, run_id: Optional[int] = None, recipe_id: Optional[int] = None, model_id: Optional[int] = None):
    ''' [게이트웨이] 검사 ID로 해당 검사 기록 조회하는 요청을 'db_service'로 전달(프록시) '''
    params = {}
    if run_id is not None:
        params["run_id"] = run_id
    if recipe_id is not None:
        params["recipe_id"] = recipe_id
    if model_id is not None:
        params["model_id"] = model_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/results/{single_inspec_id}",
            params=params if params else None
        )