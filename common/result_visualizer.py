"""공통 결과 이미지 시각화 유틸리티
- 다각형(polygon) 또는 사각형(rect) 모두 처리
- 텍스트 배경, 최종 텍스트, 파일 저장 기능 제공
"""
from typing import Optional, Dict, Any
import cv2
import numpy as np
import os
import uuid
from datetime import datetime


def draw_roi_box(
    img: np.ndarray,
    pos: Dict[str, Any],
    name: Optional[str] = None,
    result: Optional[str] = None,
    score: Optional[float] = None,
    mean_sat: Optional[float] = None,
    color: Optional[tuple] = None,
    thickness: int = 2,
    font_scale: float = 0.6,
) -> None:
    """주어진 ROI 정보를 이용해 이미지에 바운딩과 텍스트를 그립니다.
    - pos: {'x','y','width','height'} 또는 {'polygon': [[x,y],...]}
    - name/result/score/mean_sat는 텍스트 구성에 사용
    """
    if pos is None:
        return

    if color is None:
        color = (0, 255, 0) if result == "OK" else (0, 0, 255)

    # 텍스트 구성
    if mean_sat is not None:
        text = f"{name}: {result} (Sat={mean_sat:.1f})"
    elif score is not None:
        try:
            text = f"{name}: {result} ({score:.2f})"
        except Exception:
            text = f"{name}: {result}"
    else:
        text = f"{name}: {result}"

    h_img, w_img = img.shape[:2]

    # 다각형이 있으면 폴리라인, 없으면 사각형
    if isinstance(pos.get("polygon"), (list, tuple)) and len(pos.get("polygon")) >= 3:
        pts = np.array(pos.get("polygon"), dtype=np.int32)
        cv2.polylines(img, [pts], True, color, thickness)
        centroid = np.mean(pts, axis=0).astype(int)
        text_x, text_y = int(centroid[0]), int(centroid[1])
    else:
        x = int(float(pos.get("x", 0)))
        y = int(float(pos.get("y", 0)))
        w = int(float(pos.get("width", pos.get("w", 0))))
        h = int(float(pos.get("height", pos.get("h", 0))))
        cv2.rectangle(img, (x, y), (x + w, y + h), color, thickness)
        text_x = x
        text_y = y - 10 if y > 20 else y + h + 20
        if text_y < 20:
            text_y = 30

    # 텍스트 배경(가독성 향상)
    (text_w, text_h), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, 2)
    bg_tl = (max(0, text_x - 5), max(0, text_y - text_h - 5))
    bg_br = (min(w_img, text_x + text_w + 5), min(h_img, text_y + baseline + 5))
    cv2.rectangle(img, bg_tl, bg_br, (0, 0, 0), -1)
    cv2.putText(img, text, (text_x, text_y), cv2.FONT_HERSHEY_SIMPLEX, font_scale, color, 2)


def draw_final_text(img: np.ndarray, final_result: str, offset_x: int = 300, offset_y: int = 30) -> None:
    img_h, img_w = img.shape[:2]
    final_color = (0, 255, 0) if final_result == "OK" else (0, 0, 255)
    final_text = f"Final Result: {final_result}"
    cv2.putText(img, final_text, (img_w - offset_x, img_h - offset_y), cv2.FONT_HERSHEY_SIMPLEX, 1.0, final_color, 2)


def save_result_image(img: np.ndarray, result_dir: str = "/app/images", prefix: str = "result") -> str:
    os.makedirs(result_dir, exist_ok=True)
    timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
    unique_id = str(uuid.uuid4())[:8]
    result_filename = f"{prefix}_{timestamp}_{unique_id}.jpg"
    result_path = os.path.join(result_dir, result_filename)
    cv2.imwrite(result_path, img)
    return result_path
