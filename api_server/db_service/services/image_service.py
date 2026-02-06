from typing import List, Dict, Optional
import os
import re
import base64
import traceback

import cv2
import numpy as np


def load_image_from_path(image_path: str, color: bool = True) -> Optional[np.ndarray]:
    """파일 경로에서 이미지 로드 (한글 경로 지원 포함)."""
    try:
        if not os.path.exists(image_path):
            print(f"이미지 파일이 존재하지 않습니다: {image_path}")
            return None

        if color:
            img = cv2.imread(image_path, cv2.IMREAD_COLOR)
            if img is None:
                try:
                    img_array = np.fromfile(image_path, np.uint8)
                    img = cv2.imdecode(img_array, cv2.IMREAD_COLOR)
                except Exception as e:
                    print(f"이미지 디코딩 오류: {image_path}, {e}")
                    return None
        else:
            img = cv2.imread(image_path, cv2.IMREAD_GRAYSCALE)
            if img is None:
                try:
                    img_array = np.fromfile(image_path, np.uint8)
                    img = cv2.imdecode(img_array, cv2.IMREAD_GRAYSCALE)
                except Exception as e:
                    print(f"이미지 디코딩 오류: {image_path}, {e}")
                    return None
        return img
    except Exception as e:
        print(f"이미지 로드 오류: {image_path}, {e}")
        traceback.print_exc()
        return None


