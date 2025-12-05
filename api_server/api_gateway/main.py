from fastapi import FastAPI, HTTPException, UploadFile, File
from fastapi.responses import JSONResponse
from pydantic import BaseModel
from typing import List, Optional, Dict
import httpx
import os
import base64
import uuid
import cv2
import numpy as np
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


# ------------------ 결과 이미지 생성 API --------------------
class ROIResultData(BaseModel):
    """ROI 검사 결과 데이터"""
    roi_id: Optional[int] = None
    name: str
    x: int
    y: int
    width: int
    height: int
    result: str  # "OK" or "NG"
    score: Optional[float] = None  # 패턴 검사 점수
    mean_rgb: Optional[float] = None  # 명암 검사 RGB 값


class ResultImageRequest(BaseModel):
    """결과 이미지 생성 요청"""
    test_image_path: str
    pattern_results: List[ROIResultData] = []
    brightness_results: List[ROIResultData] = []
    final_result: str  # "OK" or "NG"


def load_image_from_path(image_path: str, color: bool = True) -> Optional[np.ndarray]:
    """파일 경로에서 이미지 로드"""
    try:
        if color:
            img = cv2.imread(image_path, cv2.IMREAD_COLOR)
            if img is None:
                img_array = np.fromfile(image_path, np.uint8)
                img = cv2.imdecode(img_array, cv2.IMREAD_COLOR)
        else:
            img = cv2.imread(image_path, cv2.IMREAD_GRAYSCALE)
            if img is None:
                img_array = np.fromfile(image_path, np.uint8)
                img = cv2.imdecode(img_array, cv2.IMREAD_GRAYSCALE)
        return img
    except Exception as e:
        print(f"이미지 로드 오류: {image_path}, {e}")
        return None


