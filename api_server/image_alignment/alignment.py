"""
위치보정 (Image Alignment) 알고리즘 모듈

기준점(Fiducial Mark)을 찾아서 오프셋(dx, dy)과 회전 각도를 계산
"""

import cv2
import numpy as np
from typing import Tuple, Optional, Dict, List
from dataclasses import dataclass


@dataclass
class AlignmentResult:
    """위치보정 결과"""
    success: bool               # 보정 성공 여부
    dx: float                   # X 오프셋 (픽셀)
    dy: float                   # Y 오프셋 (픽셀)
    rotation_deg: float         # 회전 각도 (도)
    confidence: float           # 신뢰도 (0.0 ~ 1.0)
    found_points: List[Dict]    # 찾은 기준점들의 위치
    center_x: float = 0.0       # 회전 중심 X (템플릿 기준점 위치)
    center_y: float = 0.0       # 회전 중심 Y (템플릿 기준점 위치)
    transformation_matrix: Optional[np.ndarray] = None  # 변환 행렬


def load_image(image_path: str, grayscale: bool = True) -> Optional[np.ndarray]:
    """이미지 로드 (한글 경로 지원)"""
    try:
        if grayscale:
            img = cv2.imread(image_path, cv2.IMREAD_GRAYSCALE)
        else:
            img = cv2.imread(image_path, cv2.IMREAD_COLOR)
        
        if img is None:
            # 한글 경로 처리
            img_array = np.fromfile(image_path, np.uint8)
            if grayscale:
                img = cv2.imdecode(img_array, cv2.IMREAD_GRAYSCALE)
            else:
                img = cv2.imdecode(img_array, cv2.IMREAD_COLOR)
        
        return img
    except Exception as e:
        print(f"이미지 로드 오류: {e}")
        return None


def preprocess_image(img: np.ndarray) -> np.ndarray:
    """이미지 전처리 (매칭 정확도 향상)"""
    if img is None:
        return None
    
    # 가우시안 블러 (노이즈 제거)
    blurred = cv2.GaussianBlur(img, (3, 3), 0)
    
    # CLAHE 적용 (대비 향상)
    clahe = cv2.createCLAHE(clipLimit=3.0, tileGridSize=(8, 8))
    enhanced = clahe.apply(blurred)
    
    return enhanced


def find_fiducial_mark(
    test_image: np.ndarray,
    template: np.ndarray,
    search_region: Tuple[int, int, int, int]  # (x, y, w, h)
) -> Tuple[Optional[Tuple[int, int]], float]:
    """
    검색 영역 내에서 기준점 찾기 (슬라이딩 윈도우)
    
    Args:
        test_image: 테스트 이미지 (전체)
        template: 기준점 템플릿
        search_region: 검색 영역 (x, y, w, h)
    
    Returns:
        (찾은 위치 (x, y), 신뢰도)
    """
    sx, sy, sw, sh = search_region
    th, tw = template.shape[:2]
    
    # 검색 영역 추출
    if sy + sh > test_image.shape[0] or sx + sw > test_image.shape[1]:
        print(f"검색 영역이 이미지 범위를 벗어남")
        return None, 0.0
    
    search_area = test_image[sy:sy+sh, sx:sx+sw]
    
    # 템플릿이 검색 영역보다 크면 실패
    if th >= sh or tw >= sw:
        print(f"템플릿({tw}x{th})이 검색 영역({sw}x{sh})보다 큼")
        return None, 0.0
    
    # 템플릿 매칭 (슬라이딩 윈도우)
    result = cv2.matchTemplate(search_area, template, cv2.TM_CCOEFF_NORMED)
    min_val, max_val, min_loc, max_loc = cv2.minMaxLoc(result)
    
    # 찾은 위치 (전체 이미지 기준)
    found_x = sx + max_loc[0] + tw // 2  # 중심점
    found_y = sy + max_loc[1] + th // 2
    
    return (found_x, found_y), max_val


def calculate_alignment_single_point(
    original_pos: Tuple[int, int],
    found_pos: Tuple[int, int]
) -> AlignmentResult:
    """
    단일 기준점으로 위치보정 계산 (이동만, 회전 없음)
    """
    dx = found_pos[0] - original_pos[0]
    dy = found_pos[1] - original_pos[1]
    
    return AlignmentResult(
        success=True,
        dx=dx,
        dy=dy,
        rotation_deg=0.0,
        confidence=1.0,
        found_points=[{"x": found_pos[0], "y": found_pos[1]}],
        transformation_matrix=np.array([
            [1, 0, dx],
            [0, 1, dy]
        ], dtype=np.float32)
    )