def generate_result_image_base64(
    test_image_path: str,
    pattern_results: List[Dict],
    brightness_results: List[Dict],
    final_result: str,
    sliding_results: List[Dict] = None,
    saturation_results: List[Dict] = None
) -> Optional[str]:
    """결과 이미지 생성 및 base64 인코딩"""
    try:
        if not test_image_path or not os.path.exists(test_image_path):
            print(f"테스트 이미지 파일이 존재하지 않습니다: {test_image_path}")
            return None

        test_image_gray = load_image_from_path(test_image_path, color=False)
        if test_image_gray is None:
            test_image_bgr = load_image_from_path(test_image_path, color=True)
            if test_image_bgr is None:
                print(f"테스트 이미지를 로드할 수 없습니다: {test_image_path}")
                return None
            test_image_gray = cv2.cvtColor(test_image_bgr, cv2.COLOR_BGR2GRAY)

        result_image = cv2.cvtColor(test_image_gray, cv2.COLOR_GRAY2BGR)

        img_height, img_width = result_image.shape[:2]
        img_diagonal = np.sqrt(img_width**2 + img_height**2)

        base_font_scale = 0.8
        font_scale = base_font_scale * (img_diagonal / 2000.0)
        font_scale = max(0.8, min(3.0, font_scale))

        box_thickness = max(2, int(3 * (img_diagonal / 2000.0)))
        box_thickness = min(10, box_thickness)

        text_thickness = max(1, int(2 * (img_diagonal / 2000.0)))
        text_thickness = min(5, text_thickness)

        # 패턴 검사 결과 시각화
        for roi_result in pattern_results:
            x = int(roi_result.get("x", 0))
            y = int(roi_result.get("y", 0))
            w = int(roi_result.get("width", 0))
            h = int(roi_result.get("height", 0))
            result_str = roi_result.get("result", "NG")

            color = (0, 255, 0) if result_str == "OK" else (0, 0, 255)
            cv2.rectangle(result_image, (x, y), (x + w, y + h), color, box_thickness)

            roi_name = roi_result.get("name", "")
            roi_number_match = re.search(r'\d+', roi_name)
            roi_display = f"ROI {roi_number_match.group()}" if roi_number_match else "ROI"
            score = roi_result.get("score", 0.0) or 0.0
            text = f"{roi_display}: {result_str} ({score:.2f})"

            text_x = x
            text_y = y - 10 if y > 20 else y + 30

            (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, text_thickness)
            cv2.rectangle(result_image,
                         (text_x - 2, text_y - text_height - 2),
                         (text_x + text_width + 2, text_y + baseline + 2),
                         (0, 0, 0), -1)
            cv2.putText(result_image, text, (text_x, text_y), cv2.FONT_HERSHEY_SIMPLEX, font_scale, color, text_thickness)

        # 명암 검사 결과 시각화
        for roi_result in brightness_results:
            x = int(roi_result.get("x", 0))
            y = int(roi_result.get("y", 0))
            w = int(roi_result.get("width", 0))
            h = int(roi_result.get("height", 0))
            result_str = roi_result.get("result", "NG")

            color = (0, 255, 0) if result_str == "OK" else (0, 0, 255)
            cv2.rectangle(result_image, (x, y), (x + w, y + h), color, box_thickness)

            roi_name = roi_result.get("name", "")
            roi_number_match = re.search(r'\d+', roi_name)
            roi_display = f"ROI {roi_number_match.group()}" if roi_number_match else "ROI"
            mean_sat = roi_result.get("mean_sat", 0.0) or 0.0
            text = f"{roi_display}: {result_str} (Sat={mean_sat:.0f})"

            text_x = x
            text_y = y - 10 if y > 20 else y + 30

            (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, text_thickness)
            cv2.rectangle(result_image,
                         (text_x - 2, text_y - text_height - 2),
                         (text_x + text_width + 2, text_y + baseline + 2),
                         (0, 0, 0), -1)
            cv2.putText(result_image, text, (text_x, text_y), cv2.FONT_HERSHEY_SIMPLEX, font_scale, color, text_thickness)

        # 채도 검사 결과 시각화
        if saturation_results:
            for roi_result in saturation_results:
                x = int(roi_result.get("x", 0))
                y = int(roi_result.get("y", 0))
                w = int(roi_result.get("width", 0))
                h = int(roi_result.get("height", 0))
                result_str = roi_result.get("result", "NG")

                color = (0, 255, 0) if result_str == "OK" else (0, 0, 255)
                cv2.rectangle(result_image, (x, y), (x + w, y + h), color, box_thickness)

                roi_name = roi_result.get("name", "")
                roi_number_match = re.search(r'\d+', roi_name)
                roi_display = f"ROI {roi_number_match.group()}" if roi_number_match else "ROI"
                mean_sat = roi_result.get("mean_sat", 0.0) or 0.0
                text = f"{roi_display}: {result_str} (Sat={mean_sat:.0f})"

                text_x = x
                text_y = y - 10 if y > 20 else y + 30

                (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, text_thickness)
                cv2.rectangle(result_image,
                             (text_x - 2, text_y - text_height - 2),
                             (text_x + text_width + 2, text_y + baseline + 2),
                             (0, 0, 0), -1)
                cv2.putText(result_image, text, (text_x, text_y), cv2.FONT_HERSHEY_SIMPLEX, font_scale, color, text_thickness)

        # 슬라이딩 검사 결과 시각화 (검색 영역: 주황색, 원래 패턴 ROI: 파란색, 찾은 위치: 폴리곤 또는 X)
        if sliding_results:
            for roi_result in sliding_results:
                result_str = roi_result.get("result", "NG")
                
                # 검색 영역 (주황색 박스)
                search_x = int(roi_result.get("search_x", 0))
                search_y = int(roi_result.get("search_y", 0))
                search_w = int(roi_result.get("search_width", 0))
                search_h = int(roi_result.get("search_height", 0))
                search_color = (0, 165, 255)  # 주황색 (BGR)
                if search_w > 0 and search_h > 0:
                    cv2.rectangle(result_image, (search_x, search_y), (search_x + search_w, search_y + search_h), search_color, box_thickness)

                # 원래 패턴 ROI 폴리곤 (파란색) - 바운딩 박스 대신 폴리곤 사용
                original_pattern_polygon = roi_result.get("original_pattern_polygon")
                pattern_color = (255, 0, 0)  # 파란색 (BGR)
                if original_pattern_polygon and len(original_pattern_polygon) >= 3:
                    polygon_points = np.array(original_pattern_polygon, dtype=np.int32)
                    cv2.polylines(result_image, [polygon_points], isClosed=True, color=pattern_color, thickness=box_thickness)
                else:
                    # 폴리곤이 없으면 바운딩 박스 사용 (폴백)
                    pattern_x = int(roi_result.get("pattern_x", 0))
                    pattern_y = int(roi_result.get("pattern_y", 0))
                    pattern_w = int(roi_result.get("pattern_width", 0))
                    pattern_h = int(roi_result.get("pattern_height", 0))
                    if pattern_w > 0 and pattern_h > 0:
                        cv2.rectangle(result_image, (pattern_x, pattern_y), (pattern_x + pattern_w, pattern_y + pattern_h), pattern_color, box_thickness)

                # 찾은 위치 표시 (OK: 폴리곤, NG: X만)
                match_color = (0, 255, 0) if result_str == "OK" else (0, 0, 255)
                found_polygon = roi_result.get("found_polygon")
                text_x = 0
                text_y = 0
                
                if result_str == "OK":
                    # OK일 때는 폴리곤 표시
                    if found_polygon and len(found_polygon) >= 3:
                        polygon_points = np.array(found_polygon, dtype=np.int32)
                        cv2.polylines(result_image, [polygon_points], isClosed=True, color=match_color, thickness=box_thickness)
                        # 폴리곤 중심점 계산 (텍스트 위치용)
                        polygon_center = np.mean(polygon_points, axis=0).astype(int)
                        text_x = int(polygon_center[0])
                        text_y = int(polygon_center[1])
                    else:
                        # 폴리곤이 없으면 바운딩 박스 사용 (폴백)
                        match_x = int(roi_result.get("match_x", 0))
                        match_y = int(roi_result.get("match_y", 0))
                        pattern_w = int(roi_result.get("pattern_width", 0))
                        pattern_h = int(roi_result.get("pattern_height", 0))
                        if match_x > 0 and match_y > 0 and pattern_w > 0 and pattern_h > 0:
                            cv2.rectangle(result_image, (match_x, match_y), (match_x + pattern_w, match_y + pattern_h), match_color, box_thickness)
                            text_x = match_x
                            text_y = match_y - 10 if match_y > 20 else match_y + 30
                else:
                    # NG일 때는 원래 패턴 ROI 위치에 X 표시
                    if original_pattern_polygon and len(original_pattern_polygon) >= 3:
                        polygon_points = np.array(original_pattern_polygon, dtype=np.int32)
                        polygon_center = np.mean(polygon_points, axis=0).astype(int)
                        text_x = int(polygon_center[0])
                        text_y = int(polygon_center[1])
                    else:
                        pattern_x = int(roi_result.get("pattern_x", 0))
                        pattern_y = int(roi_result.get("pattern_y", 0))
                        pattern_w = int(roi_result.get("pattern_width", 0))
                        pattern_h = int(roi_result.get("pattern_height", 0))
                        text_x = pattern_x + pattern_w // 2 if pattern_w > 0 else search_x + search_w // 2
                        text_y = pattern_y + pattern_h // 2 if pattern_h > 0 else search_y + search_h // 2
                    
                    # X 표시
                    cross_size = max(20, int(min(search_w, search_h) * 0.1))
                    cv2.line(result_image, 
                            (text_x - cross_size, text_y - cross_size), 
                            (text_x + cross_size, text_y + cross_size), 
                            match_color, box_thickness)
                    cv2.line(result_image, 
                            (text_x - cross_size, text_y + cross_size), 
                            (text_x + cross_size, text_y - cross_size), 
                            match_color, box_thickness)

                roi_name = roi_result.get("name", "")
                roi_number_match = re.search(r'\d+', roi_name)
                roi_display = f"Slide {roi_number_match.group()}" if roi_number_match else "Slide"
                score = roi_result.get("score", 0.0) or 0.0
                text = f"{roi_display}: {result_str} ({score:.2f})"

                # 텍스트 위치 조정 (NG일 때는 X 위에 표시)
                if result_str == "NG":
                    text_y = text_y - 40  # X 위에 표시
                elif text_y == 0:
                    # 폴백: 검색 영역 위에 표시
                    text_x = search_x
                    text_y = search_y - 10 if search_y > 20 else search_y + 30

                (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, text_thickness)
                cv2.rectangle(result_image,
                             (text_x - 2, text_y - text_height - 2),
                             (text_x + text_width + 2, text_y + baseline + 2),
                             (0, 0, 0), -1)
                cv2.putText(result_image, text, (text_x, text_y), cv2.FONT_HERSHEY_SIMPLEX, font_scale, match_color, text_thickness)

        final_font_scale = font_scale * 2.0
        final_font_scale = min(5.0, final_font_scale)
        final_thickness = max(2, int(text_thickness * 1.5))
        final_color = (0, 255, 0) if final_result == "OK" else (0, 0, 255)
        final_text = f"Final Result: {final_result}"

        (final_text_width, final_text_height), baseline = cv2.getTextSize(final_text, cv2.FONT_HERSHEY_SIMPLEX, final_font_scale, final_thickness)
        final_text_x = img_width - final_text_width - 20
        final_text_y = img_height - 20

        cv2.putText(result_image, final_text, (final_text_x, final_text_y), cv2.FONT_HERSHEY_SIMPLEX, final_font_scale, final_color, final_thickness)

        _, buffer = cv2.imencode('.jpg', result_image)
        image_base64 = base64.b64encode(buffer).decode('utf-8')
        return image_base64
    except Exception as e:
        print(f"결과 이미지 생성 오류: {e}")
        traceback.print_exc()
        return None


