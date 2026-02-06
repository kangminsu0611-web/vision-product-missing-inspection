import cv2
import numpy as np
from typing import Optional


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