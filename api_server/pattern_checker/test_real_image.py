"""
실제 이미지로 슬라이딩 윈도우 테스트

사용법:
    python test_real_image.py

기능:
    1. 실제 이미지 2장 선택
    2. ROI 영역 마우스로 지정
    3. 고정 위치 vs 슬라이딩 윈도우 비교
"""

import cv2
import numpy as np
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
from sliding_window_matcher import (
    sliding_window_match,
    sliding_window_match_with_expansion,
    multi_scale_sliding_window_match
)

# 이미지 폴더 경로
IMAGE_DIR = r"c:\Users\pc\Desktop\비전 시스템\비전시스템 개발\VISION_SAMCO\Data\images"


class ROISelector:
    """마우스로 ROI 선택"""
    def __init__(self, window_name, image):
        self.window_name = window_name
        self.image = image.copy()
        self.original = image.copy()
        self.start_point = None
        self.end_point = None
        self.selecting = False
        self.roi = None
        
    def mouse_callback(self, event, x, y, flags, param):
        if event == cv2.EVENT_LBUTTONDOWN:
            self.start_point = (x, y)
            self.selecting = True
            
        elif event == cv2.EVENT_MOUSEMOVE and self.selecting:
            self.image = self.original.copy()
            cv2.rectangle(self.image, self.start_point, (x, y), (0, 255, 0), 2)
            cv2.imshow(self.window_name, self.image)
            
        elif event == cv2.EVENT_LBUTTONUP:
            self.selecting = False
            self.end_point = (x, y)
            x1, y1 = self.start_point
            x2, y2 = self.end_point
            self.roi = (min(x1, x2), min(y1, y2), abs(x2-x1), abs(y2-y1))
            
    def select(self):
        cv2.namedWindow(self.window_name, cv2.WINDOW_NORMAL)
        cv2.setMouseCallback(self.window_name, self.mouse_callback)
        cv2.imshow(self.window_name, self.image)
        
        print(f"[{self.window_name}] 마우스로 ROI 영역을 드래그하세요. Enter로 확정, ESC로 취소")
        
        while True:
            key = cv2.waitKey(1) & 0xFF
            if key == 13:  # Enter
                break
            elif key == 27:  # ESC
                self.roi = None
                break
                
        cv2.destroyWindow(self.window_name)
        return self.roi


def load_image(path):
    """한글 경로 지원 이미지 로드"""
    try:
        img = cv2.imdecode(np.fromfile(path, np.uint8), cv2.IMREAD_COLOR)
        return img
    except Exception as e:
        print(f"이미지 로드 실패: {e}")
        return None


def list_images(limit=20):
    """이미지 목록 출력"""
    files = [f for f in os.listdir(IMAGE_DIR) 
             if f.endswith(('.jpg', '.png')) and not f.startswith('result_')]
    files.sort(reverse=True)  # 최신순
    return files[:limit]


def show_comparison_result(template_img, test_img, roi, result_fixed, result_sliding, expansion):
    """비교 결과 시각화"""
    # 결과 이미지 생성
    h1, w1 = template_img.shape[:2]
    h2, w2 = test_img.shape[:2]
    
    # 두 이미지를 나란히 배치
    combined = np.zeros((max(h1, h2), w1 + w2 + 20, 3), dtype=np.uint8)
    combined[:h1, :w1] = template_img
    combined[:h2, w1+20:] = test_img
    
    x, y, w, h = roi
    
    # 템플릿 ROI (파란색)
    cv2.rectangle(combined, (x, y), (x+w, y+h), (255, 0, 0), 2)
    cv2.putText(combined, "Pattern", (x, y-10), cv2.FONT_HERSHEY_SIMPLEX, 0.7, (255, 0, 0), 2)
    
    # 테스트 이미지 - 고정 위치 (빨간색)
    offset_x = w1 + 20
    cv2.rectangle(combined, (offset_x + x, y), (offset_x + x + w, y + h), (0, 0, 255), 2)
    cv2.putText(combined, f"Fixed: {result_fixed:.3f}", (offset_x + x, y - 10), 
                cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 0, 255), 2)
    
    # 테스트 이미지 - 슬라이딩 찾은 위치 (초록색)
    fx, fy = result_sliding.found_x_global, result_sliding.found_y_global
    cv2.rectangle(combined, (offset_x + fx, fy), 
                  (offset_x + fx + result_sliding.pattern_width, fy + result_sliding.pattern_height), 
                  (0, 255, 0), 2)
    cv2.putText(combined, f"Sliding: {result_sliding.score:.3f}", (offset_x + fx, fy - 10), 
                cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 255, 0), 2)
    
    # 검색 영역 표시 (노란색 점선)
    search_x = max(0, x - expansion)
    search_y = max(0, y - expansion)
    search_x2 = min(w2, x + w + expansion)
    search_y2 = min(h2, y + h + expansion)
    cv2.rectangle(combined, (offset_x + search_x, search_y), 
                  (offset_x + search_x2, search_y2), (0, 255, 255), 1)
    
    # 정보 텍스트
    info_y = max(h1, h2) - 80
    cv2.putText(combined, f"[Blue] Pattern ROI: ({x}, {y}, {w}, {h})", 
                (10, info_y), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (255, 255, 255), 1)
    cv2.putText(combined, f"[Red] Fixed Position Score: {result_fixed:.4f}", 
                (10, info_y + 25), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 0, 255), 1)
    cv2.putText(combined, f"[Green] Sliding Found: ({fx}, {fy}), Score: {result_sliding.score:.4f}", 
                (10, info_y + 50), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 255, 0), 1)
    
    return combined


