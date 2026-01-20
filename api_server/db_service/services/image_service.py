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
    final_result: str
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

        base_font_scale = 0.6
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
            mean_rgb = roi_result.get("mean_rgb", 0.0) or 0.0
            text = f"{roi_display}: {result_str} (RGB={mean_rgb:.0f})"

            text_x = x
            text_y = y - 10 if y > 20 else y + 30

            (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, text_thickness)
            cv2.rectangle(result_image,
                         (text_x - 2, text_y - text_height - 2),
                         (text_x + text_width + 2, text_y + baseline + 2),
                         (0, 0, 0), -1)
            cv2.putText(result_image, text, (text_x, text_y), cv2.FONT_HERSHEY_SIMPLEX, font_scale, color, text_thickness)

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
    """Checker 응답을 inspection_infos 기준으로 패턴/명암 ROI 리스트로 변환하여 반환합니다.

    Returns: (pattern_results, brightness_results)
    각 항목은 runs_api가 기대하던 dict 리스트 형태입니다.
    """
    pattern_results = []
    brightness_results = []

    try:
        print(f"[image_service] 진입: build_roi_lists inspection_infos={len(inspection_infos)} results_groups={len(results_from_checkers)}")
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
                        "mean_rgb": roi_result.get("mean_rgb")
                    }

                    if inspection_type and ("pattern" in str(inspection_type).lower()):
                        pattern_results.append(roi_data_out)
                    elif inspection_type and ("bright" in str(inspection_type).lower()):
                        brightness_results.append(roi_data_out)
    except Exception:
        traceback.print_exc()

    return pattern_results, brightness_results
