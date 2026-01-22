"""
특징점 기반 패턴 매칭 모듈

회전, 이동, 스케일 변동을 모두 처리하는 특징점 기반 매칭
- ORB/SIFT 특징점 추출
- RANSAC으로 호모그래피 추정
- 2차 템플릿 검증 (선택적)
"""

import cv2
import numpy as np
from typing import Tuple, Optional, List
from dataclasses import dataclass


@dataclass
class FeatureMatchingResult:
    """특징점 기반 매칭 결과"""
    # 기본 정보 (기본값 없음)
    score: float                    # 매칭 신뢰도 (0.0 ~ 1.0)
    found_x: int                    # 찾은 위치 X (검색 영역 기준)
    found_y: int                    # 찾은 위치 Y (검색 영역 기준)
    found_x_global: int             # 찾은 위치 X (전체 이미지 기준)
    found_y_global: int             # 찾은 위치 Y (전체 이미지 기준)
    
    # 회전/변환 정보 (기본값 없음)
    found_angle_deg: float          # 회전 각도 (도)
    found_angle: float              # 회전 각도 (라디안)
    scale: float                    # 스케일 비율
    
    # 매칭 품질 정보 (기본값 없음)
    match_count: int               # 매칭된 특징점 수
    inlier_count: int               # RANSAC inlier 수
    inlier_ratio: float             # Inlier 비율 (0.0 ~ 1.0)
    
    # 패턴 크기 정보 (기본값 있음)
    pattern_width: int = 0
    pattern_height: int = 0
    
    # 선택적 필드 (기본값 있음) - 기본값이 있는 필드는 뒤에 배치
    transformation_matrix: Optional[np.ndarray] = None  # 변환 행렬 (3x3 Homography)
    transformed_polygon: Optional[np.ndarray] = None  # 변환된 폴리곤 좌표
    template_verification_score: Optional[float] = None  # 2차 검증 점수


def extract_features(
    image: np.ndarray,
    mask: Optional[np.ndarray] = None,
    detector_type: str = "ORB"
) -> Tuple[List[cv2.KeyPoint], Optional[np.ndarray]]:
    """
    이미지에서 특징점 추출
    
    Args:
        image: 입력 이미지 (그레이스케일)
        mask: 마스크 (폴리곤 영역만 추출)
        detector_type: "ORB" or "SIFT"
    
    Returns:
        (keypoints, descriptors): 특징점과 디스크립터
    """
    if detector_type == "ORB":
        detector = cv2.ORB_create(
            nfeatures=2000,      # 최대 특징점 수 증가 (회전 대응)
            scaleFactor=1.2,     # 스케일 피라미드 계수
            nlevels=8,           # 피라미드 레벨 수
            edgeThreshold=15,    # 엣지 임계값 완화 (더 많은 특징점)
            firstLevel=0,        # 첫 레벨
            WTA_K=2,            # WTA_K
            scoreType=cv2.ORB_HARRIS_SCORE,
            patchSize=31         # 패치 크기
        )
    elif detector_type == "SIFT":
        detector = cv2.SIFT_create(
            nfeatures=2000,      # 최대 특징점 수 증가
            nOctaveLayers=3,     # 옥타브 레이어 수
            contrastThreshold=0.03,  # 대비 임계값 완화 (더 많은 특징점)
            edgeThreshold=15,    # 엣지 임계값 완화
            sigma=1.6           # 가우시안 시그마
        )
    else:
        raise ValueError(f"Unknown detector type: {detector_type}")
    
    keypoints, descriptors = detector.detectAndCompute(image, mask)
    return keypoints, descriptors


