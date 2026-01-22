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


def generate_sliding_window_result_image(test_image_path: str, roi_results: List[Any], final_result: str) -> Optional[str]:
    """슬라이딩 윈도우 검사 결과 이미지 생성 (검색 영역과 찾은 위치 표시)"""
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
            # 검색 영역 표시 (주황색)
            search_area = roi_result.search_area
            search_x = int(search_area.get("x", 0))
            search_y = int(search_area.get("y", 0))
            search_w = int(search_area.get("width", 0))
            search_h = int(search_area.get("height", 0))
            cv2.rectangle(result_image, (search_x, search_y), (search_x + search_w, search_y + search_h), (0, 165, 255), 2)  # 주황색
            
            # 찾은 위치 표시 (OK: 녹색, NG: 빨간색)
            found_pos = roi_result.found_position
            found_x = int(found_pos.get("x", 0))
            found_y = int(found_pos.get("y", 0))
            found_w = int(found_pos.get("width", 0))
            found_h = int(found_pos.get("height", 0))
            
            color = (0, 255, 0) if roi_result.result == "OK" else (0, 0, 255)
            cv2.rectangle(result_image, (found_x, found_y), (found_x + found_w, found_y + found_h), color, 2)
            
            # 결과 텍스트 표시
            text = f"{roi_result.name}: {roi_result.result} ({roi_result.score:.2f})"
            text_y = found_y - 10 if found_y > 20 else found_y + 30
            cv2.putText(result_image, text, (found_x, text_y), cv2.FONT_HERSHEY_SIMPLEX, 0.6, color, 2)
        
        # 최종 결과 표시
        final_color = (0, 255, 0) if final_result == "OK" else (0, 0, 255)
        final_text = f"Final: {final_result}"
        cv2.putText(result_image, final_text, (img_width - 200, img_height - 20), 
                   cv2.FONT_HERSHEY_SIMPLEX, 1.0, final_color, 2)
        
        # 결과 이미지 저장
        result_dir = "/app/images"
        os.makedirs(result_dir, exist_ok=True)
        
        timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
        unique_id = str(uuid.uuid4())[:8]
        result_filename = f"result_sliding_{timestamp}_{unique_id}.jpg"
        result_path = os.path.join(result_dir, result_filename)
        
        cv2.imwrite(result_path, result_image)
        
        return result_path
    except Exception as e:
        print(f"슬라이딩 윈도우 결과 이미지 생성 오류: {e}")
        return None


