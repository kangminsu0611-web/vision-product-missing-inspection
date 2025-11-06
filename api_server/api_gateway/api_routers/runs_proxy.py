from datetime import datetime
from typing import List, Optional
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(prefix="/runs", tags=["Proxy - Runs"])


# ----------- 프록시 엔드포인트 : Runs -----------
@router.get("/{run_id}", response_model=schemas.InspectionRun)
async def proxy_read_run(run_id: int):
    ''' [게이트웨이] 실행 ID로 단일 실행 기록 조회하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/runs/{run_id}"
        )
    
@router.get("/", response_model=List[schemas.InspectionRun])
async def proxy_read_runs(skip: int = 0, limit: int = 100, start_date: Optional[datetime] = None, end_date: Optional[datetime] = None):
    ''' [게이트웨이] 지정한 날짜 내 실행 기록들 조회하는 요청을 'db_service'로 전달(프록시) '''
    params = {"skip": skip, "limit": limit}
    if start_date:
        params["start_date"] = start_date.isoformat()
    if end_date:
        params["end_date"] = end_date.isoformat()

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/runs/",
            params=params
        )