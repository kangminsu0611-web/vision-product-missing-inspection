from datetime import datetime
from typing import List
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(tags=["Proxy - Summaries"])


# ----------- 프록시 엔드포인트 : Summaries -----------
@router.get("/hourly", response_model=List[schemas.ResultSummary])
async def proxy_read_summary_hourly(model_id: int, start_hour: datetime, end_hour: datetime):
    ''' [게이트웨이] 모델 ID로 지정 시간 내 시간 당 생산량 조회하는 요청을 'db_service'로 전달(프록시) '''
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
    ''' [게이트웨이] 모델 ID로 지정 일자 내 일별 생산량 조회하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path="/summaries/daily",
            params={"model_id": model_id, "start_day": start_day.isoformat(), "end_day": end_day.isoformat()}
        )


@router.get("/roi_ng_counts", response_model=List[schemas.RoiNgCount])
async def proxy_read_roi_ng_counts(model_id: int, start_hour: datetime, end_hour: datetime):
    ''' [게이트웨이] 모델·기간 기준 ROI별 NG 건수 조회 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path="/summaries/roi_ng_counts",
            params={"model_id": model_id, "start_hour": start_hour.isoformat(), "end_hour": end_hour.isoformat()}
        )