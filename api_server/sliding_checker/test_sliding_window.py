"""
슬라이딩 윈도우 패턴 매칭 테스트 스크립트

실행 방법:
    python test_sliding_window.py

테스트 내용:
    1. 가상 이미지 생성 (패턴이 약간 이동된 상황 시뮬레이션)
    2. 기존 방식 vs 슬라이딩 윈도우 방식 비교
"""

import cv2
import numpy as np
import sys
import os

# 같은 폴더의 모듈 import
sys.path.insert(0, os.path.dirname(__file__))
from sliding_window_matcher import (
    sliding_window_match,
    sliding_window_match_with_expansion,
    multi_scale_sliding_window_match,
    compare_methods
)


def create_test_images():
    """테스트용 가상 이미지 생성"""
    
    # 500x500 템플릿 이미지 (검은 배경에 흰색 사각형 패턴)
    template = np.zeros((500, 500), dtype=np.uint8)
    # 패턴: (100, 100) 위치에 80x80 흰색 사각형
    cv2.rectangle(template, (100, 100), (180, 180), 255, -1)
    # 추가 특징: 대각선
    cv2.line(template, (100, 100), (180, 180), 128, 2)
    
    # 테스트 이미지 1: 패턴이 동일 위치 (기존 방식도 OK)
    test_same_pos = template.copy()
    
    # 테스트 이미지 2: 패턴이 약간 이동됨 (기존 방식 NG, 슬라이딩 OK)
    test_shifted = np.zeros((500, 500), dtype=np.uint8)
    # 패턴이 (120, 115) 위치로 20px, 15px 이동
    cv2.rectangle(test_shifted, (120, 115), (200, 195), 255, -1)
    cv2.line(test_shifted, (120, 115), (200, 195), 128, 2)
    
    # 테스트 이미지 3: 패턴 없음 (둘 다 NG)
    test_no_pattern = np.zeros((500, 500), dtype=np.uint8)
    # 다른 위치에 다른 모양
    cv2.circle(test_no_pattern, (300, 300), 50, 255, -1)
    
    return template, test_same_pos, test_shifted, test_no_pattern


def test_fixed_position_vs_sliding():
    """고정 위치 비교 vs 슬라이딩 윈도우 비교"""
    
    print("=" * 70)
    print("테스트: 고정 위치 비교 vs 슬라이딩 윈도우 비교")
    print("=" * 70)
    
    template, test_same, test_shifted, test_no_pattern = create_test_images()
    
    # 패턴 ROI 좌표 (템플릿 기준)
    pattern_x, pattern_y = 100, 100
    pattern_w, pattern_h = 80, 80
    
    # 템플릿에서 패턴 추출
    pattern = template[pattern_y:pattern_y+pattern_h, pattern_x:pattern_x+pattern_w]
    
    print(f"\n패턴 위치: ({pattern_x}, {pattern_y}), 크기: {pattern_w}x{pattern_h}")
    
    # ========== 테스트 1: 동일 위치 ==========
    print("\n" + "-" * 50)
    print("테스트 1: 패턴이 동일 위치에 있는 경우")
    print("-" * 50)
    
    # 고정 위치 방식 (기존)
    test_roi_same = test_same[pattern_y:pattern_y+pattern_h, pattern_x:pattern_x+pattern_w]
    res_fixed = cv2.matchTemplate(test_roi_same, pattern, cv2.TM_CCOEFF_NORMED)
    score_fixed = float(res_fixed[0, 0])  # 1x1 결과
    print(f"  [고정 위치] 점수: {score_fixed:.4f}, 결과 크기: {res_fixed.shape}")
    
    # 슬라이딩 윈도우 방식
    search_area = test_same[50:230, 50:230]  # 확장된 검색 영역
    result_sliding = sliding_window_match(search_area, pattern, search_offset=(50, 50))
    print(f"  [슬라이딩]  점수: {result_sliding.score:.4f}, 찾은 위치: ({result_sliding.found_x_global}, {result_sliding.found_y_global})")
    
    # ========== 테스트 2: 패턴 이동 ==========
    print("\n" + "-" * 50)
    print("테스트 2: 패턴이 (120, 115)로 이동한 경우")
    print("-" * 50)
    
    # 고정 위치 방식 - 원래 위치에서 비교 (패턴이 없는 곳)
    test_roi_shifted = test_shifted[pattern_y:pattern_y+pattern_h, pattern_x:pattern_x+pattern_w]
    res_fixed = cv2.matchTemplate(test_roi_shifted, pattern, cv2.TM_CCOEFF_NORMED)
    score_fixed = float(res_fixed[0, 0])
    print(f"  [고정 위치] 점수: {score_fixed:.4f} ← 낮음! (원래 위치에 패턴 없음)")
    
    # 슬라이딩 윈도우 방식 - 검색 영역 내에서 찾음
    search_area = test_shifted[50:250, 50:250]  # 넓은 검색 영역
    result_sliding = sliding_window_match(search_area, pattern, search_offset=(50, 50))
    print(f"  [슬라이딩]  점수: {result_sliding.score:.4f}, 찾은 위치: ({result_sliding.found_x_global}, {result_sliding.found_y_global})")
    print(f"              → 패턴이 이동한 실제 위치 (120, 115) 근처 발견!")
    
    # ========== 테스트 3: 패턴 없음 ==========
    print("\n" + "-" * 50)
    print("테스트 3: 패턴이 없는 경우")
    print("-" * 50)
    
    # 고정 위치 방식
    test_roi_no = test_no_pattern[pattern_y:pattern_y+pattern_h, pattern_x:pattern_x+pattern_w]
    res_fixed = cv2.matchTemplate(test_roi_no, pattern, cv2.TM_CCOEFF_NORMED)
    score_fixed = float(res_fixed[0, 0])
    print(f"  [고정 위치] 점수: {score_fixed:.4f}")
    
    # 슬라이딩 윈도우 방식
    search_area = test_no_pattern[50:250, 50:250]
    result_sliding = sliding_window_match(search_area, pattern, search_offset=(50, 50))
    print(f"  [슬라이딩]  점수: {result_sliding.score:.4f}")
    print(f"              → 둘 다 낮은 점수 (패턴 없음 정상 감지)")


