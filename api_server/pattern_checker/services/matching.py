import cv2
import numpy as np

from schemas import ROISetting

# /inspect에서 사용중
def search_template_in_roi(template: np.ndarray, search_area: np.ndarray) -> tuple[float, tuple[int, int, int, int]]:
    """검색 영역 내에서 템플릿을 찾고 최적 매칭 위치와 점수 반환"""
    """
    Args:
        template: 찾을 템플릿 이미지 (작은 ROI)
        search_area: 검색할 영역 (큰 ROI)
    
    Returns:
        (score, (x, y, width, height)): 매칭 점수와 찾은 위치
    """
    try:
        # 템플릿이 검색 영역보다 크면 검색 불가
        if template.shape[0] > search_area.shape[0] or template.shape[1] > search_area.shape[1]:
            return (0.0, (0, 0, 0, 0))
        
        # 여러 매칭 방법 시도
        methods = [cv2.TM_CCOEFF_NORMED, cv2.TM_CCORR_NORMED, cv2.TM_SQDIFF_NORMED]
        best_score = 0.0
        best_location = None
        
        for method in methods:
            res = cv2.matchTemplate(search_area, template, method)
            min_val, max_val, min_loc, max_loc = cv2.minMaxLoc(res)
            
            if method == cv2.TM_SQDIFF_NORMED:
                # SQDIFF는 낮을수록 좋음
                score = 1.0 - float(min_val)
                location = min_loc
            else:
                # CCOEFF, CCORR는 높을수록 좋음
                score = float(max_val)
                location = max_loc
            
            if score > best_score:
                best_score = score
                best_location = location
        
        if best_location is None:
            return (0.0, (0, 0, 0, 0))
        
        # 찾은 위치의 바운딩 박스 반환
        found_x, found_y = best_location
        found_w, found_h = template.shape[1], template.shape[0]
        
        return (best_score, (found_x, found_y, found_w, found_h))
        
    except Exception as e:
        print(f"템플릿 검색 오류: {e}")
        return (0.0, (0, 0, 0, 0))

# /inspect에서 사용중
def similarity_template_matching(template: np.ndarray, test_roi: np.ndarray) -> float:
    """템플릿 매칭 유사도 계산 (고정 위치 비교)"""
    try:
        # 크기 정규화
        if template.shape[0] > test_roi.shape[0] or template.shape[1] > test_roi.shape[1]:
            scale = min(test_roi.shape[0] / template.shape[0], test_roi.shape[1] / template.shape[1])
            new_w = max(1, int(template.shape[1] * scale))
            new_h = max(1, int(template.shape[0] * scale))
            template = cv2.resize(template, (new_w, new_h))
        
        # 여러 매칭 방법 시도
        methods = [cv2.TM_CCOEFF_NORMED, cv2.TM_CCORR_NORMED, cv2.TM_SQDIFF_NORMED]
        scores = []
        
        for method in methods:
            res = cv2.matchTemplate(test_roi, template, method)
            if method == cv2.TM_SQDIFF_NORMED:
                score = 1.0 - float(cv2.minMaxLoc(res)[0])
            else:
                score = float(cv2.minMaxLoc(res)[1])
            scores.append(max(0.0, score))
        
        return float(np.mean(scores))
        
    except Exception as e:
        print(f"템플릿 매칭 오류: {e}")
        return 0.0

# /inspect에서 사용중
def _determine_result(score: float, roi_setting: ROISetting) -> str:
    """검사 판정 로직"""
    if roi_setting.ok_min is not None or roi_setting.ok_max is not None:
        lower = roi_setting.ok_min if roi_setting.ok_min is not None else (roi_setting.threshold if roi_setting.threshold is not None else 0.0)
        upper = roi_setting.ok_max if roi_setting.ok_max is not None else 1.0
        return 'OK' if (lower <= score <= upper) else 'NG'
    else:
        th = roi_setting.threshold if roi_setting.threshold is not None else 0.8
        return 'OK' if score >= th else 'NG'