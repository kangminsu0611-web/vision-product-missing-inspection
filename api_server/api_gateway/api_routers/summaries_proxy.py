from datetime import datetime
from typing import List
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(prefix="/summaries", tags=["Proxy - Summaries"])


# ----------- 프록시 엔드포인트 : Summaries -----------
@router.get("/hourly", response_model=List[schemas.ResultSummary])
async def proxy_read_summary_hourly(model_id: int, start_hour: datetime, end_hour: datetime):

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path="/summaries/hourly",
            params={"model_id": model_id, "start_hour": start_hour.isoformat(), "end_hour": end_hour.isoformat()}
        )
    
@router.get("/daily", response_model=List[schemas.DailySummary])
async def proxy_read_summary_daily(model_id: int, start_day: datetime, end_day: datetime):

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path="/summaries/daily",
            params={"model_id": model_id, "start_day": start_day.isoformat(), "end_day": end_day.isoformat()}
        )