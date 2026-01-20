"""
위치보정 (Image Alignment) 서비스

기준점을 찾아 오프셋과 회전 각도를 계산하여 반환
"""

from fastapi import FastAPI, HTTPException, Request
from pydantic import BaseModel
from typing import List, Optional, Dict
import numpy as np

from alignment import (
    run_alignment,
    apply_offset_to_roi,
    AlignmentResult
)

app = FastAPI(title="Image Alignment Service")


# ==================== 요청/응답 모델 ====================

class FiducialMark(BaseModel):
    """기준점 설정"""
    name: Optional[str] = "기준점"
    # 템플릿 이미지에서 기준점 위치
    template_x: int
    template_y: int
    template_w: int
    template_h: int
    # 테스트 이미지에서 검색 영역
    search_x: int
    search_y: int
    search_w: int
    search_h: int


class AlignmentRequest(BaseModel):
    """위치보정 요청"""
    template_image_path: str
    test_image_path: str
    fiducial_marks: List[FiducialMark]


class FoundPoint(BaseModel):
    """찾은 기준점 위치"""
    x: int
    y: int


class AlignmentResponse(BaseModel):
    """위치보정 응답"""
    success: bool
    dx: float
    dy: float
    rotation_deg: float
    confidence: float
    found_points: List[FoundPoint]
    message: Optional[str] = None


class ROITransformRequest(BaseModel):
    """ROI 좌표 변환 요청"""
    roi_x: int
    roi_y: int
    roi_w: int
    roi_h: int
    dx: float
    dy: float
    rotation_deg: float = 0.0
    pivot_x: Optional[int] = None
    pivot_y: Optional[int] = None


class ROITransformResponse(BaseModel):
    """ROI 좌표 변환 응답"""
    new_x: int
    new_y: int
    new_w: int
    new_h: int


class BatchROITransformRequest(BaseModel):
    """다중 ROI 좌표 변환 요청"""
    rois: List[Dict]  # [{"x": int, "y": int, "w": int, "h": int}, ...]
    dx: float
    dy: float
    rotation_deg: float = 0.0
    pivot_x: Optional[int] = None
    pivot_y: Optional[int] = None


# ==================== API 엔드포인트 ====================

@app.get("/")
async def root():
    return {"service": "image_alignment", "status": "running"}


@app.post("/align", response_model=AlignmentResponse)
async def align_image(request: AlignmentRequest, http_request: Request = None):
    """
    위치보정 실행
    
    - 기준 이미지(template)와 테스트 이미지 비교
    - 기준점(fiducial marks)을 찾아 오프셋 계산
    - 1개 기준점: 이동만 계산 (dx, dy)
    - 2개 기준점: 이동 + 회전 계산 (dx, dy, rotation_deg)
    """
    try:
        correlation_id = http_request.headers.get("X-Correlation-ID", "unknown") if http_request else "unknown"
        print(f"[image_alignment] [cid={correlation_id}] 위치보정 요청: fiducial_count={len(request.fiducial_marks)}")
        
        # 기준점 설정을 dict 리스트로 변환
        fiducial_marks = [mark.model_dump() for mark in request.fiducial_marks]
        
        # 위치보정 실행
        result = run_alignment(
            test_image_path=request.test_image_path,
            template_image_path=request.template_image_path,
            fiducial_marks=fiducial_marks
        )
        
        if not result.success:
            print(f"[image_alignment] [cid={correlation_id}] 위치보정 실패: 기준점을 찾을 수 없음")
            return AlignmentResponse(
                success=False,
                dx=0, dy=0, rotation_deg=0, confidence=0,
                found_points=[],
                message="기준점을 찾을 수 없습니다."
            )
        
        print(f"[image_alignment] [cid={correlation_id}] 위치보정 성공: dx={result.dx:.1f}, dy={result.dy:.1f}, rotation={result.rotation_deg:.2f}°, confidence={result.confidence:.3f}")
        
        return AlignmentResponse(
            success=True,
            dx=result.dx,
            dy=result.dy,
            rotation_deg=result.rotation_deg,
            confidence=result.confidence,
            found_points=[FoundPoint(x=p["x"], y=p["y"]) for p in result.found_points],
            message="위치보정 성공"
        )
        
    except Exception as e:
        print(f"[image_alignment] 오류: {e}")
        raise HTTPException(status_code=500, detail=f"위치보정 실행 중 오류: {str(e)}")


@app.post("/transform-roi", response_model=ROITransformResponse)
async def transform_roi(request: ROITransformRequest):
    """
    단일 ROI 좌표에 오프셋 적용
    """
    pivot = None
    if request.pivot_x is not None and request.pivot_y is not None:
        pivot = (request.pivot_x, request.pivot_y)
    
    new_x, new_y, new_w, new_h = apply_offset_to_roi(
        roi_x=request.roi_x,
        roi_y=request.roi_y,
        roi_w=request.roi_w,
        roi_h=request.roi_h,
        dx=request.dx,
        dy=request.dy,
        rotation_deg=request.rotation_deg,
        pivot=pivot
    )
    
    return ROITransformResponse(
        new_x=new_x,
        new_y=new_y,
        new_w=new_w,
        new_h=new_h
    )


@app.post("/transform-rois-batch")
async def transform_rois_batch(request: BatchROITransformRequest):
    """
    다중 ROI 좌표에 오프셋 일괄 적용
    """
    pivot = None
    if request.pivot_x is not None and request.pivot_y is not None:
        pivot = (request.pivot_x, request.pivot_y)
    
    transformed = []
    for roi in request.rois:
        new_x, new_y, new_w, new_h = apply_offset_to_roi(
            roi_x=roi["x"],
            roi_y=roi["y"],
            roi_w=roi["w"],
            roi_h=roi["h"],
            dx=request.dx,
            dy=request.dy,
            rotation_deg=request.rotation_deg,
            pivot=pivot
        )
        transformed.append({
            "original": roi,
            "transformed": {"x": new_x, "y": new_y, "w": new_w, "h": new_h}
        })
    
    return {"rois": transformed}


@app.get("/health")
async def health_check():
    return {"status": "healthy"}
