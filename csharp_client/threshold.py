import cv2
import numpy as np
from matplotlib import pyplot as plt

img = cv2.imread("./csharp_client/hanger_data/ddd.jpg", 0) # -1 : 원본, 0 : 흑백, 1: 컬러

img = cv2.resize(img, (1080, 720))

# ==============================================================================================================
# 기본 이진화 - 환경 변화 (조명 차이)의 영향을 많이 받기 때문에 실무에서의 사용에는 한계가 있다.
ret, thresh1 = cv2.threshold(img,127,255, cv2.THRESH_BINARY)        # 임계값보다 높으면 흰색(255), 낮으면 검은색(0)
ret, thresh2 = cv2.threshold(img,127,255, cv2.THRESH_BINARY_INV)    # 위의 결과를 반대로 처리 높으면 검(0), 낮으면 흰(255)
ret, thresh3 = cv2.threshold(img,127,255, cv2.THRESH_TRUNC)         # 임계값보다 높은 값은 모두 임계값으로 잘라냄
ret, thresh4 = cv2.threshold(img,127,255, cv2.THRESH_TOZERO)        # 임계값보다 낮은 값은 검은색으로 두고 나머지는 그대로. (배경제거용)
ret, thresh5 = cv2.threshold(img,127,255, cv2.THRESH_TOZERO_INV)    # 위 결과 반대로

titles = ['Original','BINARY','BINARY_INV','TRUNC','TOZERO','TOZERO_INV']
images = [img,thresh1,thresh2,thresh3,thresh4,thresh5]

# for i in range(6):
# 	plt.subplot(2,3,i+1),plt.imshow(images[i],'gray')
# 	plt.title(titles[i])
# 	plt.xticks([]),plt.yticks([])
# 	cv2.imshow(titles[i], images[i])
	
cv2.waitKey(0)
cv2.destroyAllWindows()
# ==============================================================================================================
	

# ==============================================================================================================
# adaptive 이진화
ret, th1 = cv2.threshold(img, 127, 255, cv2.THRESH_BINARY)

th2 = cv2.adaptiveThreshold(img, 255, cv2.ADAPTIVE_THRESH_MEAN_C, cv2.THRESH_BINARY,15,2)
th3 = cv2.adaptiveThreshold(img, 255, cv2.ADAPTIVE_THRESH_GAUSSIAN_C, cv2.THRESH_BINARY,15,2)

titles = ['Original', 'Global', 'Mean', 'Gaussian']

images = [img,th1,th2,th3]

# for i in range(4):
# 	plt.title(titles[i])
# 	plt.xticks([]), plt.yticks([])
# ==============================================================================================================


# ==============================================================================================================
ret1, th1 = cv2.threshold(img, 127, 255, cv2.THRESH_BINARY)
ret2, th2, = cv2.threshold(img, 0, 255, cv2.THRESH_BINARY + cv2.THRESH_OTSU)

blur = cv2.GaussianBlur(img, (5,5), 0)

ret3, th3 = cv2.threshold(img, 0, 255, cv2.THRESH_BINARY + cv2.THRESH_OTSU)

images = [img, 0, th1, img, 0, th2, blur, 0, th3]

titles = ['Original Noisy Image','Histogram','Global Thresholding (v=127)', 'Original Noisy Image','Histogram',"Otsu's Thresholding", 'Gaussian filtered Image','Histogram',"Otsu's Thresholding"]

for i in range(3):
	plt.subplot(3,3,i*3+1),plt.imshow(images[i*3],'gray')
	plt.title(titles[i*3]), plt.xticks([]), plt.yticks([])
	plt.subplot(3,3,i*3+2),plt.hist(images[i*3].ravel(),256)
	plt.title(titles[i*3+1]), plt.xticks([]), plt.yticks([])
	plt.subplot(3,3,i*3+3),plt.imshow(images[i*3+2],'gray')
	plt.title(titles[i*3+2]), plt.xticks([]), plt.yticks([])
# ==============================================================================================================

plt.show()