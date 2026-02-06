import cv2
import numpy as np
from dataclasses import dataclass
from typing import Tuple, Optional, List, Dict

@dataclass
class AlignmentResult:
    """위치보정 결과 데이터 클래스"""
    success: bool
    dx: float = 0.0           # X 이동량
    dy: float = 0.0           # Y 이동량
    rotation_deg: float = 0.0 # 회전 각도
    confidence: float = 0.0   # 매칭 신뢰도 (매칭된 특징점 수 기반)
    matrix: Optional[List[List[float]]] = None # 2x3 변환 행렬 (Affine)
    matched_points: Optional[List[Tuple[float, float]]] = None

def find_alignment_orb(
    test_img: np.ndarray, 
    template_img: np.ndarray,
    offset_x: int = 0,  # [NEW] 템플릿이 원래 있던 Master 이미지상의 X 좌표
    offset_y: int = 0,  # [NEW] 템플릿이 원래 있던 Master 이미지상의 Y 좌표
    min_match_count: int = 10
) -> AlignmentResult:
    """
    [핵심 1] ORB 특징점 매칭을 이용한 1점 기준 위치+회전 보정
    - 템플릿 이미지가 회전되어 있어도 찾아냅니다.
    """
    try:
        # 1. ORB 검출기 생성 (속도와 정확도 균형)
        orb = cv2.ORB_create(nfeatures=1000)

        # 2. 특징점(Keypoints)과 기술자(Descriptors) 검출
        kp1, des1 = orb.detectAndCompute(template_img, None) # 템플릿
        kp2, des2 = orb.detectAndCompute(test_img, None)     # 테스트 이미지

        if des1 is None or des2 is None:
            return AlignmentResult(False)

        # 3. 매칭기 생성 (Hamming 거리 사용)
        bf = cv2.BFMatcher(cv2.NORM_HAMMING, crossCheck=True)
        matches = bf.match(des1, des2)

        # 4. 좋은 매칭점 정렬 (거리가 가까운 순)
        matches = sorted(matches, key=lambda x: x.distance)
        
        # 상위 15% 또는 최소 개수만큼만 사용 (노이즈 제거)
        good_matches = matches[:max(min_match_count, int(len(matches) * 0.15))]

        if len(good_matches) < min_match_count:
            # print(f"매칭점 부족: {len(good_matches)}/{min_match_count}")
            return AlignmentResult(False)

        # 5. 좌표 추출
        src_pts = np.float32([kp1[m.queryIdx].pt for m in good_matches]).reshape(-1, 1, 2)
        src_pts[:, 0, 0] += offset_x # X 좌표 보정
        src_pts[:, 0, 1] += offset_y # Y 좌표 보정

        dst_pts = np.float32([kp2[m.trainIdx].pt for m in good_matches]).reshape(-1, 1, 2)

        # 6. 변환 행렬(Affine) 계산
        # estimateAffinePartial2D: '이동 + 회전 + 스케일'만 고려 (기울어짐/Shear 제외 -> 더 안정적)
        M, inliers = cv2.estimateAffinePartial2D(src_pts, dst_pts)

        if M is None:
            return AlignmentResult(False)

        # 7. 결과 파싱 (dx, dy, angle 추출)
        # M = [[cos, -sin, tx], [sin, cos, ty]] * scale
        tx = M[0, 2]
        ty = M[1, 2]
        
        # 회전각 추출 (arctan2 사용)
        rotation_rad = np.arctan2(M[1, 0], M[0, 0])
        rotation_deg = np.degrees(rotation_rad)

        # 신뢰도: 전체 매칭 시도 대비 인라이어(유효 매칭) 비율
        confidence = 0.0
        if inliers is not None:
            # inliers는 (N,1) 혹은 (N,) 형태일 수 있으므로 안전하게 처리
            inlier_count = int(np.count_nonzero(inliers))
            confidence = float(inlier_count) / float(len(good_matches)) if len(good_matches) > 0 else 0.0

        points_list = []
        if dst_pts is not None:
            points_list = [(float(pt[0]), float(pt[1])) for pt in dst_pts.reshape(-1, 2)]

        print(f"[위치보정 코어에서 반환값 점검] 2.{tx}, 3.{ty}, 4.{rotation_deg}, 5.{confidence}, 6.{M}, 7.{points_list}")
        return AlignmentResult(
            success=True,
            dx=tx,
            dy=ty,
            rotation_deg=rotation_deg,
            confidence=confidence,
            matrix=M.tolist() if M is not None else None,
            matched_points=points_list
        )

    except Exception as e:
        print(f"Alignment Error: {e}")
        return AlignmentResult(False)


