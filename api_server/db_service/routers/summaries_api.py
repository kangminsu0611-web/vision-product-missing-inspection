# 시간 별, 일별, 주별, 월별 등 생산 수량 집계하여 표현가능
from fastapi import APIRouter, Depends, HTTPException, Query
from sqlalchemy.orm import Session
from sqlalchemy import func, Date
from typing import List, Optional
from datetime import datetime

import database, crud
from common import schemas

''' 결과 집계 테이블에 접근하여 데이터 처리하는 API 목록 '''

# 라우터 설정 : /summaries 로 시작
router = APIRouter(
    prefix="/summaries",
    tags=["Summaries"]    # 해당 테이블의 API들을 하나의 그룹으로 모아줌
)

@router.get("/hourly", response_model=List[schemas.ResultSummary])
def read_summary_hourly(model_id: int, start_hour: datetime, end_hour: datetime, db: Session = Depends(database.get_db)):
    ''' 시간별 결과 집계 데이터 조회 '''
    db_summaries = crud.get_summaries_by_model_and_hour_range(
        db,
        model_id=model_id,
        start_hour=start_hour,
        end_hour=end_hour
    )

    return db_summaries

@router.get("/daily", response_model=List[schemas.DailySummary])
def read_summary_daily(model_id: int, start_day: datetime, end_day: datetime, db: Session = Depends(database.get_db)):
    ''' 일별 결과 집계 데이터 조회 '''
    db_summaries = crud.get_summaries_by_model_and_day_range(
        db,
        model_id=model_id,
        start_day=start_day,
        end_day=end_day
    )

    return db_summaries
