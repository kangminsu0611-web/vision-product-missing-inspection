from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from typing import List, Optional, Dict
from datetime import datetime
import asyncio
import httpx

import database, crud, tables
from common import schemas

''' 실행 기록 테이블에 접근하여 데이터 처리하는 API 목록 '''

# 라우터 설정 : /runs 로 시작
router = APIRouter(
    prefix="/runs",
    tags=["Runs"]    # 해당 테이블의 API들을 하나의 그룹으로 모아줌
)

@router.get("/{run_id}", response_model=schemas.InspectionRun)
def read_run(run_id: int, db: Session = Depends(database.get_db)):
    db_run = crud.get_inspection_run(db, run_id=run_id)
    if db_run is None:
        raise HTTPException(status_code=404, detail="해당 검사 기록이 존재하지 않습니다.")
    
    return db_run

@router.get("/", response_model=List[schemas.InspectionRun])
def read_runs(skip: int = 0, limit: int = 100, start_date: Optional[datetime] = None, end_date: Optional[datetime] = None, db: Session = Depends(database.get_db)):
    if start_date and end_date:
        db_runs = crud.get_inspection_runs_by_date(db, start_date=start_date, end_date=end_date, skip=skip, limit=limit)
    else:
        db_runs = crud.get_inspection_runs(db, skip=skip, limit=limit) 

    return db_runs

@router.post("/", response_model=schemas.InspectionRun)
async def run_inspection(run: schemas.InspectionRunCreate, db: Session = Depends(database.get_db)):
    ''' 클라이언트에서 검사를 실행했을 때 '''
    db_recipe = crud.get_recipe(db, recipe_id=run.recipe_id)
    if not db_recipe:
        raise HTTPException(status_code=404, detail="해당 레시피를 찾을 수 없습니다.")

    db_run = crud.create_inspection_run(db, run=run)

    inspection_infos = crud.get_inspection_infos_by_recipe(db, recipe_id=run.recipe_id) # 저장된 레시피의 모든 검사 정보를 가져옴

    tasks_by_type: Dict[str, List[tables.InspectionInfo]] = {}
    for info in inspection_infos:
        if info.inspection_type not in tasks_by_type:
            tasks_by_type[info.inspection_type] = []
        tasks_by_type[info.inspection_type].append(info)

    tasks_to_run = []
    async with httpx.AsyncClient() as client:
        for inspection_type, items in tasks_by_type.items():
            if inspection_type == "Pattern Match" or inspection_type == "Pattern":
                service_url = "http://pattern_checker:8000/inspect"     # 패턴검사 컨테이너 주소
                tasks_to_run.append(call_checker_service(client, service_url, items))
            elif inspection_type == "Brightness" or inspection_type == "Brightness Check":
                service_url = "http://brightness_checker:8000/inspect"  # 명암검사 컨테이너 주소
                tasks_to_run.append(call_checker_service(client, service_url, items))
    
        results_from_checkers = await asyncio.gather(*tasks_to_run)

    # 모든 결과 DB에 저장
    target_hour = db_run.inspection_time.replace(minute=0, second=0, microsecond=0)
    final_result_is_ok = True

    for result_list in results_from_checkers:
        for result_data_dict in result_list:

            try:
                result_schema = schemas.InspectionResultCreate(**result_data_dict)
            except Exception as e:
                print(f"스키마 변환 오류: {e}, 데이터: {result_data_dict}")
                final_result_is_ok = False
                continue

            db_result = crud.create_inspection_result(
                db=db,
                result=result_schema,
                run_id=db_run.run_id,
                inspection_id=result_data_dict["inspection_id"]
            )

            if not db_result.result:
                final_result_is_ok = False

            crud.increase_summary_count(
                db=db,
                model_id=db_recipe.model_id,
                target_hour=target_hour,
                is_ok=db_result.result
            )

    db_run.overall_result = final_result_is_ok
    db.commit()
    db.refresh(db_run)

    return db_run

async def call_checker_service(client: httpx.AsyncClient, service_url: str, items: List[tables.InspectionInfo]):

    payload = [
        {
            "inspection_id" : item.inspection_id,
            "parameters" : item.parameters
            # 템플릿 이미지 경로도 추가
        }
        for item in items
    ]

    try:
        response = await client.post(service_url, json=payload, timeout=30.0)
        response.raise_for_status()
        return response.json()
    except httpx.RequestError as e:
        return [{"inspection_id": info.inspection_id, "result": False, "details": {"error": f" 서비스 호출 실패: {service_url}"}} for info in items]