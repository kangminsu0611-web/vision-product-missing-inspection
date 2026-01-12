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
async def upload_image(
    file: UploadFile = File(...),
    is_reference: bool = Query(False, description="기준 이미지 여부"),
    model_name: Optional[str] = Query(None, description="모델명 (기준 이미지인 경우 필수)"),
    recipe_name: Optional[str] = Query(None, description="레시피명 (기준 이미지인 경우 필수)")
):
    """이미지 파일을 업로드하고 서버 경로를 반환
    
    - 테스트 이미지: /app/images/{filename}
    - 기준 이미지: /app/images/{모델명}_{레시피명}/{filename}
    """
    try:
        allowed_extensions = {".jpg", ".jpeg", ".png", ".bmp", ".tiff"}
        file_ext = os.path.splitext(file.filename)[1].lower()

        if file_ext not in allowed_extensions:
            raise HTTPException(status_code=400, detail=f"지원하지 않는 이미지 형식입니다: {file_ext}")

        timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
        unique_id = str(uuid.uuid4())[:8]
        filename = f"{timestamp}_{unique_id}{file_ext}"
        
        # 기준 이미지인 경우 레시피별 폴더에 저장
        if is_reference:
            if not model_name or not recipe_name:
                raise HTTPException(status_code=400, detail="기준 이미지 업로드 시 모델명과 레시피명이 필요합니다.")
            
            # 폴더명 생성: {모델명}_{레시피명} (특수문자 제거)
            folder_name = f"{model_name}_{recipe_name}"
            # 파일명에 사용할 수 없는 문자 제거
            import re
            folder_name = re.sub(r'[<>:"/\\|?*]', '_', folder_name)
            
            reference_dir = os.path.join(IMAGES_DIR, folder_name)
            os.makedirs(reference_dir, exist_ok=True)
            
            file_path = os.path.join(reference_dir, filename)
            server_path = f"/app/images/{folder_name}/{filename}"
        else:
            # 테스트 이미지는 기존처럼 /app/images/에 저장
            file_path = os.path.join(IMAGES_DIR, filename)
            server_path = f"/app/images/{filename}"

        with open(file_path, "wb") as f:
            content = await file.read()
            f.write(content)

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
async def get_reference_image(
    filename: str = Query(..., description="불러올 이미지 파일명"),
    model_name: Optional[str] = Query(None, description="모델명 (기준 이미지인 경우)"),
    recipe_name: Optional[str] = Query(None, description="레시피명 (기준 이미지인 경우)")
):
    """이미지 파일 조회
    
    - 기준 이미지: /app/images/{모델명}_{레시피명}/{filename} 우선 검색
    - 없으면: /app/images/{filename} 검색
    """
    file_path = None
    
    # 기준 이미지인 경우 레시피별 폴더에서 먼저 검색
    if model_name and recipe_name:
        import re
        folder_name = re.sub(r'[<>:"/\\|?*]', '_', f"{model_name}_{recipe_name}")
        reference_path = os.path.join(IMAGES_DIR, folder_name, filename)
        if os.path.exists(reference_path):
            file_path = reference_path
    
    # 기준 이미지 폴더에서 찾지 못했거나 파라미터가 없는 경우 기본 경로에서 검색
    if not file_path:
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


@router.get("/images/{filename:path}")
async def get_image(filename: str):
    """이미지 파일 조회 (경로 포함 가능)
    
    - /images/{filename} - 기본 이미지
    - /images/{모델명}_{레시피명}/{filename} - 기준 이미지
    """
    # 경로 구분자 정규화
    filename = filename.replace('\\', '/')
    
    # 상위 디렉토리 접근 방지
    if '..' in filename:
        raise HTTPException(status_code=400, detail="잘못된 경로입니다.")
    
    file_path = os.path.join(IMAGES_DIR, filename)
    
    # 경로가 IMAGES_DIR 밖으로 나가는지 확인
    file_path = os.path.normpath(file_path)
    images_dir = os.path.normpath(IMAGES_DIR)
    if not file_path.startswith(images_dir):
        raise HTTPException(status_code=400, detail="잘못된 경로입니다.")
    
    if not os.path.exists(file_path):
        raise HTTPException(status_code=404, detail="이미지를 찾을 수 없습니다.")
    return FileResponse(file_path, media_type="image/jpeg")
