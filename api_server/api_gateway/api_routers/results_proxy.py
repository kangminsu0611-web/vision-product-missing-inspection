from typing import List
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(prefix="/results", tags=["Proxy - Results"])


# ----------- 프록시 엔드포인트 : Results -----------
@router.get("/", response_model=List[schemas.InspectionResult])
async def proxy_read_results_by_run(run_id: int, skip: int = 0, limit: int = 100):
    ''' [게이트웨이] 실행 ID로 해당 기록의 모든 검사 결과 조회하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/results/",
            params={"run_id" : run_id, "skip": skip, "limit": limit}
        )
    
@router.get("/{single_inspec_id}", response_model=schemas.InspectionResult)
async def proxy_read_result(single_inspec_id: int):
    ''' [게이트웨이] 검사 ID로 해당 검사 기록 조회하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/results/{single_inspec_id}"
        )