@app.post("/generate-result-image")
async def generate_result_image(request: ResultImageRequest):
    """검사 결과를 시각화한 결과 이미지 생성 (EX 파일의 create_result_image 방식)"""
    try:
        # 테스트 이미지 로드 (그레이스케일로 먼저 로드)
        test_image_gray = load_image_from_path(request.test_image_path, color=False)
        if test_image_gray is None:
            # 그레이스케일 로드 실패 시 컬러로 시도
            test_image_bgr = load_image_from_path(request.test_image_path, color=True)
            if test_image_bgr is None:
                raise HTTPException(status_code=400, detail=f"테스트 이미지를 로드할 수 없습니다: {request.test_image_path}")
            # 컬러를 그레이스케일로 변환
            test_image_gray = cv2.cvtColor(test_image_bgr, cv2.COLOR_BGR2GRAY)
        
        # 컬러 이미지로 변환 (EX 파일 방식)
        result_image = cv2.cvtColor(test_image_gray, cv2.COLOR_GRAY2BGR)
        
        # 이미지 크기에 따른 동적 폰트 크기 및 박스 두께 계산 (EX 파일 방식)
        img_height, img_width = result_image.shape[:2]
        img_diagonal = np.sqrt(img_width**2 + img_height**2)
        
        # 해상도에 비례한 폰트 크기 계산 (기본 0.6, 최대 3.0)
        base_font_scale = 0.6
        font_scale = base_font_scale * (img_diagonal / 2000.0)  # 2000px 기준
        font_scale = max(0.8, min(3.0, font_scale))  # 최소 0.8, 최대 3.0
        
        # 박스 두께도 동적으로 조정
        box_thickness = max(2, int(3 * (img_diagonal / 2000.0)))
        box_thickness = min(10, box_thickness)  # 최대 10
        
        # 텍스트 두께도 조정
        text_thickness = max(1, int(2 * (img_diagonal / 2000.0)))
        text_thickness = min(5, text_thickness)  # 최대 5
        
        # 패턴 검사 결과 시각화
        for roi_result in request.pattern_results:
            x, y, w, h = roi_result.x, roi_result.y, roi_result.width, roi_result.height
            
            # ROI 영역 색상 결정 (OK: 초록색, NG: 빨간색)
            color = (0, 255, 0) if roi_result.result == "OK" else (0, 0, 255)
            
            # ROI 사각형 그리기 (EX 파일 방식: position 사용)
            cv2.rectangle(result_image, (x, y), (x + w, y + h), color, box_thickness)
            
            # 패턴 검사: 유사도 점수 표시 (EX 파일 방식)
            # ROI 이름에서 "Pattern " 접두사 제거
            roi_name = roi_result.name.replace("Pattern ", "").replace("pattern ", "")
            score = roi_result.score if roi_result.score is not None else 0.0
            text = f"{roi_name}: {roi_result.result} ({score:.2f})"
            
            # 텍스트 위치 (EX 파일 방식: roi['x'], roi['y'] 사용)
            text_x = x
            text_y = y - 10 if y > 20 else y + 30
            
            # 텍스트 배경 박스 추가 (가독성 향상)
            (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, text_thickness)
            cv2.rectangle(result_image, 
                         (text_x - 2, text_y - text_height - 2), 
                         (text_x + text_width + 2, text_y + baseline + 2), 
                         (0, 0, 0), -1)  # 검은색 배경
            
            cv2.putText(result_image, text, (text_x, text_y),
                       cv2.FONT_HERSHEY_SIMPLEX, font_scale, color, text_thickness)
        
        # 명암 검사 결과 시각화
        for roi_result in request.brightness_results:
            x, y, w, h = roi_result.x, roi_result.y, roi_result.width, roi_result.height
            
            # ROI 영역 색상 결정 (OK: 초록색, NG: 빨간색)
            color = (0, 255, 0) if roi_result.result == "OK" else (0, 0, 255)
            
            # ROI 사각형 그리기 (EX 파일 방식: position 사용)
            cv2.rectangle(result_image, (x, y), (x + w, y + h), color, box_thickness)
            
            # 명암 검사: RGB 평균값 표시 (EX 파일 방식)
            # ROI 이름에서 "Brightness " 접두사 제거
            roi_name = roi_result.name.replace("Brightness ", "").replace("brightness ", "")
            mean_rgb = roi_result.mean_rgb if roi_result.mean_rgb is not None else 0.0
            text = f"{roi_name}: {roi_result.result} (RGB={mean_rgb:.0f})"
            
            # 텍스트 위치 (EX 파일 방식: roi['x'], roi['y'] 사용)
            text_x = x
            text_y = y - 10 if y > 20 else y + 30
            
            # 텍스트 배경 박스 추가 (가독성 향상)
            (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, text_thickness)
            cv2.rectangle(result_image, 
                         (text_x - 2, text_y - text_height - 2), 
                         (text_x + text_width + 2, text_y + baseline + 2), 
                         (0, 0, 0), -1)  # 검은색 배경
            
            cv2.putText(result_image, text, (text_x, text_y),
                       cv2.FONT_HERSHEY_SIMPLEX, font_scale, color, text_thickness)
        
        # 최종 결과 표시 (더 크게) - 오른쪽 하단에 표시
        final_font_scale = font_scale * 2.0
        final_font_scale = min(5.0, final_font_scale)  # 최대 5.0
        final_thickness = max(2, int(text_thickness * 1.5))
        final_result = request.final_result
        final_color = (0, 255, 0) if final_result == "OK" else (0, 0, 255)
        final_text = f"Final Result: {final_result}"
        
        # 텍스트 크기 계산하여 오른쪽 하단 위치 계산
        (final_text_width, final_text_height), baseline = cv2.getTextSize(
            final_text, cv2.FONT_HERSHEY_SIMPLEX, final_font_scale, final_thickness)
        
        # 오른쪽 하단 위치 (여백 20px)
        final_text_x = img_width - final_text_width - 20
        final_text_y = img_height - 20
        
        cv2.putText(result_image, final_text, (final_text_x, final_text_y),
                   cv2.FONT_HERSHEY_SIMPLEX, final_font_scale, final_color, final_thickness)
        
        # 결과 이미지 저장
        timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
        unique_id = str(uuid.uuid4())[:8]
        filename = f"result_{timestamp}_{unique_id}.jpg"
        file_path = os.path.join(IMAGES_DIR, filename)
        
        # 이미지 저장
        cv2.imwrite(file_path, result_image)
        
        # 서버 내부 경로 반환
        server_path = f"/app/images/{filename}"
        
        return JSONResponse(content={
            "success": True,
            "file_path": server_path,
            "filename": filename
        })
        
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"결과 이미지 생성 중 오류 발생: {str(e)}")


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