def crop_rotated_roi(
    image: np.ndarray, 
    x: int, y: int, w: int, h: int, 
    align_res: AlignmentResult
) -> Optional[np.ndarray]:
    """
    [핵심 2] 위치 보정 결과를 반영하여 ROI를 '회전해서' 잘라내는 함수
    - 좌표값 수정(Coordinate Transform) 방식 적용
    """
    try:
        # 1. 보정값이 없으면 원본 그대로 Crop
        if not align_res.success or align_res.matrix is None:
            # 안전장치: 이미지 범위 체크
            y2 = min(y+h, image.shape[0])
            x2 = min(x+w, image.shape[1])
            return image[y:y2, x:x2]

        # 2. ROI의 중심점(Center) 계산 (원본 기준)
        cx = x + w / 2.0
        cy = y + h / 2.0
        
        # 3. 보정 행렬 적용: ROI 중심점이 어디로 이동했는지 계산
        # Transform Matrix M을 [cx, cy, 1]에 곱함
        # [new_x]   [a  b  tx] [cx]
        # [new_y] = [c  d  ty] [cy]
        #                          [1 ]
        
        # 기준점이 움직인 만큼 ROI 중심도 같이 움직여야 함
        # 주의: 템플릿 매칭 때 구한 M은 "템플릿 -> 현재이미지" 변환 행렬임.
        # 따라서 템플릿 기준이었던 ROI 좌표를 M으로 변환하면 현재 위치가 나옴.
        
        pts = np.array([[[cx, cy]]], dtype=np.float32)
        # ensure matrix is float32 for cv2.transform
        M = align_res.matrix.astype(np.float32)
        transformed_pts = cv2.transform(pts, M)
        new_cx = float(transformed_pts[0][0][0])
        new_cy = float(transformed_pts[0][0][1])

        # 4. 회전된 사각형(Rotated Rect) 정보 생성
        angle = float(align_res.rotation_deg)

        # 5. 보다 안전한 방법으로 주변을 충분히 잘라낸 다음 로컬 좌표계에서 회전하여 크롭
        w_i = int(max(1, round(w)))
        h_i = int(max(1, round(h)))

        # ROI 주변을 충분히 포함하도록 마진을 줌 (대각선의 절반 정도)
        margin = int(max(w_i, h_i) * 0.75) + 10

        # 원본 이미지에서 윈도우 좌표 계산
        x1 = int(np.floor(new_cx)) - margin
        y1 = int(np.floor(new_cy)) - margin
        x2 = int(np.ceil(new_cx)) + margin
        y2 = int(np.ceil(new_cy)) + margin

        # 패딩이 필요한 경우 안전하게 처리 (이미지 경계 바깥이면 패딩 추가)
        pad_left = max(0, -x1)
        pad_top = max(0, -y1)
        pad_right = max(0, x2 - image.shape[1])
        pad_bottom = max(0, y2 - image.shape[0])

        if any([pad_left, pad_top, pad_right, pad_bottom]):
            image_padded = cv2.copyMakeBorder(
                image,
                pad_top, pad_bottom, pad_left, pad_right,
                borderType=cv2.BORDER_CONSTANT,
                value=0
            )
            x1 += pad_left
            x2 += pad_left
            y1 += pad_top
            y2 += pad_top
            new_cx += pad_left
            new_cy += pad_top
        else:
            image_padded = image

        # 잘라낼 윈도우 추출
        win = image_padded[y1:y2, x1:x2].copy()

        # 로컬 중심 좌표
        local_cx = new_cx - x1
        local_cy = new_cy - y1

        # 회전 행렬을 로컬 좌표계로 계산
        rot_mat = cv2.getRotationMatrix2D((local_cx, local_cy), angle, 1.0)

        # 목표 이미지 중심으로 이동
        rot_mat[0, 2] += (w_i / 2.0) - local_cx
        rot_mat[1, 2] += (h_i / 2.0) - local_cy

        # 실제 워핑 수행
        cropped_roi = cv2.warpAffine(win, rot_mat, (w_i, h_i), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)

        return cropped_roi

    except Exception as e:
        print(f"Crop Error: {e}")
        return None