def calculate_alignment_two_points(
    original_pos1: Tuple[int, int],
    original_pos2: Tuple[int, int],
    found_pos1: Tuple[int, int],
    found_pos2: Tuple[int, int]
) -> AlignmentResult:
    """
    2개 기준점으로 위치보정 계산 (이동 + 회전)
    """
    # 원본 벡터
    orig_vec = np.array([
        original_pos2[0] - original_pos1[0],
        original_pos2[1] - original_pos1[1]
    ], dtype=np.float64)
    
    # 찾은 벡터
    found_vec = np.array([
        found_pos2[0] - found_pos1[0],
        found_pos2[1] - found_pos1[1]
    ], dtype=np.float64)
    
    # 각도 계산
    orig_angle = np.arctan2(orig_vec[1], orig_vec[0])
    found_angle = np.arctan2(found_vec[1], found_vec[0])
    rotation_rad = found_angle - orig_angle
    rotation_deg = np.degrees(rotation_rad)
    
    # 이동량 계산 (첫 번째 점 기준)
    dx = found_pos1[0] - original_pos1[0]
    dy = found_pos1[1] - original_pos1[1]
    
    # 변환 행렬 생성 (회전 + 이동)
    cos_a = np.cos(rotation_rad)
    sin_a = np.sin(rotation_rad)
    
    # Affine 변환 행렬
    # 회전 중심은 found_pos1
    cx, cy = found_pos1
    transformation_matrix = np.array([
        [cos_a, -sin_a, cx - cos_a * original_pos1[0] + sin_a * original_pos1[1]],
        [sin_a, cos_a, cy - sin_a * original_pos1[0] - cos_a * original_pos1[1]]
    ], dtype=np.float32)
    
    return AlignmentResult(
        success=True,
        dx=dx,
        dy=dy,
        rotation_deg=rotation_deg,
        confidence=1.0,
        found_points=[
            {"x": found_pos1[0], "y": found_pos1[1]},
            {"x": found_pos2[0], "y": found_pos2[1]}
        ],
        transformation_matrix=transformation_matrix
    )


def apply_offset_to_roi(
    roi_x: int, roi_y: int, roi_w: int, roi_h: int,
    dx: float, dy: float, rotation_deg: float = 0.0,
    pivot: Tuple[int, int] = None
) -> Tuple[int, int, int, int]:
    """
    ROI 좌표에 오프셋 적용
    
    Args:
        roi_x, roi_y, roi_w, roi_h: 원본 ROI 좌표
        dx, dy: 이동량
        rotation_deg: 회전 각도 (도)
        pivot: 회전 중심점 (None이면 회전 안함)
    
    Returns:
        (new_x, new_y, new_w, new_h)
    """
    # 1. 이동 적용
    new_x = roi_x + dx
    new_y = roi_y + dy
    
    # 2. 회전 적용 (회전 중심 기준)
    if abs(rotation_deg) > 0.01 and pivot is not None:
        rad = np.radians(rotation_deg)
        cos_a, sin_a = np.cos(rad), np.sin(rad)
        px, py = pivot
        
        # ROI 중심점 회전
        cx = new_x + roi_w / 2
        cy = new_y + roi_h / 2
        
        new_cx = cos_a * (cx - px) - sin_a * (cy - py) + px
        new_cy = sin_a * (cx - px) + cos_a * (cy - py) + py
        
        new_x = new_cx - roi_w / 2
        new_y = new_cy - roi_h / 2
    
    return int(new_x), int(new_y), roi_w, roi_h


def run_alignment(
    test_image_path: str,
    template_image_path: str,
    fiducial_marks: List[Dict]
) -> AlignmentResult:
    """
    위치보정 실행 메인 함수
    
    Args:
        test_image_path: 테스트 이미지 경로
        template_image_path: 템플릿(기준) 이미지 경로
        fiducial_marks: 기준점 설정 리스트
            [{
                "template_x": int, "template_y": int,
                "template_w": int, "template_h": int,
                "search_x": int, "search_y": int,
                "search_w": int, "search_h": int
            }, ...]
    
    Returns:
        AlignmentResult
    """
    # 이미지 로드
    test_image = load_image(test_image_path)
    template_image = load_image(template_image_path)
    
    if test_image is None or template_image is None:
        return AlignmentResult(
            success=False, dx=0, dy=0, rotation_deg=0,
            confidence=0, found_points=[], transformation_matrix=None
        )
    
    # 전처리
    test_image = preprocess_image(test_image)
    template_image = preprocess_image(template_image)
    
    found_positions = []
    original_positions = []
    confidences = []
    
    for mark in fiducial_marks:
        # 템플릿에서 기준점 영역 추출
        tx, ty = mark["template_x"], mark["template_y"]
        tw, th = mark["template_w"], mark["template_h"]
        template_roi = template_image[ty:ty+th, tx:tx+tw]
        
        # 원본 위치 (중심점)
        orig_center = (tx + tw // 2, ty + th // 2)
        original_positions.append(orig_center)
        
        # 검색 영역
        search_region = (
            mark["search_x"], mark["search_y"],
            mark["search_w"], mark["search_h"]
        )
        
        # 기준점 찾기
        found_pos, confidence = find_fiducial_mark(
            test_image, template_roi, search_region
        )
        
        if found_pos is None:
            print(f"기준점 찾기 실패")
            return AlignmentResult(
                success=False, dx=0, dy=0, rotation_deg=0,
                confidence=0, found_points=[], transformation_matrix=None
            )
        
        found_positions.append(found_pos)
        confidences.append(confidence)
        print(f"기준점 발견: 원본{orig_center} → 찾음{found_pos} (신뢰도: {confidence:.3f})")
    
    # 기준점 개수에 따라 보정 계산
    avg_confidence = sum(confidences) / len(confidences)
    
    if len(found_positions) == 1:
        result = calculate_alignment_single_point(
            original_positions[0], found_positions[0]
        )
    elif len(found_positions) >= 2:
        result = calculate_alignment_two_points(
            original_positions[0], original_positions[1],
            found_positions[0], found_positions[1]
        )
    else:
        return AlignmentResult(
            success=False, dx=0, dy=0, rotation_deg=0,
            confidence=0, found_points=[], transformation_matrix=None
        )
    
    result.confidence = avg_confidence
    return result
