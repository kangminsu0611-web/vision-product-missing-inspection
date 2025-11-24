import cv2
import numpy as np

def preprocess_for_matching(image):
    """
    패턴 매칭의 정확도를 높이기 위한
    가장 일반적인 전처리 파이프라인 예시
    """
    
    # 1. 그레이스케일로 변환
    gray = cv2.cvtColor(image, cv2.COLOR_BGR2GRAY)
    
    # 2. (선택) 노이즈 제거를 위해 살짝 블러 처리
    blurred = cv2.GaussianBlur(gray, (3, 3), 0)
    
    # 3. (선택) 조명 불균형 개선 (CLAHE)
    clahe = cv2.createCLAHE(clipLimit=2.0, tileGridSize=(8, 8))
    enhanced = clahe.apply(blurred)
    
    # 4. 자동으로 최적의 임계값을 찾아 이진화 (Otsu)
    ret, binary = cv2.threshold(enhanced, 0, 255, cv2.THRESH_BINARY + cv2.THRESH_OTSU)
    
    # 5. (선택) 이진화 후 남은 작은 노이즈 점들 제거 (Opening)
    kernel = np.ones((3, 3), np.uint8)
    final_image = cv2.morphologyEx(binary, cv2.MORPH_OPEN, kernel)
    
    return final_image

path = "./csharp_client/hanger_data/ddd.jpg"
image = cv2.imread(path)

image = cv2.resize(image, (820, 540))

image = preprocess_for_matching(image=image)

cv2.imshow('image', image)

cv2.waitKey(0)
cv2.destroyAllWindows()