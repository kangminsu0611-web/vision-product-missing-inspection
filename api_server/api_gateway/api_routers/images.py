from fastapi import APIRouter, HTTPException, UploadFile, File, Query
from fastapi.responses import JSONResponse, FileResponse
from pydantic import BaseModel
from typing import Optional
import os
import base64
import uuid
from datetime import datetime

router = APIRouter()

# 이미지 저장 경로
IMAGES_DIR = "/app/images"
os.makedirs(IMAGES_DIR, exist_ok=True)


class ImageData(BaseModel):
    image: str
    filename: str
    file_path: str

class SaveImageRequest(BaseModel):
    """이미지 저장 요청"""
    image_data: str  # base64로 인코딩된 이미지 데이터
    filename: Optional[str] = None  # 파일명 (선택사항, 없으면 자동 생성)



@router.post("/upload-image")
async def upload_image(file: UploadFile = File(...)):
    """이미지 파일을 업로드하고 서버 경로를 반환"""
    try:
        allowed_extensions = {".jpg", ".jpeg", ".png", ".bmp", ".tiff"}
        file_ext = os.path.splitext(file.filename)[1].lower()

        if file_ext not in allowed_extensions:
            raise HTTPException(status_code=400, detail=f"지원하지 않는 이미지 형식입니다: {file_ext}")

        timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
        unique_id = str(uuid.uuid4())[:8]
        filename = f"{timestamp}_{unique_id}{file_ext}"
        file_path = os.path.join(IMAGES_DIR, filename)

        with open(file_path, "wb") as f:
            content = await file.read()
            f.write(content)

        server_path = f"/app/images/{filename}"

        return JSONResponse(content={
            "success": True,
            "file_path": server_path,
            "filename": filename
        })

    except Exception as e:
        raise HTTPException(status_code=500, detail=f"이미지 업로드 중 오류 발생: {str(e)}")


@router.post("/upload-image-base64")
async def upload_image_base64(image_data: ImageData):
    try:
        image_bytes = base64.b64decode(image_data.image)
        file_ext = ".jpg"
        filename = f"{datetime.now().strftime('%Y%m%d_%H%M%S')}_{str(uuid.uuid4())[:8]}{file_ext}"
        file_path = os.path.join(IMAGES_DIR, filename)

        with open(file_path, "wb") as f:
            f.write(image_bytes)

        server_path = f"/app/images/{filename}"

        return JSONResponse(content={
            "success": True,
            "file_path": server_path,
            "filename": filename
        })

    except Exception as e:
        raise HTTPException(status_code=500, detail=f"이미지 업로드 중 오류 발생: {str(e)}")


@router.get("/image")
async def get_reference_image(filename: str = Query(..., description="불러올 이미지 파일명")):
    file_path = os.path.join(IMAGES_DIR, filename)
    if not os.path.exists(file_path):
        raise HTTPException(status_code=404, detail="해당 이미지를 찾을 수 없습니다.")
    return FileResponse(file_path)


@router.post("/save-result-image")
async def save_result_image(request: SaveImageRequest):
    try:
        image_bytes = base64.b64decode(request.image_data)
        if request.filename:
            filename = request.filename
        else:
            timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
            unique_id = str(uuid.uuid4())[:8]
            filename = f"result_{timestamp}_{unique_id}.jpg"

        file_path = os.path.join(IMAGES_DIR, filename)
        with open(file_path, "wb") as f:
            f.write(image_bytes)

        server_path = f"/app/images/{filename}"
        return JSONResponse(content={"success": True, "file_path": server_path, "filename": filename})
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"결과 이미지 저장 중 오류 발생: {str(e)}")


@router.get("/images/{filename}")
async def get_image(filename: str):
    file_path = os.path.join(IMAGES_DIR, filename)
    if not os.path.exists(file_path):
        raise HTTPException(status_code=404, detail="이미지를 찾을 수 없습니다.")
    return FileResponse(file_path, media_type="image/jpeg")
