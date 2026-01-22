"""
슬라이딩 윈도우 방식 패턴 매칭 모듈

기존 similarity_template_matching과의 차이점:
- 기존: 동일 좌표의 ROI를 1:1 비교 (template과 test가 같은 크기 → matchTemplate 결과가 1x1)
- 슬라이딩 윈도우: 검색 영역 내에서 패턴을 찾아 최적 위치와 점수 반환

사용 시나리오:
- 검사 대상의 위치가 약간씩 변할 수 있는 경우
- 패턴의 존재 여부와 위치를 동시에 확인해야 하는 경우
"""

import cv2
import numpy as np
from typing import Tuple, Optional, Dict, List
from dataclasses import dataclass


@dataclass
class SlidingWindowResult:
    """슬라이딩 윈도우 매칭 결과"""
    score: float                    # 최고 유사도 점수 (0.0 ~ 1.0)
    found_x: int                    # 찾은 위치 X (검색 영역 기준)
    found_y: int                    # 찾은 위치 Y (검색 영역 기준)
    found_x_global: int             # 찾은 위치 X (전체 이미지 기준)
    found_y_global: int             # 찾은 위치 Y (전체 이미지 기준)
    pattern_width: int              # 패턴 너비
    pattern_height: int             # 패턴 높이
    method_scores: Dict[str, float] # 각 매칭 방법별 점수


def sliding_window_match(
    search_image: np.ndarray,
    pattern_image: np.ndarray,
    search_offset: Tuple[int, int] = (0, 0)
) -> SlidingWindowResult:
    """
    슬라이딩 윈도우 방식 템플릿 매칭
    
    cv2.matchTemplate의 실제 슬라이딩 윈도우 동작:
    - search_image (H x W) 위에서 pattern_image (h x w)를 이동하며 비교
    - 결과 크기: (H-h+1) x (W-w+1)
    - 결과의 각 픽셀은 해당 위치에서의 유사도 점수
    
    Args:
        search_image: 검색 영역 이미지 (패턴보다 커야 함)
        pattern_image: 찾을 패턴 이미지
        search_offset: 검색 영역의 전체 이미지 기준 오프셋 (x, y)
    
    Returns:
        SlidingWindowResult: 매칭 결과 (최고 점수, 찾은 위치 등)
    """
    if search_image is None or pattern_image is None:
        return SlidingWindowResult(
            score=0.0, found_x=0, found_y=0,
            found_x_global=search_offset[0], found_y_global=search_offset[1],
            pattern_width=0, pattern_height=0, method_scores={}
        )
    
    h_search, w_search = search_image.shape[:2]
    h_pattern, w_pattern = pattern_image.shape[:2]
    
    # 패턴이 검색 영역보다 크면 리사이즈
    if h_pattern > h_search or w_pattern > w_search:
        scale = min(h_search / h_pattern, w_search / w_pattern) * 0.9
        new_w = max(1, int(w_pattern * scale))
        new_h = max(1, int(h_pattern * scale))
        pattern_image = cv2.resize(pattern_image, (new_w, new_h))
        h_pattern, w_pattern = pattern_image.shape[:2]
    
    # 여러 매칭 방법 사용
    methods = {
        'TM_CCOEFF_NORMED': cv2.TM_CCOEFF_NORMED,
        'TM_CCORR_NORMED': cv2.TM_CCORR_NORMED,
        'TM_SQDIFF_NORMED': cv2.TM_SQDIFF_NORMED
    }
    
    method_scores = {}
    best_locations = []
    
    for method_name, method in methods.items():
        try:
            # 핵심: matchTemplate은 슬라이딩 윈도우로 모든 위치 비교
            # 결과 배열 크기: (h_search - h_pattern + 1) x (w_search - w_pattern + 1)
            result = cv2.matchTemplate(search_image, pattern_image, method)
            
            # 최적 위치 찾기
            min_val, max_val, min_loc, max_loc = cv2.minMaxLoc(result)
            
            if method == cv2.TM_SQDIFF_NORMED:
                # SQDIFF는 낮을수록 좋음 → 점수 반전
                score = 1.0 - min_val
                best_loc = min_loc
            else:
                score = max_val
                best_loc = max_loc
            
            method_scores[method_name] = max(0.0, min(1.0, score))
            best_locations.append(best_loc)
            
        except Exception as e:
            print(f"매칭 방법 {method_name} 오류: {e}")
            method_scores[method_name] = 0.0
            best_locations.append((0, 0))
    
    # 평균 점수 계산
    avg_score = np.mean(list(method_scores.values())) if method_scores else 0.0
    
    # 가장 높은 점수를 가진 방법의 위치 사용 (SQDIFF 제외)
    best_method_idx = max(range(len(methods)), 
                         key=lambda i: list(method_scores.values())[i] 
                         if list(methods.keys())[i] != 'TM_SQDIFF_NORMED' else 0)
    best_loc = best_locations[best_method_idx]
    
    return SlidingWindowResult(
        score=float(avg_score),
        found_x=best_loc[0],
        found_y=best_loc[1],
        found_x_global=search_offset[0] + best_loc[0],
        found_y_global=search_offset[1] + best_loc[1],
        pattern_width=w_pattern,
        pattern_height=h_pattern,
        method_scores=method_scores
    )


