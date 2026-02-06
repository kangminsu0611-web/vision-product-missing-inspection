from fastapi import FastAPI, HTTPException, UploadFile, File, Query
from fastapi.responses import JSONResponse, FileResponse
from pydantic import BaseModel, field_validator
from typing import List, Optional, Dict
import httpx
import os
import base64
import uuid
from datetime import datetime
from api_routers import models_proxy, recipes_proxy, parts_proxy, results_proxy, runs_proxy, summaries_proxy, infos_proxy, images as images_router, inspections as inspections_router

# /app 기준으로 경로 지정 -> 기본 root폴더는 api_gateway


app = FastAPI()

# 이미지 관련 엔드포인트는 분리된 라우터로 이동됨


# 도커 컨테이너 목록 (호출 경로)
SERVICE_REGISTRY = {
    "pattern" : "http://pattern_checker:8000",
    "brightness" : "http://brightness_checker:8000",
    "alignment" : "http://image_alignment:8000",
    "alignment2" : "http://image_alignment2:8000",
    "database": "http://db_service:8000"
}


# API 엔드포인트: 하이브리드 구조 (계층 + 직접 접근)
# ======================================================================
# 설계: 생성/목록은 계층 구조(관계 명확), 조회/수정/삭제는 직접 접근(간단)
# ======================================================================

# Models - 최상위 리소스 (계층 구조 없음, 독립적)
app.include_router(models_proxy.router, prefix="/models")

# Recipes - 계층(생성/목록) + 직접(조회/수정/삭제)
app.include_router(recipes_proxy.router, prefix="/models/{model_id}/recipes")
app.include_router(recipes_proxy.router, prefix="/recipes")

# Parts - 계층(생성/목록) + 직접(조회/수정/삭제)
app.include_router(parts_proxy.router, prefix="/models/{model_id}/parts")
app.include_router(parts_proxy.router, prefix="/parts")

# InspectionInfo - 계층(생성/목록) + 직접(조회/수정/삭제)
# recipe_id는 필수 쿼리 파라미터 (nested) 또는 direct로 생략 가능
app.include_router(infos_proxy.router, prefix="/recipes/{recipe_id}/infos")
app.include_router(infos_proxy.router, prefix="/infos")

# InspectionRuns - 계층(생성/목록) + 직접(조회)
# recipe_id는 필수 쿼리 파라미터 (nested) 또는 direct로 생략 가능
app.include_router(runs_proxy.router, prefix="/models/{model_id}/recipes/{recipe_id}/runs")
app.include_router(runs_proxy.router, prefix="/runs")

# InspectionResults - 계층(생성/목록) + 직접(조회)
# run_id는 필수 쿼리 파라미터 (nested) 또는 direct로 생략 가능
app.include_router(results_proxy.router, prefix="/models/{model_id}/recipes/{recipe_id}/runs/{run_id}/results")
app.include_router(results_proxy.router, prefix="/results")

# ResultSummaries - 계층 구조 (모델 > 요약) - 조회 전용
app.include_router(summaries_proxy.router, prefix="/models/{model_id}/summaries")
app.include_router(summaries_proxy.router, prefix="/summaries")

# 이미지 라우터 포함
app.include_router(images_router.router)
# 검사 프록시 라우터 포함
app.include_router(inspections_router.router)

# ------------------ TEST용 엔드포인트 --------------------
@app.get("/") # 게이트웨이 연결 테스트용 엔드포인트
async def read_root():
    return {"Hello": "gateway"}

@app.get("/inspections/{inspection_name}")
async def run_single_inspection(inspection_name: str):
    if inspection_name not in SERVICE_REGISTRY:
        raise HTTPException(status_code=404, detail=f"'{inspection_name}'검사를 찾을 수 없습니다.")
    
    service_url = SERVICE_REGISTRY[inspection_name]
    print(f"GATEWAY: 핑 테스트 요청 -> '{service_url}' 호출")

    try:
        async with httpx.AsyncClient() as client:
            response = await client.get(service_url)
            response.raise_for_status()
            return response.json()
    except httpx.RequestError:
        raise HTTPException(status_code=503, detail=f"'{inspection_name}' 서비스에 접속할 수 없습니다.")
    

@app.get("/configs")
async def access_database():

    service_statuses = {"api_gateway": "ok"}

    try:
        # 내부망으로 DB 서비스의 응답 테스트 엔드포인트를 호출
        async with httpx.AsyncClient(timeout=5.0) as client:
            print(f"GATEWAY: DB 서비스 헬스 체크 중...")
            response = await client.get(f"{SERVICE_REGISTRY['database']}")
            response.raise_for_status() # 200 OK가 아니면 에러 발생
            service_statuses["database"] = "ok"
            
    except httpx.RequestError:
        service_statuses["database"] = "Fail"
        raise HTTPException(status_code=503, detail=service_statuses)
    
    print("✅ GATEWAY: 모든 서비스 정상 확인!")
    return {"status": "success", "services": service_statuses}
# ------------------------------------------------------------
