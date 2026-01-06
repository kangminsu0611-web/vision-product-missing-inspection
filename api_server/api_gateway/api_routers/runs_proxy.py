from datetime import datetime
from typing import List, Optional
from fastapi import APIRouter, Request
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(tags=["Proxy - Runs"])


# ----------- 프록시 엔드포인트 : Runs -----------
@router.post("/", response_model=schemas.InspectionRun)
async def proxy_create_run(run_create: schemas.InspectionRunCreate, recipe_id: Optional[int] = None, request: Request = None):
    ''' [게이트웨이] 검사 실행
    - 중첩 : /models/{model_id}/recipes/{recipe_id}/runs → recipe_id가 path로 채워짐
    - 직접 : /runs → recipe_id는 바디에 포함되어야 함
    '''
    correlation_id = request.headers.get("X-Correlation-ID", "unknown") if request else "unknown"
    seq_index = int(request.headers.get("X-Sequence-Index", "0")) + 1 if request else 2
    
    entry_log = f"[seq={seq_index}] runs_proxy 진입"
    print(f"[runs_proxy] [cid={correlation_id}] {entry_log}")
    
    data = run_create.model_dump()
    
    # 경로에 recipe_id가 포함되어 있다면 해당 recipe_id로 덮어씀
    if recipe_id is not None:
        data["recipe_id"] = recipe_id

    async with httpx.AsyncClient() as client:
        headers = {
            "X-Correlation-ID": correlation_id,
            "X-Sequence-Index": str(seq_index)
        }
        result = await forward_request(
            client=client,
            service="database",
            method="POST",
            path="/runs/",
            json_data=data,
            headers=headers
        )
        
        # 응답에 gateway 진입 로그 추가
        if isinstance(result, dict):
            if "execution_logs" not in result:
                result["execution_logs"] = []
            result["execution_logs"].insert(0, entry_log)
            exit_log = f"[seq={seq_index}] runs_proxy 응답 반환"
            result["execution_logs"].append(exit_log)
            print(f"[runs_proxy] [cid={correlation_id}] {exit_log}")
        
        return result

@router.get("/", response_model=List[schemas.InspectionRun])
async def proxy_read_runs(recipe_id: Optional[int] = None, model_id: Optional[int] = None, skip: int = 0, limit: int = 100, start_date: Optional[datetime] = None, end_date: Optional[datetime] = None):
    ''' [게이트웨이] 실행 기록들 조회
    - 중첩 : /models/{model_id}/recipes/{recipe_id}/runs → recipe_id와 model_id가 path로 채워짐
    - 직접 : /runs → recipe_id/model_id는 선택적 쿼리 필터
    '''
    params = {"skip": skip, "limit": limit}
    if recipe_id is not None:
        params["recipe_id"] = recipe_id
    if model_id is not None:
        params["model_id"] = model_id
    if start_date:
        params["start_date"] = start_date.isoformat()
    if end_date:
        params["end_date"] = end_date.isoformat()

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path="/runs/",
            params=params if params else None
        )


@router.get("/{run_id}", response_model=schemas.InspectionRun)
async def proxy_read_run(run_id: int, recipe_id: Optional[int] = None, model_id: Optional[int] = None):
    ''' [게이트웨이] 단건 조회
    - 중첩: /models/{model_id}/recipes/{recipe_id}/runs/{run_id} → recipe_id/model_id 전달해 DB에서 관계 검증
    - 직접: /runs/{run_id} → recipe_id/model_id 생략 가능
    '''
    params = {}
    if recipe_id is not None:
        params["recipe_id"] = recipe_id
    if model_id is not None:
        params["model_id"] = model_id

    async with httpx.AsyncClient() as client:
        return await forward_request(
            client=client,
            service="database",
            method="GET",
            path=f"/runs/{run_id}",
            params=params if params else None
        )