def sliding_window_match_with_expansion(
    full_image: np.ndarray,
    pattern_image: np.ndarray,
    pattern_origin: Tuple[int, int],
    expansion_pixels: int = 50
) -> SlidingWindowResult:
    """
    패턴 원본 위치 주변으로 검색 영역을 확장하여 슬라이딩 윈도우 매칭
    
    사용 시나리오:
    - 패턴의 대략적인 위치는 알지만 정확한 위치가 약간 다를 수 있는 경우
    - expansion_pixels만큼 상하좌우로 검색 범위 확장
    
    Args:
        full_image: 전체 검사 이미지
        pattern_image: 찾을 패턴 이미지
        pattern_origin: 패턴의 예상 위치 (x, y)
        expansion_pixels: 검색 영역 확장 크기 (픽셀)
    
    Returns:
        SlidingWindowResult: 매칭 결과
    """
    h_img, w_img = full_image.shape[:2]
    h_pattern, w_pattern = pattern_image.shape[:2]
    px, py = pattern_origin
    
    # 검색 영역 계산 (패턴 위치 기준 확장)
    search_x = max(0, px - expansion_pixels)
    search_y = max(0, py - expansion_pixels)
    search_x2 = min(w_img, px + w_pattern + expansion_pixels)
    search_y2 = min(h_img, py + h_pattern + expansion_pixels)
    
    # 검색 영역 추출
    search_region = full_image[search_y:search_y2, search_x:search_x2]
    
    return sliding_window_match(
        search_image=search_region,
        pattern_image=pattern_image,
        search_offset=(search_x, search_y)
    )


def multi_scale_sliding_window_match(
    search_image: np.ndarray,
    pattern_image: np.ndarray,
    scales: List[float] = None,
    search_offset: Tuple[int, int] = (0, 0)
) -> SlidingWindowResult:
    """
    멀티 스케일 슬라이딩 윈도우 매칭
    
    패턴 크기가 약간 다를 수 있는 경우 여러 스케일로 검색
    
    Args:
        search_image: 검색 영역 이미지
        pattern_image: 찾을 패턴 이미지
        scales: 검색할 스케일 목록 (기본: [0.8, 0.9, 1.0, 1.1, 1.2])
        search_offset: 검색 영역의 전체 이미지 기준 오프셋
    
    Returns:
        SlidingWindowResult: 가장 높은 점수의 결과
    """
    if scales is None:
        scales = [0.8, 0.9, 1.0, 1.1, 1.2]
    
    best_result = None
    best_score = -1.0
    
    h_search, w_search = search_image.shape[:2]
    h_orig, w_orig = pattern_image.shape[:2]
    
    for scale in scales:
        # 패턴 리사이즈
        new_w = max(1, int(w_orig * scale))
        new_h = max(1, int(h_orig * scale))
        
        # 리사이즈된 패턴이 검색 영역보다 크면 스킵
        if new_h >= h_search or new_w >= w_search:
            continue
        
        scaled_pattern = cv2.resize(pattern_image, (new_w, new_h))
        
        # 매칭 수행
        result = sliding_window_match(search_image, scaled_pattern, search_offset)
        
        if result.score > best_score:
            best_score = result.score
            best_result = result
    
    # 결과가 없으면 기본 결과 반환
    if best_result is None:
        return SlidingWindowResult(
            score=0.0, found_x=0, found_y=0,
            found_x_global=search_offset[0], found_y_global=search_offset[1],
            pattern_width=w_orig, pattern_height=h_orig, method_scores={}
        )
    
    return best_result


def preprocess_for_matching(img: np.ndarray) -> np.ndarray:
    """매칭을 위한 이미지 전처리"""
    if img is None:
        return None
    
    # 그레이스케일 변환
    if len(img.shape) == 3:
        img = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY)
    
    # 노이즈 제거
    img = cv2.GaussianBlur(img, (3, 3), 0)
    
    # CLAHE 적용
    clahe = cv2.createCLAHE(clipLimit=3.0, tileGridSize=(8, 8))
    img = clahe.apply(img)
    
    return img


# ============================================================================
# 예시 및 테스트 함수
# ============================================================================

