"""
한국어 경로 처리를 위한 유틸리티 모듈
cv2.imread와 cv2.imwrite가 한국어 경로를 제대로 처리하지 못하는 문제를 해결합니다.
"""
import cv2
import numpy as np
import os
from PIL import Image, ImageOps


def cv2_imread_unicode(filepath, flags=cv2.IMREAD_COLOR):
    """
    한국어 경로가 포함된 이미지 파일을 읽는 함수
    
    Args:
        filepath: 이미지 파일 경로
        flags: cv2.imread의 플래그 (기본값: cv2.IMREAD_COLOR)
        
    Returns:
        numpy.ndarray: 이미지 데이터, 실패 시 None
    """
    try:
        # numpy를 사용하여 파일을 바이너리로 읽기
        with open(filepath, 'rb') as f:
            image_data = f.read()
        
        # numpy 배열로 변환
        nparr = np.array(bytearray(image_data), dtype=np.uint8)
        
        # OpenCV로 디코딩
        image = cv2.imdecode(nparr, flags)
        
        return image
    except Exception as e:
        print(f"이미지 읽기 오류: {filepath}, 오류: {e}")
        return None


def cv2_imwrite_unicode(filepath, image, params=None):
    """
    한국어 경로에 이미지 파일을 저장하는 함수
    
    Args:
        filepath: 저장할 이미지 파일 경로
        image: 저장할 이미지 데이터 (numpy.ndarray)
        params: cv2.imencode의 인코딩 파라미터
        
    Returns:
        bool: 성공 여부
    """
    try:
        # 파일 확장자 가져오기
        ext = os.path.splitext(filepath)[1]
        
        # 확장자가 없으면 기본값 사용
        if not ext:
            ext = '.png'
        
        # OpenCV로 인코딩
        success, encoded_image = cv2.imencode(ext, image, params)
        
        if not success:
            print(f"이미지 인코딩 실패: {filepath}")
            return False
        
        # 바이너리 파일로 저장
        with open(filepath, 'wb') as f:
            f.write(encoded_image.tobytes())
        
        return True
    except Exception as e:
        print(f"이미지 저장 오류: {filepath}, 오류: {e}")
        return False


def pil_load_with_exif(filepath):
    """
    PIL로 이미지를 로드하고 EXIF orientation을 처리하여 올바른 방향으로 회전시킵니다.
    고해상도 이미지(4000x3000 이상)에서 뒤집힘 현상을 방지합니다.
    
    Args:
        filepath: 이미지 파일 경로
        
    Returns:
        PIL.Image: 처리된 이미지, 실패 시 None
    """
    try:
        image = Image.open(filepath)
        # EXIF orientation 정보를 확인하고 자동으로 회전
        image = ImageOps.exif_transpose(image)
        return image
    except Exception as e:
        print(f"PIL 이미지 로드 오류: {filepath}, 오류: {e}")
        try:
            # EXIF 처리 실패 시 기본 로드
            return Image.open(filepath)
        except:
            return None


# 편의를 위한 별칭
imread = cv2_imread_unicode
imwrite = cv2_imwrite_unicode