def build_roi_lists(inspection_infos, results_from_checkers):
    """Checker 응답을 inspection_infos 기준으로 패턴/명암/슬라이딩/채도 ROI 리스트로 변환하여 반환합니다.

    Returns: (pattern_results, brightness_results, sliding_results, saturation_results)
    각 항목은 runs_api가 기대하던 dict 리스트 형태입니다.
    """
    pattern_results = []
    brightness_results = []
    sliding_results = []
    saturation_results = []

    try:
        for result_list in results_from_checkers:
            for result_data_dict in result_list:
                roi_results = result_data_dict.get("roi_results", [])
                inspection_id = result_data_dict.get("inspection_id")
                inspection_type = None
                inspection_info = None

                # inspection_info 찾기
                for info in inspection_infos:
                    if getattr(info, "inspection_id", None) == inspection_id:
                        inspection_type = info.inspection_type
                        inspection_info = info
                        break

                if not inspection_info:
                    continue

                # 원본 ROI 리스트 파싱
                try:
                    import json
                    params = inspection_info.parameters if isinstance(inspection_info.parameters, dict) else json.loads(inspection_info.parameters) if isinstance(inspection_info.parameters, str) else {}
                    roi_list = params.get("RoiList", [])
                except Exception:
                    roi_list = []

                for roi_result in roi_results:
                    roi_name = roi_result.get("name", "")
                    original_roi = None

                    for roi_item in roi_list:
                        roi_data = roi_item.get("Roi", {})
                        if roi_data.get("Name") == roi_name:
                            original_roi = roi_data
                            break

                    # 슬라이딩 검사인 경우
                    if inspection_type and ("sliding" in str(inspection_type).lower()):
                        # pattern_checker 응답에서 search_area와 found_position 가져오기
                        search_area = roi_result.get("search_area", {})
                        found_position = roi_result.get("found_position", {})
                        original_pattern_roi = roi_result.get("original_pattern_roi", {})
                        
                        # 검색 영역: checker 응답 우선, 없으면 원본 ROI에서
                        if search_area:
                            search_x = search_area.get("x", 0)
                            search_y = search_area.get("y", 0)
                            search_w = search_area.get("width", 0)
                            search_h = search_area.get("height", 0)
                        elif original_roi:
                            search_x = original_roi.get("SearchX", 0)
                            search_y = original_roi.get("SearchY", 0)
                            search_w = original_roi.get("SearchW", 0)
                            search_h = original_roi.get("SearchH", 0)
                        else:
                            search_x = search_y = search_w = search_h = 0
                        
                        # 패턴 영역: 원본 ROI에서 (검색 ROI 내부 상대 좌표)
                        # 검색 ROI 절대 좌표를 더해서 이미지 절대 좌표로 변환
                        if original_roi:
                            pattern_rel_x = original_roi.get("PatternX", 0)  # 검색 ROI 내부 상대 좌표
                            pattern_rel_y = original_roi.get("PatternY", 0)  # 검색 ROI 내부 상대 좌표
                            pattern_w = original_roi.get("PatternW", 0)
                            pattern_h = original_roi.get("PatternH", 0)
                            # 검색 ROI 절대 좌표를 더해서 이미지 절대 좌표로 변환
                            pattern_x = search_x + pattern_rel_x
                            pattern_y = search_y + pattern_rel_y
                        else:
                            pattern_w = found_position.get("width", 0)
                            pattern_h = found_position.get("height", 0)
                            pattern_x = pattern_y = 0

                        # 찾은 위치: checker 응답에서
                        match_x = found_position.get("x", 0) if found_position else 0
                        match_y = found_position.get("y", 0) if found_position else 0
                        
                        # 폴리곤 정보 추출
                        # 찾은 위치의 폴리곤 (변환된 폴리곤)
                        found_polygon = found_position.get("polygon") if found_position else None
                        
                        # 원래 패턴 ROI 폴리곤 (원본 폴리곤)
                        original_pattern_polygon = None
                        if original_pattern_roi:
                            original_pattern_polygon = original_pattern_roi.get("polygon")
                        elif original_roi:
                            # 원본 ROI에서 PatternPolygonPoints 추출
                            pattern_polygon_points = original_roi.get("PatternPolygonPoints", [])
                            if pattern_polygon_points and len(pattern_polygon_points) >= 3:
                                # 상대 좌표를 절대 좌표로 변환
                                original_pattern_polygon = []
                                for point in pattern_polygon_points:
                                    px = point.get("X", point.get("x", 0))
                                    py = point.get("Y", point.get("y", 0))
                                    # 검색 ROI 절대 좌표를 더함
                                    original_pattern_polygon.append([search_x + px, search_y + py])

                        sliding_data = {
                            "roi_id": roi_result.get("roi_id"),
                            "name": roi_name,
                            "search_x": search_x,
                            "search_y": search_y,
                            "search_width": search_w,
                            "search_height": search_h,
                            "pattern_x": pattern_x,
                            "pattern_y": pattern_y,
                            "pattern_width": pattern_w,
                            "pattern_height": pattern_h,
                            "match_x": match_x,
                            "match_y": match_y,
                            "found_polygon": found_polygon,  # 찾은 위치의 폴리곤
                            "original_pattern_polygon": original_pattern_polygon,  # 원래 패턴 ROI 폴리곤
                            "result": roi_result.get("result", "NG"),
                            "score": roi_result.get("score")
                        }
                        sliding_results.append(sliding_data)
                        continue

                    # 패턴/명암 검사인 경우
                    if not original_roi:
                        position = roi_result.get("position", {})
                        x = position.get("x", 0)
                        y = position.get("y", 0)
                        w = position.get("width", 0)
                        h = position.get("height", 0)
                    else:
                        # 위치 보정이 적용된 좌표 사용 (position에 보정된 좌표가 있음)
                        position = roi_result.get("position", {})
                        x = position.get("x", original_roi.get("X", 0))
                        y = position.get("y", original_roi.get("Y", 0))
                        w = position.get("width", original_roi.get("W", 0))
                        h = position.get("height", original_roi.get("H", 0))

                    roi_data_out = {
                        "roi_id": roi_result.get("roi_id"),
                        "name": roi_name,
                        "x": x,
                        "y": y,
                        "width": w,
                        "height": h,
                        "result": roi_result.get("result", "NG"),
                        "score": roi_result.get("score"),
                        "mean_sat": roi_result.get("mean_sat")
                    }

                    if inspection_type and ("pattern" in str(inspection_type).lower()):
                        pattern_results.append(roi_data_out)
                    elif inspection_type and ("bright" in str(inspection_type).lower()):
                        brightness_results.append(roi_data_out)
                    elif inspection_type and ("saturation" in str(inspection_type).lower()):
                        saturation_results.append(roi_data_out)
    except Exception:
        traceback.print_exc()

    return pattern_results, brightness_results, sliding_results, saturation_results
