import numpy as np
import cv2
from typing import Optional


def preprocess_for_matching(img: np.ndarray) -> np.ndarray:
    """매칭을 위한 이미지 전처리"""
    if img is None:
        return None
    
    # 그레이스케일 변환
    if len(img.shape) == 3:
        img = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY)
    
    # 노이즈 제거
    img = cv2.GaussianBlur(img, (3, 3), 0)
    
    # CLAHE 적용
    clahe = cv2.createCLAHE(clipLimit=3.0, tileGridSize=(8, 8))
    img = clahe.apply(img)
    
    return img

# /inspect에서 사용중
def load_image_from_path(image_path: str) -> Optional[np.ndarray]:
    """파일 경로에서 이미지 로드"""
    try:
        # 한국어 경로 지원을 위해 numpy로 직접 읽기
        img = cv2.imread(image_path, cv2.IMREAD_GRAYSCALE)
        if img is None:
            # 한글 경로 처리 시도
            img_array = np.fromfile(image_path, np.uint8)
            img = cv2.imdecode(img_array, cv2.IMREAD_GRAYSCALE)
        return img
    except Exception as e:
        print(f"이미지 로드 오류: {image_path}, {e}")
        return None