"""테스트 실행을 위한 결과 이미지 생성 모듈"""
from typing import List, Optional, Dict, Any
import cv2
import numpy as np
import os
import uuid
from datetime import datetime
from common.result_visualizer import draw_roi_box, draw_final_text, save_result_image


def load_image_from_path(image_path: str, color: bool = True) -> Optional[np.ndarray]:
    """파일 경로에서 이미지 로드 (한글 경로 지원)"""
    try:
        flags = cv2.IMREAD_COLOR if color else cv2.IMREAD_GRAYSCALE
        img = cv2.imread(image_path, flags)
        
        if img is None:
            # 한글 경로 처리
            img_array = np.fromfile(image_path, np.uint8)
            img = cv2.imdecode(img_array, flags)
        
        return img
    except Exception as e:
        print(f"이미지 로드 오류: {image_path}, {e}")
        return None


def generate_result_image(test_image_path: str, roi_results: List[Any], final_result: str) -> Optional[str]:
    """테스트 실행을 위한 결과 이미지 생성 (ROI 영역과 결과 표시)"""
    try:
        # 테스트 이미지 로드
        test_image = load_image_from_path(test_image_path, color=True)
        if test_image is None:
            return None
        
        result_image = test_image.copy()
        img_height, img_width = result_image.shape[:2]
        
        # ROI 결과 시각화 (폴리곤 우선)
        for roi_result in roi_results:
            pos = roi_result.position
            print("[디버그] 결과 이미지 생성 중 pos 좌표 값 : ", pos)
            # draw_roi_box이 폴리곤/사각형, 텍스트 배경을 알아서 처리
            draw_roi_box(
                result_image,
                pos,
                name=getattr(roi_result, 'name', None),
                result=getattr(roi_result, 'result', None),
                mean_sat=getattr(roi_result, 'mean_sat', None)
            )
        
        # 최종 결과 표시
        # 최종 결과 표시 + 저장
        draw_final_text(result_image, final_result)
        result_path = save_result_image(result_image, prefix="result")
        return result_path
    except Exception as e:
        print(f"결과 이미지 생성 오류: {e}")
        return None