def match_features(
    desc1: np.ndarray,
    desc2: np.ndarray,
    detector_type: str = "ORB"
) -> List[cv2.DMatch]:
    """
    특징점 매칭
    
    Args:
        desc1: 템플릿 디스크립터
        desc2: 검색 이미지 디스크립터
        detector_type: "ORB" or "SIFT"
    
    Returns:
        matches: 매칭된 특징점 리스트 (Lowe's ratio test 적용)
    """
    if detector_type == "ORB":
        # ORB는 Hamming distance 사용
        matcher = cv2.BFMatcher(cv2.NORM_HAMMING, crossCheck=False)
        # KNN 매칭 (k=2)
        matches = matcher.knnMatch(desc1, desc2, k=2)
        # Lowe's ratio test 적용 (회전 대응을 위해 완화)
        good_matches = []
        for match_pair in matches:
            if len(match_pair) == 2:
                m, n = match_pair
                # ratio threshold 완화: 0.75 -> 0.8 (회전된 이미지에서 더 많은 매칭 허용)
                if m.distance < 0.8 * n.distance:
                    good_matches.append(m)
            elif len(match_pair) == 1:
                # k=2일 때 두 번째 매칭이 없는 경우도 포함
                good_matches.append(match_pair[0])
        return good_matches
    else:  # SIFT
        # SIFT는 L2 distance 사용
        matcher = cv2.BFMatcher(cv2.NORM_L2, crossCheck=False)
        matches = matcher.knnMatch(desc1, desc2, k=2)
        good_matches = []
        for match_pair in matches:
            if len(match_pair) == 2:
                m, n = match_pair
                # ratio threshold 완화: 0.75 -> 0.8
                if m.distance < 0.8 * n.distance:
                    good_matches.append(m)
            elif len(match_pair) == 1:
                good_matches.append(match_pair[0])
        return good_matches


def estimate_transformation(
    template_keypoints: List[cv2.KeyPoint],
    search_keypoints: List[cv2.KeyPoint],
    matches: List[cv2.DMatch],
    ransac_threshold: float = 5.0
) -> Tuple[Optional[np.ndarray], np.ndarray, int]:
    """
    RANSAC으로 호모그래피 추정
    
    Args:
        template_keypoints: 템플릿 특징점
        search_keypoints: 검색 이미지 특징점
        matches: 매칭된 특징점
        ransac_threshold: RANSAC 임계값 (픽셀)
    
    Returns:
        (transformation_matrix, inliers_mask, inlier_count):
        - transformation_matrix: 3x3 호모그래피 행렬 (None if 실패)
        - inliers_mask: Inlier 마스크
        - inlier_count: Inlier 개수
    """
    if len(matches) < 4:
        return None, np.array([]), 0
    
    # 매칭된 특징점 좌표 추출
    template_pts = np.float32([template_keypoints[m.queryIdx].pt for m in matches]).reshape(-1, 1, 2)
    search_pts = np.float32([search_keypoints[m.trainIdx].pt for m in matches]).reshape(-1, 1, 2)
    
    # RANSAC으로 호모그래피 추정 (회전 대응을 위해 파라미터 조정)
    transformation_matrix, inliers_mask = cv2.findHomography(
        template_pts,
        search_pts,
        method=cv2.RANSAC,
        ransacReprojThreshold=ransac_threshold,
        confidence=0.95,  # 0.99 -> 0.95 (더 빠르고 관대하게)
        maxIters=3000    # 2000 -> 3000 (더 많은 반복)
    )
    
    if transformation_matrix is None:
        return None, np.array([]), 0
    
    inlier_count = int(np.sum(inliers_mask))
    return transformation_matrix, inliers_mask, inlier_count


def extract_transform_params(homography: np.ndarray) -> Tuple[float, float, float, float, float]:
    """
    호모그래피 행렬에서 회전 각도, 스케일, 이동 추출
    
    Args:
        homography: 3x3 호모그래피 행렬
    
    Returns:
        (angle_deg, scale_x, scale_y, tx, ty):
        - angle_deg: 회전 각도 (도)
        - scale_x: X축 스케일
        scale_y: Y축 스케일
        - tx: X축 이동
        - ty: Y축 이동
    """
    # 호모그래피에서 Affine 변환 파라미터 추출
    a = homography[0, 0]
    b = homography[0, 1]
    c = homography[1, 0]
    d = homography[1, 1]
    tx = homography[0, 2]
    ty = homography[1, 2]
    
    # 회전 각도 계산
    angle_rad = np.arctan2(b, a)
    angle_deg = np.degrees(angle_rad)
    
    # 스케일 계산
    scale_x = np.sqrt(a * a + b * b)
    scale_y = np.sqrt(c * c + d * d)
    
    return angle_deg, scale_x, scale_y, tx, ty


