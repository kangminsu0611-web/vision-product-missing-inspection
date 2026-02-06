from fastapi import APIRouter, HTTPException
import httpx

router = APIRouter()

# 내부 서비스 매핑 (게이트웨이와 동일한 호스트명 사용)
SERVICE_REGISTRY = {
    "pattern": "http://pattern_checker:8000",
    "brightness": "http://brightness_checker:8000",
    "saturation": "http://brightness_checker:8000",  # 채도 검사도 brightness_checker 사용
    "alignment": "http://image_alignment:8000",
    "sliding": "http://sliding_checker:8000"
}


@router.post("/inspections/pattern/inspect")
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


@router.post("/inspections/brightness/inspect")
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


@router.post("/inspections/saturation/inspect")
async def run_saturation_inspection(request_data: dict):
    """채도 검사 실행 (brightness_checker로 프록시)"""
    try:
        service_url = f"{SERVICE_REGISTRY['saturation']}/inspect"

        async with httpx.AsyncClient(timeout=60.0) as client:
            response = await client.post(service_url, json=request_data)
            response.raise_for_status()
            return response.json()
    except httpx.RequestError as e:
        raise HTTPException(status_code=503, detail=f"채도 검사 서비스 호출 실패: {str(e)}")


@router.post("/inspections/alignment/align")
async def run_alignment(request_data: dict):
    """위치 보정 실행 (image_alignment로 프록시)"""
    try:
        service_url = f"{SERVICE_REGISTRY['alignment']}/align"

        async with httpx.AsyncClient(timeout=60.0) as client:
            response = await client.post(service_url, json=request_data)
            response.raise_for_status()
            return response.json()
    except httpx.RequestError as e:
        raise HTTPException(status_code=503, detail=f"위치 보정 서비스 호출 실패: {str(e)}")


@router.post("/inspections/alignment/transform-rois-batch")
async def transform_rois_batch(request_data: dict):
    """ROI 좌표 변환 (image_alignment로 프록시)"""
    try:
        service_url = f"{SERVICE_REGISTRY['alignment']}/transform-rois-batch"

        async with httpx.AsyncClient(timeout=30.0) as client:
            response = await client.post(service_url, json=request_data)
            response.raise_for_status()
            return response.json()
    except httpx.RequestError as e:
        raise HTTPException(status_code=503, detail=f"ROI 변환 서비스 호출 실패: {str(e)}")


@router.post("/inspections/sliding-window/inspect")
async def run_sliding_window_inspection(request_data: dict):
    """슬라이딩 윈도우 검사 실행 (sliding_checker로 프록시)"""
    try:
        service_url = f"{SERVICE_REGISTRY['sliding']}/inspect/sliding-window"

        async with httpx.AsyncClient(timeout=60.0) as client:
            response = await client.post(service_url, json=request_data)
            response.raise_for_status()
            return response.json()
    except httpx.RequestError as e:
        raise HTTPException(status_code=503, detail=f"슬라이딩 윈도우 검사 서비스 호출 실패: {str(e)}")


@router.post("/inspections/feature-based/inspect")
async def run_feature_based_inspection(request_data: dict):
    """특징점 기반 검사 실행 (회전 대응, sliding_checker로 프록시)"""
    try:
        service_url = f"{SERVICE_REGISTRY['sliding']}/inspect/feature-based"

        async with httpx.AsyncClient(timeout=60.0) as client:
            response = await client.post(service_url, json=request_data)
            response.raise_for_status()
            return response.json()
    except httpx.RequestError as e:
        raise HTTPException(status_code=503, detail=f"특징점 기반 검사 서비스 호출 실패: {str(e)}")
