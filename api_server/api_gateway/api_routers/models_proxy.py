from typing import List
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(prefix="/models", tags=["Proxy - Models"])



# =======================================================================
# 테이블 별 게이트웨이 프록시 생성해주고 모듈화 진행
# 다 작성 후 라이브러리 정리하기.
# 공통 함수는 utils로 따로 빼서 관리
# DB 라우터랑 게이트웨이 라우터랑 1:1로 매핑해주기
# 스키마는 절대경로로 불러온다.
# =======================================================================



# ----------- 프록시 엔드포인트 : Models -----------
@router.post("/", response_model=schemas.Model)
async def proxy_create_model(model_create: schemas.ModelCreate):
    ''' [게이트웨이] 새로운 모델 생성하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
        client=client,
        service="database",
        method="POST",
        path=f"/models/",
        json_data=model_create.model_dump()
    )

@router.get("/{model_id}", response_model=schemas.Model)
async def proxy_get_model_by_id(model_id: int):
    ''' [게이트웨이] 모델 ID로 저장된 모델 정보들 조회하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
        client=client,
        service="database",
        method="GET",
        path=f"/models/{model_id}"
    )

@router.get("/", response_model=List[schemas.Model])
async def proxy_get_models(skip: int = 0, limit: int = 100):
    ''' [게이트웨이] 모델 ID로 단일 모델 정보 조회하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
        client=client,
        service="database",
        method="GET",
        path=f"/models/",
        params={"skip": skip, "limit": limit}
    )
    
@router.put("/{model_id}", response_model=schemas.Model)
async def proxy_update_model(model_id: int, model_update: schemas.ModelUpdate):
    ''' [게이트웨이] 모델 ID로 단일 모델 정보 수정하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
        client=client,
        service="database",
        method="PUT",
        path=f"/models/{model_id}",
        json_data=model_update.model_dump()
    )

@router.delete("/{model_id}", response_model=schemas.Model)
async def proxy_delete_model(model_id: int):
    ''' [게이트웨이] 모델 ID로 단일 모델 정보 삭제하는 요청을 'db_service'로 전달(프록시) '''
    async with httpx.AsyncClient() as client:
        return await forward_request(
        client=client,
        service="database",
        method="DELETE",
        path=f"/models/{model_id}"
    )
# -------------------------------------------------