def template_verification(
    search_image: np.ndarray,
    template_image: np.ndarray,
    template_mask: np.ndarray,
    transformation_matrix: np.ndarray,
    method: str = "TM_CCORR_NORMED"
) -> float:
    """
    2차 템플릿 검증
    
    변환 행렬을 사용하여 검색 이미지를 템플릿 좌표로 변환 후 템플릿 매칭
    
    Args:
        search_image: 검색 영역 이미지
        template_image: 템플릿 패턴 이미지
        template_mask: 템플릿 마스크
        transformation_matrix: 변환 행렬 (3x3)
        method: 검증 방법 ("TM_CCORR_NORMED" or "SSIM")
    
    Returns:
        verification_score: 검증 점수 (0.0 ~ 1.0)
    """
    h_template, w_template = template_image.shape[:2]
    
    # 검색 이미지를 템플릿 좌표로 변환 (역변환)
    try:
        inverse_matrix = np.linalg.inv(transformation_matrix)
    except np.linalg.LinAlgError:
        return 0.0
    
    warped_search = cv2.warpPerspective(
        search_image,
        inverse_matrix,
        (w_template, h_template),
        flags=cv2.INTER_LINEAR,
        borderMode=cv2.BORDER_CONSTANT,
        borderValue=0
    )
    
    if method == "TM_CCORR_NORMED":
        # 마스크 템플릿 매칭
        result = cv2.matchTemplate(warped_search, template_image, cv2.TM_CCORR_NORMED, mask=template_mask)
        score = float(result[0, 0])
    elif method == "SSIM":
        # 간단한 SSIM: 정규화된 상관계수
        template_masked = template_image.copy()
        template_masked[template_mask == 0] = 0
        warped_masked = warped_search.copy()
        warped_masked[template_mask == 0] = 0
        
        # 정규화
        template_norm = cv2.normalize(template_masked.astype(np.float32), None, 0, 1, cv2.NORM_MINMAX)
        warped_norm = cv2.normalize(warped_masked.astype(np.float32), None, 0, 1, cv2.NORM_MINMAX)
        
        # 상관계수 계산
        mask_area = np.sum(template_mask > 0)
        if mask_area > 0:
            correlation = np.sum(template_norm * warped_norm * (template_mask.astype(np.float32) / 255.0)) / mask_area
            score = float(correlation)
        else:
            score = 0.0
    else:
        score = 0.0
    
    return max(0.0, min(1.0, score))


