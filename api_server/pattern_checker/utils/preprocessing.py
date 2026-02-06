import cv2
import numpy as np

def preprocess_image(img: np.ndarray) -> np.ndarray:
    """이미지 전처리 (EX 파일의 _preprocess_image 로직) - 전처리 강화 버전"""
    try:
        # 타입 확인 및 변환
        if img.dtype != np.uint8:
            img = img.astype(np.uint8)
        
        # 1. 노이즈 제거 강화
        # 양방향 필터: 엣지는 유지하면서 노이즈만 제거 (작은 이미지에서만 사용)
        if img.shape[0] * img.shape[1] < 1000000:  # 1000x1000 이하
            blurred = cv2.bilateralFilter(img, 5, 50, 50)
        else:
            # 큰 이미지는 가우시안 블러만 사용 (속도 고려)
            blurred = cv2.GaussianBlur(img, (3, 3), 0)
        
        # 추가 가우시안 블러로 노이즈 완전 제거
        blurred = cv2.GaussianBlur(blurred, (3, 3), 0)
        
        # 2. CLAHE 강화 (더 적응적인 파라미터)
        mean_val = np.mean(blurred)
        if mean_val < 80:  # 매우 어두운 이미지
            clahe = cv2.createCLAHE(clipLimit=4.0, tileGridSize=(8, 8))
        elif mean_val > 200:  # 매우 밝은 이미지
            clahe = cv2.createCLAHE(clipLimit=2.0, tileGridSize=(8, 8))
        else:  # 일반적인 이미지
            clahe = cv2.createCLAHE(clipLimit=3.0, tileGridSize=(8, 8))
        
        enhanced = clahe.apply(blurred)
        
        # 3. 대비 향상 강화 (더 정밀한 적응적 처리)
        mean_val = np.mean(enhanced)
        std_val = np.std(enhanced)
        
        if mean_val < 100:  # 어두운 이미지
            # 대비가 낮으면 더 강하게 향상
            if std_val < 30:
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.4, beta=25)
            else:
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.3, beta=20)
        elif mean_val > 180:  # 밝은 이미지
            # 대비가 낮으면 더 강하게 향상
            if std_val < 30:
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.15, beta=8)
            else:
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.1, beta=5)
        else:  # 일반적인 이미지
            # 대비가 낮으면 더 강하게 향상
            if std_val < 25:
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.25, beta=15)
            else:
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.2, beta=10)
        
        # 4. 샤프닝 강화 (더 부드러운 엣지 강화)
        kernel = np.array([[-1, -1, -1], [-1, 9, -1], [-1, -1, -1]])
        sharpened = cv2.filter2D(enhanced, -1, kernel)
        # 가중치 조정: 더 자연스러운 샤프닝
        enhanced = cv2.addWeighted(enhanced, 0.75, sharpened, 0.25, 0)
        
        # 5. 히스토그램 스트레칭 강화 (더 정밀한 정규화)
        # 최소/최대값을 1%씩 제외하여 이상치 제거
        p1, p99 = np.percentile(enhanced, [1, 99])
        if p99 > p1:
            enhanced = np.clip(enhanced, p1, p99)
            enhanced = cv2.normalize(enhanced, None, 0, 255, cv2.NORM_MINMAX)
        else:
            enhanced = cv2.normalize(enhanced, None, 0, 255, cv2.NORM_MINMAX)
        
        return enhanced.astype(np.uint8)
    except Exception as e:
        print(f"전처리 오류: {e}")
        return img