''' 이미지 전처리 로직 구현테스트 중 '''

import cv2

path = "./csharp_client/hanger_data/ddd.jpg"

image = cv2.imread(path)

image = cv2.resize(image, (820, 540))


if image is None:
    print("이미지를 불러올 수 없습니다. 경로를 확인하세요.")
else:
    cv2.imshow("image", image)

    # 흑백 이미지로 변환 (회색조)
    gray_image = cv2.cvtColor(image, cv2.COLOR_BGR2GRAY)
    cv2.imshow("gray_scale", gray_image)

###   가우시안 블러
###   (이미지, 커널사이즈, x축 표준편차) 의 인자값을 받고,
###   커널 사이즈는 (가로, 세로) 형태로 전달하며 반드시 홀수값 형태의 튜플이어야 함. (짝수 사용 불가)
###   x축 표준편차는 블러의 모양을 결정하는 값. 0으로 설정 시 자동으로 계산해줌
    blur_image = cv2.GaussianBlur(gray_image, (11,11), 0)
    cv2.imshow("blur_image", blur_image)

###   이진화
###   (이미지, 임계값, maxval 픽셀값, 타입)
###   임계값을 기준으로 그 값보다 큰 픽셀에 maxval의 값을 부여한다.
###   THRESH_BINARY는 임계값보다 크면 maxval, 작으면 0으로 바꾸고 INV는 그 반대이다.
###   ret값은 실제 적용된 임계값을 저장하는 변수. 추후 Otsu 이진화같은 자동임계값 결정 알고리즘 사용 시 유용
    ret, binary_image = cv2.threshold(blur_image, 127, 255, cv2.THRESH_BINARY)
    cv2.imshow("Binary Image", binary_image)

    hsv_image = cv2.cvtColor(image, cv2.COLOR_BGR2HSV)
    cv2.imshow("hsv_image", hsv_image)

    #binary_image2 = cv2.adaptiveThreshold()

    cv2.waitKey(0)
    cv2.destroyAllWindows()