def feature_based_match(
    search_image: np.ndarray,
    template_image: np.ndarray,
    template_mask: Optional[np.ndarray] = None,
    search_offset: Tuple[int, int] = (0, 0),
    detector_type: str = "ORB",
    min_match_count: int = 10,
    min_inlier_ratio: float = 0.3,
    ransac_threshold: float = 5.0
) -> FeatureMatchingResult:
    """
    특징점 기반 패턴 매칭
    
    Args:
        search_image: 검색 영역 이미지 (그레이스케일)
        template_image: 템플릿 패턴 이미지 (그레이스케일)
        template_mask: 템플릿 마스크 (폴리곤 영역)
        search_offset: 검색 영역의 전체 이미지 기준 오프셋
        detector_type: "ORB" or "SIFT"
        min_match_count: 최소 매칭 특징점 수
        min_inlier_ratio: 최소 inlier 비율
        ransac_threshold: RANSAC 임계값
    
    Returns:
        FeatureMatchingResult: 매칭 결과
    """
    h_template, w_template = template_image.shape[:2]
    
    # 1. 특징점 추출
    template_kp, template_desc = extract_features(template_image, template_mask, detector_type)
    search_kp, search_desc = extract_features(search_image, None, detector_type)
    
    # 디버깅: 특징점 수 확인
    print(f"[feature_matcher] 템플릿 특징점: {len(template_kp)}, 검색 특징점: {len(search_kp)}")
    
    if template_desc is None or search_desc is None or len(template_kp) == 0 or len(search_kp) == 0:
        print(f"[feature_matcher] 특징점 추출 실패: template_desc={template_desc is not None}, search_desc={search_desc is not None}, template_kp={len(template_kp)}, search_kp={len(search_kp)}")
        return FeatureMatchingResult(
            score=0.0, found_x=0, found_y=0,
            found_x_global=search_offset[0], found_y_global=search_offset[1],
            found_angle_deg=0.0, found_angle=0.0, scale=1.0,
            transformation_matrix=None,
            match_count=0, inlier_count=0, inlier_ratio=0.0,
            pattern_width=w_template, pattern_height=h_template
        )
    
    # 2. 특징점 매칭
    matches = match_features(template_desc, search_desc, detector_type)
    
    print(f"[feature_matcher] 매칭된 특징점: {len(matches)} (최소 요구: {min_match_count})")
    
    if len(matches) < min_match_count:
        print(f"[feature_matcher] 매칭 특징점 부족: {len(matches)} < {min_match_count}")
        return FeatureMatchingResult(
            score=0.0, found_x=0, found_y=0,
            found_x_global=search_offset[0], found_y_global=search_offset[1],
            found_angle_deg=0.0, found_angle=0.0, scale=1.0,
            transformation_matrix=None,
            match_count=len(matches), inlier_count=0, inlier_ratio=0.0,
            pattern_width=w_template, pattern_height=h_template
        )
    
    # 3. RANSAC으로 변환 행렬 추정
    homography, inliers_mask, inlier_count = estimate_transformation(
        template_kp, search_kp, matches, ransac_threshold
    )
    
    print(f"[feature_matcher] RANSAC 결과: inlier_count={inlier_count}, inlier_ratio={inlier_count/len(matches) if len(matches) > 0 else 0:.3f}")
    
    if homography is None or inlier_count < 4:
        print(f"[feature_matcher] 호모그래피 추정 실패: homography={homography is not None}, inlier_count={inlier_count}")
        return FeatureMatchingResult(
            score=0.0, found_x=0, found_y=0,
            found_x_global=search_offset[0], found_y_global=search_offset[1],
            found_angle_deg=0.0, found_angle=0.0, scale=1.0,
            transformation_matrix=None,
            match_count=len(matches), inlier_count=inlier_count, inlier_ratio=0.0,
            pattern_width=w_template, pattern_height=h_template
        )
    
    # 4. 변환 파라미터 추출
    angle_deg, scale_x, scale_y, tx, ty = extract_transform_params(homography)
    scale = (scale_x + scale_y) / 2.0  # 평균 스케일
    
    print(f"[feature_matcher] 변환 파라미터: angle={angle_deg:.2f}°, scale={scale:.3f}, tx={tx:.1f}, ty={ty:.1f}")
    
    # 5. Inlier 비율 계산
    inlier_ratio = inlier_count / len(matches) if len(matches) > 0 else 0.0
    
    # 6. 신뢰도 점수 계산 (매칭 수와 inlier 비율 기반)
    # 회전된 이미지를 고려하여 점수 계산 완화
    match_score = min(1.0, (inlier_count / 30.0))  # 50 -> 30 (더 관대하게)
    inlier_score = inlier_ratio
    score = (match_score * 0.4 + inlier_score * 0.6)  # 가중 평균
    
    print(f"[feature_matcher] 최종 점수: {score:.3f} (match_score={match_score:.3f}, inlier_score={inlier_score:.3f})")
    
    # 7. 템플릿 중심점을 검색 이미지 좌표로 변환
    template_center = np.array([[w_template / 2, h_template / 2, 1]], dtype=np.float32).T
    search_center = homography @ template_center
    search_center = search_center / search_center[2]  # 동차 좌표 정규화
    
    found_x = int(search_center[0, 0])
    found_y = int(search_center[1, 0])
    
    # 8. 폴리곤 변환 (있는 경우)
    transformed_polygon = None
    if template_mask is not None:
        # 마스크에서 폴리곤 추출
        contours, _ = cv2.findContours(template_mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        if contours:
            polygon = contours[0].reshape(-1, 2).astype(np.float32)
            # 동차 좌표로 변환
            polygon_homogeneous = np.hstack([polygon, np.ones((len(polygon), 1))])
            # 변환 적용
            transformed_polygon_h = (homography @ polygon_homogeneous.T).T
            transformed_polygon = (transformed_polygon_h[:, :2] / transformed_polygon_h[:, 2:3]).astype(np.int32)
    
    return FeatureMatchingResult(
        score=float(score),
        found_x=found_x,
        found_y=found_y,
        found_x_global=search_offset[0] + found_x,
        found_y_global=search_offset[1] + found_y,
        found_angle_deg=float(angle_deg),
        found_angle=float(np.deg2rad(angle_deg)),
        scale=float(scale),
        transformation_matrix=homography,
        match_count=len(matches),
        inlier_count=inlier_count,
        inlier_ratio=float(inlier_ratio),
        transformed_polygon=transformed_polygon,
        pattern_width=w_template,
        pattern_height=h_template
    )


def feature_based_match_with_verification(
    search_image: np.ndarray,
    template_image: np.ndarray,
    template_mask: Optional[np.ndarray] = None,
    search_offset: Tuple[int, int] = (0, 0),
    detector_type: str = "ORB",
    min_match_count: int = 10,
    min_inlier_ratio: float = 0.3,
    ransac_threshold: float = 5.0,
    use_verification: bool = True,
    verification_method: str = "TM_CCORR_NORMED",
    verification_threshold: float = 0.7
) -> FeatureMatchingResult:
    """
    특징점 기반 매칭 + 2차 템플릿 검증
    
    Args:
        search_image: 검색 영역 이미지
        template_image: 템플릿 패턴 이미지
        template_mask: 템플릿 마스크
        search_offset: 검색 영역 오프셋
        detector_type: "ORB" or "SIFT"
        min_match_count: 최소 매칭 특징점 수
        min_inlier_ratio: 최소 inlier 비율
        ransac_threshold: RANSAC 임계값
        use_verification: 2차 검증 사용 여부
        verification_method: 검증 방법
        verification_threshold: 검증 점수 임계값
    
    Returns:
        FeatureMatchingResult: 매칭 결과 (검증 점수 포함)
    """
    # 1단계: 특징점 기반 정합
    result = feature_based_match(
        search_image=search_image,
        template_image=template_image,
        template_mask=template_mask,
        search_offset=search_offset,
        detector_type=detector_type,
        min_match_count=min_match_count,
        min_inlier_ratio=min_inlier_ratio,
        ransac_threshold=ransac_threshold
    )
    
    # 1단계 실패 시 조기 종료 (회전 대응을 위해 임계값 완화)
    if result.score < 0.2 or result.inlier_count < max(4, min_match_count // 2):  # 0.3 -> 0.2, min_match_count -> 절반
        print(f"[feature_matcher] 1단계 실패로 조기 종료: score={result.score:.3f}, inlier_count={result.inlier_count}")
        return result
    
    # 2단계: 템플릿 검증 (선택적)
    if use_verification and template_mask is not None and result.transformation_matrix is not None:
        verification_score = template_verification(
            search_image=search_image,
            template_image=template_image,
            template_mask=template_mask,
            transformation_matrix=result.transformation_matrix,
            method=verification_method
        )
        
        result.template_verification_score = verification_score
        
        # 검증 점수가 낮으면 전체 점수 조정
        if verification_score < verification_threshold:
            result.score = result.score * 0.5  # 점수 감소
    
    return result