def run_interactive_test():
    """인터랙티브 테스트 실행"""
    
    print("\n" + "=" * 60)
    print("       슬라이딩 윈도우 실제 이미지 테스트")
    print("=" * 60)
    
    # 1. 이미지 목록 표시
    images = list_images(30)
    print("\n최근 이미지 목록:")
    for i, img in enumerate(images):
        print(f"  [{i:2d}] {img}")
    
    # 2. 템플릿 이미지 선택
    print("\n" + "-" * 40)
    try:
        idx1 = int(input("템플릿 이미지 번호 선택: "))
        template_path = os.path.join(IMAGE_DIR, images[idx1])
    except (ValueError, IndexError):
        print("잘못된 입력")
        return
    
    # 3. 테스트 이미지 선택
    try:
        idx2 = int(input("테스트 이미지 번호 선택: "))
        test_path = os.path.join(IMAGE_DIR, images[idx2])
    except (ValueError, IndexError):
        print("잘못된 입력")
        return
    
    # 4. 이미지 로드
    template_img = load_image(template_path)
    test_img = load_image(test_path)
    
    if template_img is None or test_img is None:
        print("이미지 로드 실패")
        return
    
    print(f"\n템플릿: {template_img.shape}")
    print(f"테스트: {test_img.shape}")
    
    # 5. ROI 선택
    print("\n" + "-" * 40)
    print("템플릿 이미지에서 패턴 영역을 선택하세요...")
    
    selector = ROISelector("Template - ROI 선택", template_img)
    roi = selector.select()
    
    if roi is None or roi[2] < 10 or roi[3] < 10:
        print("ROI 선택 취소됨 또는 너무 작음")
        return
    
    x, y, w, h = roi
    print(f"선택된 ROI: x={x}, y={y}, w={w}, h={h}")
    
    # 6. 확장 픽셀 입력
    try:
        expansion = int(input("검색 영역 확장 픽셀 (기본 50): ") or "50")
    except ValueError:
        expansion = 50
    
    # 7. 비교 실행
    print("\n" + "-" * 40)
    print("비교 실행 중...")
    
    # 그레이스케일 변환
    template_gray = cv2.cvtColor(template_img, cv2.COLOR_BGR2GRAY)
    test_gray = cv2.cvtColor(test_img, cv2.COLOR_BGR2GRAY)
    
    # 패턴 추출
    pattern = template_gray[y:y+h, x:x+w]
    
    # 고정 위치 비교
    test_roi_fixed = test_gray[y:y+h, x:x+w]
    res_fixed = cv2.matchTemplate(test_roi_fixed, pattern, cv2.TM_CCOEFF_NORMED)
    score_fixed = float(res_fixed[0, 0])
    
    # 슬라이딩 윈도우 비교
    result_sliding = sliding_window_match_with_expansion(
        full_image=test_gray,
        pattern_image=pattern,
        pattern_origin=(x, y),
        expansion_pixels=expansion
    )
    
    # 8. 결과 출력
    print("\n" + "=" * 60)
    print("                    결과 비교")
    print("=" * 60)
    print(f"\n  [고정 위치 방식]")
    print(f"    위치: ({x}, {y})")
    print(f"    점수: {score_fixed:.4f}")
    print(f"    판정: {'OK' if score_fixed > 0.8 else 'NG'}")
    
    print(f"\n  [슬라이딩 윈도우 방식]")
    print(f"    찾은 위치: ({result_sliding.found_x_global}, {result_sliding.found_y_global})")
    print(f"    점수: {result_sliding.score:.4f}")
    print(f"    판정: {'OK' if result_sliding.score > 0.8 else 'NG'}")
    print(f"    방법별 점수: {result_sliding.method_scores}")
    
    # 위치 차이
    dx = result_sliding.found_x_global - x
    dy = result_sliding.found_y_global - y
    print(f"\n  [위치 차이]")
    print(f"    X 이동: {dx:+d} px")
    print(f"    Y 이동: {dy:+d} px")
    
    # 9. 결과 시각화
    result_img = show_comparison_result(
        template_img, test_img, roi, 
        score_fixed, result_sliding, expansion
    )
    
    cv2.namedWindow("Result", cv2.WINDOW_NORMAL)
    cv2.imshow("Result", result_img)
    print("\n결과 창을 확인하세요. 아무 키나 누르면 종료합니다...")
    cv2.waitKey(0)
    cv2.destroyAllWindows()
    
    # 10. 결과 저장 여부
    save = input("\n결과 이미지 저장? (y/n): ").lower()
    if save == 'y':
        save_path = os.path.join(IMAGE_DIR, "sliding_test_result.jpg")
        cv2.imencode('.jpg', result_img)[1].tofile(save_path)
        print(f"저장됨: {save_path}")


