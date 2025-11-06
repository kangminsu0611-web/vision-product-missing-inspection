from typing import List
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(prefix="/results", tags=["Proxy - Results"])


# ----------- 프록시 엔드포인트 : Results -----------
@router.get("/", response_model=List[schemas.InspectionResult])
async def proxy_read_results_by_run(run_id: int, skip: int = 0, limit: int = 100):
    
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/results/",
            params={"run_id" : run_id}
        )
    
@router.get("/{single_inspec_id}", response_model=schemas.InspectionResult)
async def proxy_read_result(single_inspec_id: int):
    
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/results/{single_inspec_id}"
        )