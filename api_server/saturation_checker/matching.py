from schemas import ROIResult, ROISetting
from typing import Optional
import numpy as np
import cv2


def sanitize(value):
    """[중요] NumPy 데이터를 순수 Python float로 변환 (에러 방지용)"""
    try:
        if hasattr(value, 'item'):
            return float(value.item())
        return float(value)
    except:
        return 0.0

def run_saturation_inspection(image_bgr: np.ndarray, roi: ROISetting) -> Optional[ROIResult]:
    try:
        # [Step 1] 좌표 변환
        # 안전하게 정수로 변환하여 소수점 문제 원천 봉쇄
        x = int(sanitize(roi.x))
        y = int(sanitize(roi.y))
        width = int(sanitize(roi.width))
        height = int(sanitize(roi.height))
        
        # 경계 체크: 좌표가 이미지 밖인지 확인
        if x < 0 or y < 0 or x + width > image_bgr.shape[1] or y + height > image_bgr.shape[0]:
            return None
            
        # [Step 2] 이미지 자르기 (ROI Slicing)
        patch = image_bgr[y:y+height, x:x+width]
        
        # 잘라낸 게 없으면(좌표 오류 등) 중단
        if patch is None or patch.size == 0:
            return None

        # [Step 3] 핵심: 색상(채도) 추출
        # BGR 이미지를 HSV로 변환
        hsv = cv2.cvtColor(patch, cv2.COLOR_BGR2HSV)
        
        # H, S, V 채널 중 S(채도)만 뽑아냄
        # S값이 높을수록 "색깔이 진하다(유채색)"는 뜻
        h, s, v = cv2.split(hsv)
        # [Step 4] 수치화 (평균 계산)
        # S채널의 평균값을 구함 -> 이것이 우리의 '판정 점수'가 됨
        raw_sat = np.mean(s)
        print("[채도 체크] raw_sat : ", raw_sat)
        mean_sat = sanitize(raw_sat) # float 변환으로 안전하게
        print("[채도 체크] mean_sat : ", mean_sat)
        print("[채도 체크] mean_sat=round(mean_sat, 2) : ", round(mean_sat, 2))

        # [Step 5] 판정 (Thresholding)
        # 기준값(sat_threshold)보다 높으면 제품 감지(OK)
        sat_min = roi.sat_min
        sat_max = roi.sat_max
        result = 'OK' if (sat_min <= mean_sat <= sat_max) else 'NG'
        msg = f"No Message"
        
        # if mean_sat > roi.sat_threshold:
        #     result = "OK"
        #     msg = f"Color Detected (Sat: {mean_sat:.1f})"
        # else:
        #     result = "NG"
        #     msg = f"Low Saturation (Sat: {mean_sat:.1f})"

        # 결과 포장해서 반환
        return ROIResult(
            roi_id=roi.roi_id,
            name=roi.name,
            result=result,
            mean_sat=round(mean_sat, 2), # 소수점 2자리로 깔끔하게
            message=msg,
            position={"x": x, "y": y, "width": width, "height": height}
        )

    except Exception as e:
        print(f"[matching.py] 검사 로직 에러 발생 : {e}")
        return None