def run_batch_test():
    """여러 이미지 자동 테스트"""
    
    print("\n" + "=" * 60)
    print("       배치 테스트 (여러 이미지 자동 비교)")
    print("=" * 60)
    
    images = list_images(30)
    
    # 템플릿 선택
    print("\n최근 이미지 목록:")
    for i, img in enumerate(images[:10]):
        print(f"  [{i:2d}] {img}")
    
    try:
        idx = int(input("\n템플릿 이미지 번호: "))
        template_path = os.path.join(IMAGE_DIR, images[idx])
    except (ValueError, IndexError):
        return
    
    template_img = load_image(template_path)
    if template_img is None:
        return
    
    # ROI 선택
    selector = ROISelector("Template - ROI 선택", template_img)
    roi = selector.select()
    if roi is None:
        return
    
    x, y, w, h = roi
    template_gray = cv2.cvtColor(template_img, cv2.COLOR_BGR2GRAY)
    pattern = template_gray[y:y+h, x:x+w]
    
    # 테스트할 이미지 개수
    try:
        count = int(input("테스트할 이미지 개수: ") or "5")
    except ValueError:
        count = 5
    
    expansion = 30
    
    print(f"\n{'이미지':<40} {'고정위치':>10} {'슬라이딩':>10} {'위치차이':>15}")
    print("-" * 80)
    
    for i, img_name in enumerate(images[1:count+1]):
        test_path = os.path.join(IMAGE_DIR, img_name)
        test_img = load_image(test_path)
        if test_img is None:
            continue
        
        test_gray = cv2.cvtColor(test_img, cv2.COLOR_BGR2GRAY)
        
        # 고정 위치
        try:
            test_roi = test_gray[y:y+h, x:x+w]
            res = cv2.matchTemplate(test_roi, pattern, cv2.TM_CCOEFF_NORMED)
            score_fixed = float(res[0, 0])
        except:
            score_fixed = 0.0
        
        # 슬라이딩
        result = sliding_window_match_with_expansion(
            test_gray, pattern, (x, y), expansion
        )
        
        dx = result.found_x_global - x
        dy = result.found_y_global - y
        
        print(f"{img_name:<40} {score_fixed:>10.4f} {result.score:>10.4f} ({dx:+4d}, {dy:+4d})")
    
    print("-" * 80)
    input("\nEnter를 눌러 계속...")


def main():
    while True:
        print("\n" + "=" * 60)
        print("       슬라이딩 윈도우 테스트 메뉴")
        print("=" * 60)
        print("  1. 인터랙티브 테스트 (이미지 2장 비교)")
        print("  2. 배치 테스트 (여러 이미지 자동 비교)")
        print("  3. 종료")
        print("-" * 60)
        
        choice = input("선택: ")
        
        if choice == '1':
            run_interactive_test()
        elif choice == '2':
            run_batch_test()
        elif choice == '3':
            break
        else:
            print("잘못된 선택")


if __name__ == "__main__":
    main()