def example_usage():
    """사용 예시"""
    
    # 1. 기본 슬라이딩 윈도우 매칭
    print("=== 기본 슬라이딩 윈도우 매칭 ===")
    print("""
    # 검색 영역 (500x500)에서 패턴 (100x100)을 찾기
    search_image = cv2.imread("search_area.png", cv2.IMREAD_GRAYSCALE)
    pattern_image = cv2.imread("pattern.png", cv2.IMREAD_GRAYSCALE)
    
    result = sliding_window_match(search_image, pattern_image)
    
    print(f"유사도 점수: {result.score:.4f}")
    print(f"찾은 위치: ({result.found_x}, {result.found_y})")
    print(f"각 방법별 점수: {result.method_scores}")
    """)
    
    # 2. 확장 검색 영역 매칭
    print("\n=== 확장 검색 영역 매칭 ===")
    print("""
    # 패턴의 예상 위치 (100, 200) 주변 50픽셀 확장하여 검색
    full_image = cv2.imread("full_image.png", cv2.IMREAD_GRAYSCALE)
    pattern = cv2.imread("pattern.png", cv2.IMREAD_GRAYSCALE)
    
    result = sliding_window_match_with_expansion(
        full_image=full_image,
        pattern_image=pattern,
        pattern_origin=(100, 200),  # 예상 위치
        expansion_pixels=50          # 상하좌우 50픽셀 확장
    )
    
    print(f"실제 찾은 위치: ({result.found_x_global}, {result.found_y_global})")
    """)
    
    # 3. 멀티 스케일 매칭
    print("\n=== 멀티 스케일 매칭 ===")
    print("""
    # 패턴 크기가 80%~120% 범위에서 변할 수 있는 경우
    result = multi_scale_sliding_window_match(
        search_image=search_image,
        pattern_image=pattern,
        scales=[0.8, 0.9, 1.0, 1.1, 1.2]
    )
    """)


def compare_methods():
    """기존 방식과 슬라이딩 윈도우 방식 비교 설명"""
    
    comparison = """
    ╔══════════════════════════════════════════════════════════════════════════════╗
    ║                      기존 방식 vs 슬라이딩 윈도우 방식 비교                      ║
    ╠══════════════════════════════════════════════════════════════════════════════╣
    ║                                                                              ║
    ║  [기존 방식: similarity_template_matching]                                    ║
    ║  ─────────────────────────────────────────                                   ║
    ║  • 템플릿과 테스트 이미지에서 동일한 좌표의 ROI 추출                            ║
    ║  • template_roi = template[y:y+h, x:x+w]                                     ║
    ║  • test_roi = test[y:y+h, x:x+w]                                             ║
    ║  • 두 ROI가 같은 크기 → matchTemplate 결과가 1x1                              ║
    ║  • 실질적으로 "고정 위치 1:1 비교"                                             ║
    ║                                                                              ║
    ║  장점: 매우 빠름 (단일 비교)                                                   ║
    ║  단점: 위치가 정확히 일치해야 함                                               ║
    ║                                                                              ║
    ╠══════════════════════════════════════════════════════════════════════════════╣
    ║                                                                              ║
    ║  [슬라이딩 윈도우 방식: sliding_window_match]                                  ║
    ║  ─────────────────────────────────────────                                   ║
    ║  • 검색 영역(큰 이미지)에서 패턴(작은 이미지)을 이동하며 비교                    ║
    ║  • search_area (H x W) > pattern (h x w)                                     ║
    ║  • matchTemplate 결과: (H-h+1) x (W-w+1) 배열                                 ║
    ║  • 모든 위치에서의 유사도를 계산하여 최적 위치 찾음                              ║
    ║                                                                              ║
    ║  장점: 위치 변동 허용, 패턴 검출 가능                                          ║
    ║  단점: 검색 영역이 클수록 느려짐                                               ║
    ║                                                                              ║
    ╠══════════════════════════════════════════════════════════════════════════════╣
    ║                                                                              ║
    ║  [비교 횟수 계산]                                                             ║
    ║  ─────────────────                                                           ║
    ║  • 검색 영역: 500 x 500                                                       ║
    ║  • 패턴: 100 x 100                                                            ║
    ║  • 비교 횟수: (500-100+1) x (500-100+1) = 401 x 401 = 160,801회               ║
    ║                                                                              ║
    ║  • 검색 영역: 200 x 200 (확장 50픽셀)                                          ║
    ║  • 패턴: 100 x 100                                                            ║
    ║  • 비교 횟수: (200-100+1) x (200-100+1) = 101 x 101 = 10,201회                ║
    ║                                                                              ║
    ╚══════════════════════════════════════════════════════════════════════════════╝
    """
    print(comparison)


if __name__ == "__main__":
    print("슬라이딩 윈도우 패턴 매칭 모듈")
    print("=" * 60)
    example_usage()
    print()
    compare_methods()
