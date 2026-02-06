"""결과 이미지 생성 모듈"""
from typing import List, Optional, Any
import cv2
import numpy as np
import os
import uuid
from datetime import datetime
from common.result_visualizer import draw_roi_box, draw_final_text, save_result_image
from utils.image_io import load_image_from_path

def generate_result_image(test_image_path: str, roi_results: List[Any], final_result: str) -> Optional[str]:
    """테스트 실행을 위한 결과 이미지 생성 (ROI 영역과 결과 표시)"""
    try:
        # 테스트 이미지 로드
        test_image = load_image_from_path(test_image_path)
        if test_image is None:
            return None
        
        # 컬러 이미지로 변환
        if len(test_image.shape) == 2:
            result_image = cv2.cvtColor(test_image, cv2.COLOR_GRAY2BGR)
        else:
            result_image = test_image.copy()
        
        img_height, img_width = result_image.shape[:2]
        
        # ROI 결과 시각화 (폴리곤 우선)
        for roi_result in roi_results:
            pos = roi_result.position
            # pos가 polygon을 포함하면 폴리라인을 그리고, 아니면 사각형을 그림
            draw_roi_box(
                result_image,
                pos,
                name=getattr(roi_result, 'name', None),
                result=getattr(roi_result, 'result', None),
                score=getattr(roi_result, 'score', None)
            )
        
        # 최종 결과 표시
        final_color = (0, 255, 0) if final_result == "OK" else (0, 0, 255)
        final_text = f"Final Result: {final_result}"
        cv2.putText(result_image, final_text, (img_width - 300, img_height - 30), 
                   cv2.FONT_HERSHEY_SIMPLEX, 1.0, final_color, 2)
        
        # 결과 이미지 저장
        result_dir = "/app/images"
        os.makedirs(result_dir, exist_ok=True)
        
        timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
        unique_id = str(uuid.uuid4())[:8]
        result_filename = f"result_{timestamp}_{unique_id}.jpg"
        result_path = os.path.join(result_dir, result_filename)
        
        cv2.imwrite(result_path, result_image)
        
        return result_path
    except Exception as e:
        print(f"결과 이미지 생성 오류: {e}")
        return None
