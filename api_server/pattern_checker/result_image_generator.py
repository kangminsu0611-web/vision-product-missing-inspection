"""결과 이미지 생성 모듈"""
from typing import List, Optional, Any
import cv2
import numpy as np
import os
import uuid
from datetime import datetime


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
        
        # ROI 결과 시각화
        for roi_result in roi_results:
            pos = roi_result.position
            x = int(pos.get("x", 0))
            y = int(pos.get("y", 0))
            w = int(pos.get("width", 0))
            h = int(pos.get("height", 0))
            
            # 색상 결정
            color = (0, 255, 0) if roi_result.result == "OK" else (0, 0, 255)
            
            # 직사각형 박스 그리기
            cv2.rectangle(result_image, (x, y), (x + w, y + h), color, 2)
            
            # 결과 텍스트 표시
            text = f"{roi_result.name}: {roi_result.result} ({roi_result.score:.2f})"
            text_x = x
            text_y = y - 10 if y > 20 else y + h + 20
            if text_y < 20:
                text_y = 30
            cv2.putText(result_image, text, (text_x, text_y), cv2.FONT_HERSHEY_SIMPLEX, 0.6, color, 2)
        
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
