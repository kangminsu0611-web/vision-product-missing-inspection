import sys
import cv2

flags = [i for i in dir(cv2) if i.startswith('COLOR_')]
print(flags)

image = cv2.imread("csharp_client/hanger_data/ddd.jpg")
image = cv2.resize(image, (1080, 720))

if image is None:
    print("이미지를 불러올 수 없습니다. 경로를 확인하세요.")
    sys.exit()

cv2.imshow("Original Image", image)

for flag in flags:
    print(flag)
    cv2_flag = getattr(cv2, flag)

    try:
        converted_image = cv2.cvtColor(image, cv2_flag)
        cv2.imshow(flag, converted_image)
    except cv2.error as e:
        print(f"'{flag}' 변환 실패: {e}")

cv2.waitKey(0)
cv2.destroyAllWindows()