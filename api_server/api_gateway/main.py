from fastapi import FastAPI, HTTPException, UploadFile, File, Query
from fastapi.responses import JSONResponse, FileResponse
from pydantic import BaseModel
from typing import List, Optional, Dict
import httpx
import os
import base64
import uuid
from datetime import datetime
from api_routers import models_proxy, recipes_proxy, parts_proxy, results_proxy, runs_proxy, summaries_proxy, infos_proxy

# /app 기준으로 경로 지정 -> 기본 root폴더는 api_gateway


app = FastAPI()

# 이미지 저장 경로
IMAGES_DIR = "/app/images"
os.makedirs(IMAGES_DIR, exist_ok=True)

# C# 클라이언트로부터 이미지 받아옴 (문자열 형태로 인코딩)
class ImageData(BaseModel):
    image: str
    filename: str
    file_path: str


# 도커 컨테이너 목록 (호출 경로)
SERVICE_REGISTRY = {
    "pattern" : "http://pattern_checker:8000",
    "brightness" : "http://brightness_checker:8000",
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

# ------------------ 이미지 업로드 엔드포인트 --------------------
@app.post("/upload-image")
async def upload_image(file: UploadFile = File(...)):
    """이미지 파일을 업로드하고 서버 경로를 반환"""
    try:
        # 파일 확장자 확인
        allowed_extensions = {".jpg", ".jpeg", ".png", ".bmp", ".tiff"}
        file_ext = os.path.splitext(file.filename)[1].lower()
        
        if file_ext not in allowed_extensions:
            raise HTTPException(status_code=400, detail=f"지원하지 않는 이미지 형식입니다: {file_ext}")
        
        # 고유한 파일명 생성
        timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
        unique_id = str(uuid.uuid4())[:8]
        filename = f"{timestamp}_{unique_id}{file_ext}"
        file_path = os.path.join(IMAGES_DIR, filename)
        
        # 파일 저장
        with open(file_path, "wb") as f:
            content = await file.read()
            f.write(content)
        
        # 서버 내부 경로 반환 (컨테이너 내부 경로)
        server_path = f"/app/images/{filename}"
        
        return JSONResponse(content={
            "success": True,
            "file_path": server_path,
            "filename": filename
        })
        
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"이미지 업로드 중 오류 발생: {str(e)}")


@app.post("/upload-image-base64")
async def upload_image_base64(image_data: ImageData):
    """Base64로 인코딩된 이미지를 업로드하고 서버 경로를 반환"""
    try:
        # Base64 디코딩
        image_bytes = base64.b64decode(image_data.image)
        
        # 파일 확장자 추정 (기본값: jpg)
        file_ext = ".jpg"
        filename = f"{datetime.now().strftime('%Y%m%d_%H%M%S')}_{str(uuid.uuid4())[:8]}{file_ext}"
        file_path = os.path.join(IMAGES_DIR, filename)
        
        # 파일 저장
        with open(file_path, "wb") as f:
            f.write(image_bytes)
        
        # 서버 내부 경로 반환
        server_path = f"/app/images/{filename}"
        
        return JSONResponse(content={
            "success": True,
            "file_path": server_path,
            "filename": filename
        })
        
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"이미지 업로드 중 오류 발생: {str(e)}")

@app.get("/image")
async def get_reference_image(filename: str = Query(..., description="불러올 이미지 파일명")):
    """
    특정 이미지 파일을 바이너리 스트림으로 반환합니다.
    UI의 <img src="..."> 태그에서 바로 호출 가능합니다.
    사용 예: GET /image?filename=20251217_abcd1234.jpg
    """
    file_path = os.path.join(IMAGES_DIR, filename)

    # 1. 파일 존재 여부 확인
    if not os.path.exists(file_path):
        raise HTTPException(status_code=404, detail="해당 이미지를 찾을 수 없습니다.")

    # 2. FileResponse로 반환 (브라우저가 이미지로 인식)
    return FileResponse(file_path)

# ------------------ 검사 실행 프록시 엔드포인트 --------------------
@app.post("/inspections/pattern/inspect")
async def run_pattern_inspection(request_data: dict):
    """패턴 검사 실행 (pattern_checker로 프록시)"""
    try:
        service_url = f"{SERVICE_REGISTRY['pattern']}/inspect"
        
        async with httpx.AsyncClient(timeout=60.0) as client:
            response = await client.post(service_url, json=request_data)
            response.raise_for_status()
            return response.json()
    except httpx.RequestError as e:
        raise HTTPException(status_code=503, detail=f"패턴 검사 서비스 호출 실패: {str(e)}")


@app.post("/inspections/brightness/inspect")
async def run_brightness_inspection(request_data: dict):
    """명암 검사 실행 (brightness_checker로 프록시)"""
    try:
        service_url = f"{SERVICE_REGISTRY['brightness']}/inspect"
        
        async with httpx.AsyncClient(timeout=60.0) as client:
            response = await client.post(service_url, json=request_data)
            response.raise_for_status()
            return response.json()
    except httpx.RequestError as e:
        raise HTTPException(status_code=503, detail=f"명암 검사 서비스 호출 실패: {str(e)}")


class SaveImageRequest(BaseModel):
    """이미지 저장 요청"""
    image_data: str  # base64로 인코딩된 이미지 데이터
    filename: Optional[str] = None  # 파일명 (선택사항, 없으면 자동 생성)


@app.post("/save-result-image")
async def save_result_image(request: SaveImageRequest):
    """결과 이미지를 서버에 저장"""
    try:
        # Base64 디코딩
        image_bytes = base64.b64decode(request.image_data)
        
        # 파일명 생성
        if request.filename:
            filename = request.filename
        else:
            timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
            unique_id = str(uuid.uuid4())[:8]
            filename = f"result_{timestamp}_{unique_id}.jpg"
        
        file_path = os.path.join(IMAGES_DIR, filename)
        
        # 이미지 저장
        with open(file_path, "wb") as f:
            f.write(image_bytes)
        
        # 서버 내부 경로 반환
        server_path = f"/app/images/{filename}"
        
        return JSONResponse(content={
            "success": True,
            "file_path": server_path,
            "filename": filename
        })
        
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"결과 이미지 저장 중 오류 발생: {str(e)}")


@app.get("/images/{filename}")
async def get_image(filename: str):
    """이미지 파일 다운로드"""
    try:
        file_path = os.path.join(IMAGES_DIR, filename)
        
        if not os.path.exists(file_path):
            raise HTTPException(status_code=404, detail="이미지를 찾을 수 없습니다.")
        
        from fastapi.responses import FileResponse
        return FileResponse(file_path, media_type="image/jpeg")
        
    except HTTPException:
        raise
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"이미지 다운로드 중 오류 발생: {str(e)}")


# ------------------------------------------------------------