def generate_feature_based_result_image(test_image_path: str, roi_results: List[Any], final_result: str) -> Optional[str]:
    """특징점 기반 검사 결과 이미지 생성 (검색 영역, 찾은 위치, 회전 정보 표시)"""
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
            # 검색 영역 표시 (주황색)
            search_area = roi_result.search_area
            search_x = int(search_area.get("x", 0))
            search_y = int(search_area.get("y", 0))
            search_w = int(search_area.get("width", 0))
            search_h = int(search_area.get("height", 0))
            cv2.rectangle(result_image, (search_x, search_y), (search_x + search_w, search_y + search_h), (0, 165, 255), 2)  # 주황색
            
            # 원래 패턴 ROI 위치 표시 (파란색 바운딩 박스)
            original_pattern = roi_result.original_pattern_roi if hasattr(roi_result, 'original_pattern_roi') and roi_result.original_pattern_roi else None
            if original_pattern:
                orig_x = int(original_pattern.get("x", 0))
                orig_y = int(original_pattern.get("y", 0))
                orig_w = int(original_pattern.get("width", 0))
                orig_h = int(original_pattern.get("height", 0))
                # 파란색 바운딩 박스 그리기
                cv2.rectangle(result_image, (orig_x, orig_y), (orig_x + orig_w, orig_y + orig_h), (255, 0, 0), 2)  # 파란색
            
            # 색상 결정 (OK: 녹색, NG: 빨간색)
            color = (0, 255, 0) if roi_result.result == "OK" else (0, 0, 255)
            
            # 찾은 위치 정보
            found_pos = roi_result.found_position
            polygon_points = None
            text_x = 0
            text_y = 0
            
            # OK일 때만 폴리곤 표시, NG일 때는 폴리곤 그리지 않음
            if roi_result.result == "OK":
                # 폴리곤 표시 (있는 경우) - 바운딩 박스 없이 폴리곤만 표시
                if found_pos.get("polygon"):
                    polygon_points = np.array(found_pos.get("polygon"), dtype=np.int32)
                    # 폴리곤 그리기
                    cv2.polylines(result_image, [polygon_points], isClosed=True, color=color, thickness=2)
                    # 폴리곤 중심점 계산 (텍스트 위치용)
                    polygon_center = np.mean(polygon_points, axis=0).astype(int)
                    text_x = int(polygon_center[0])
                    text_y = int(polygon_center[1])
                else:
                    # 폴리곤이 없으면 바운딩 박스 사용 (폴백)
                    found_x = int(found_pos.get("x", 0))
                    found_y = int(found_pos.get("y", 0))
                    found_w = int(found_pos.get("width", 0))
                    found_h = int(found_pos.get("height", 0))
                    cv2.rectangle(result_image, (found_x, found_y), (found_x + found_w, found_y + found_h), color, 2)
                    text_x = found_x
                    text_y = found_y - 10 if found_y > 20 else found_y + 30
            else:
                # NG일 때는 원래 패턴 ROI 위치에 X 표시
                original_pattern = roi_result.original_pattern_roi if hasattr(roi_result, 'original_pattern_roi') and roi_result.original_pattern_roi else None
                
                if original_pattern and original_pattern.get("polygon"):
                    # 원래 패턴 ROI 폴리곤 중심점 계산
                    original_polygon = np.array(original_pattern.get("polygon"), dtype=np.int32)
                    polygon_center = np.mean(original_polygon, axis=0).astype(int)
                    text_x = int(polygon_center[0])
                    text_y = int(polygon_center[1])
                elif original_pattern:
                    # 원래 패턴 ROI 바운딩 박스 중심
                    text_x = int(original_pattern.get("x", 0) + original_pattern.get("width", 0) // 2)
                    text_y = int(original_pattern.get("y", 0) + original_pattern.get("height", 0) // 2)
                else:
                    # 폴백: 검색 영역 중심
                    text_x = search_x + search_w // 2
                    text_y = search_y + search_h // 2
            
            # 회전 각도 정보
            angle_deg = found_pos.get("angle_deg", 0.0)
            scale = found_pos.get("scale", 1.0)
            
            # 결과 표시
            if roi_result.result == "OK":
                # OK일 때는 텍스트 표시 (폴리곤 위에 점수 표시)
                text = f"{roi_result.name}: {roi_result.result} ({roi_result.score:.2f})"
                # 텍스트 배경 (가독성 향상)
                (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, 0.6, 2)
                cv2.rectangle(result_image, 
                                 (text_x - 5, text_y - text_height - 5), 
                                 (text_x + text_width + 5, text_y + baseline + 5), 
                                 (0, 0, 0), -1)  # 검은색 배경
                cv2.putText(result_image, text, (text_x, text_y), cv2.FONT_HERSHEY_SIMPLEX, 0.6, color, 2)
            else:
                # NG일 때는 X 표시 위에 ROI 이름과 점수 표시
                text = f"{roi_result.name}: {roi_result.result} ({roi_result.score:.2f})"
                # 텍스트 배경 (가독성 향상)
                (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, 0.6, 2)
                cv2.rectangle(result_image, 
                             (text_x - 5, text_y - text_height - 5 - 40), 
                             (text_x + text_width + 5, text_y - text_height - 5), 
                             (0, 0, 0), -1)  # 검은색 배경
                cv2.putText(result_image, text, (text_x, text_y - 40), cv2.FONT_HERSHEY_SIMPLEX, 0.6, color, 2)
                
                # X 표시 (원래 패턴 ROI 위치에)
                x_size = 30  # X 크기
                thickness = 3
                # X 그리기
                cv2.line(result_image, 
                        (text_x - x_size, text_y - x_size), 
                        (text_x + x_size, text_y + x_size), 
                        color, thickness)
                cv2.line(result_image, 
                        (text_x - x_size, text_y + x_size), 
                        (text_x + x_size, text_y - x_size), 
                        color, thickness)
            
        # 최종 결과 표시
        final_color = (0, 255, 0) if final_result == "OK" else (0, 0, 255)
        final_text = f"Final: {final_result}"
        cv2.putText(result_image, final_text, (img_width - 200, img_height - 20), 
                   cv2.FONT_HERSHEY_SIMPLEX, 1.0, final_color, 2)
        
        # 결과 이미지 저장
        result_dir = "/app/images"
        os.makedirs(result_dir, exist_ok=True)
        
        timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
        unique_id = str(uuid.uuid4())[:8]
        result_filename = f"result_feature_{timestamp}_{unique_id}.jpg"
        result_path = os.path.join(result_dir, result_filename)
        
        cv2.imwrite(result_path, result_image)
        
        return result_path
    except Exception as e:
        print(f"특징점 기반 결과 이미지 생성 오류: {e}")
        return None