def test_expansion_search():
    """확장 검색 영역 테스트"""
    
    print("\n" + "=" * 70)
    print("테스트: 확장 검색 영역 (expansion)")
    print("=" * 70)
    
    template, _, test_shifted, _ = create_test_images()
    
    pattern_x, pattern_y = 100, 100
    pattern_w, pattern_h = 80, 80
    pattern = template[pattern_y:pattern_y+pattern_h, pattern_x:pattern_x+pattern_w]
    
    print(f"\n패턴 원래 위치: ({pattern_x}, {pattern_y})")
    print(f"테스트 이미지에서 패턴 실제 위치: (120, 115) - 20px, 15px 이동됨")
    
    # 확장 검색 테스트
    for expansion in [10, 20, 30, 50]:
        result = sliding_window_match_with_expansion(
            full_image=test_shifted,
            pattern_image=pattern,
            pattern_origin=(pattern_x, pattern_y),
            expansion_pixels=expansion
        )
        
        found = "✓ 찾음" if result.score > 0.8 else "✗ 못찾음"
        print(f"\n  expansion={expansion}px: 점수={result.score:.4f} {found}")
        print(f"    찾은 위치: ({result.found_x_global}, {result.found_y_global})")
        
        if expansion < 20:
            print(f"    → 확장 범위가 너무 작아서 이동된 패턴을 포함하지 못함")


def test_multi_scale():
    """멀티 스케일 테스트"""
    
    print("\n" + "=" * 70)
    print("테스트: 멀티 스케일 매칭")
    print("=" * 70)
    
    # 원본 패턴
    pattern = np.zeros((100, 100), dtype=np.uint8)
    cv2.rectangle(pattern, (20, 20), (80, 80), 255, -1)
    cv2.line(pattern, (20, 20), (80, 80), 128, 3)
    
    # 검색 영역에 크기가 다른 패턴 배치
    search = np.zeros((300, 300), dtype=np.uint8)
    # 90% 크기의 패턴 (90x90 → 내부 54x54)
    cv2.rectangle(search, (100 + 18, 100 + 18), (100 + 72, 100 + 72), 255, -1)
    cv2.line(search, (100 + 18, 100 + 18), (100 + 72, 100 + 72), 128, 2)
    
    print(f"\n패턴 크기: 100x100")
    print(f"검색 영역의 실제 패턴: 약 90% 스케일")
    
    # 단일 스케일 매칭
    result_single = sliding_window_match(search, pattern)
    print(f"\n  [단일 스케일] 점수: {result_single.score:.4f}")
    
    # 멀티 스케일 매칭
    result_multi = multi_scale_sliding_window_match(
        search, pattern,
        scales=[0.8, 0.9, 1.0, 1.1, 1.2]
    )
    print(f"  [멀티 스케일] 점수: {result_multi.score:.4f}")
    print(f"    → 멀티 스케일이 더 높은 점수 (크기 변동 대응)")


def test_speed_comparison():
    """속도 비교"""
    import time
    
    print("\n" + "=" * 70)
    print("테스트: 속도 비교")
    print("=" * 70)
    
    # 큰 이미지 생성
    template = np.random.randint(0, 256, (1000, 1000), dtype=np.uint8)
    pattern = template[100:200, 100:200].copy()  # 100x100 패턴
    
    iterations = 50
    
    # 고정 위치 방식 속도
    test_roi = template[100:200, 100:200]
    start = time.perf_counter()
    for _ in range(iterations):
        res = cv2.matchTemplate(test_roi, pattern, cv2.TM_CCOEFF_NORMED)
    fixed_time = (time.perf_counter() - start) / iterations * 1000
    
    # 슬라이딩 윈도우 (200x200 검색 영역)
    search_200 = template[50:250, 50:250]
    start = time.perf_counter()
    for _ in range(iterations):
        res = cv2.matchTemplate(search_200, pattern, cv2.TM_CCOEFF_NORMED)
    sliding_200_time = (time.perf_counter() - start) / iterations * 1000
    
    # 슬라이딩 윈도우 (500x500 검색 영역)
    search_500 = template[0:500, 0:500]
    start = time.perf_counter()
    for _ in range(iterations):
        res = cv2.matchTemplate(search_500, pattern, cv2.TM_CCOEFF_NORMED)
    sliding_500_time = (time.perf_counter() - start) / iterations * 1000
    
    print(f"\n패턴 크기: 100x100")
    print(f"반복 횟수: {iterations}회 평균")
    print(f"\n  [고정 위치]        {fixed_time:.3f}ms  (비교 1회)")
    print(f"  [슬라이딩 200x200] {sliding_200_time:.3f}ms  (비교 {101*101:,}회)")
    print(f"  [슬라이딩 500x500] {sliding_500_time:.3f}ms  (비교 {401*401:,}회)")
    print(f"\n  → OpenCV가 최적화되어 있어서 슬라이딩도 충분히 빠름!")


if __name__ == "__main__":
    print("\n" + "█" * 70)
    print("       슬라이딩 윈도우 패턴 매칭 테스트")
    print("█" * 70)
    
    test_fixed_position_vs_sliding()
    test_expansion_search()
    test_multi_scale()
    test_speed_comparison()
    
    print("\n\n" + "=" * 70)
    print("비교 설명")
    print("=" * 70)
    compare_methods()
