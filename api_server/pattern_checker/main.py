from typing import Optional, List
from fastapi import FastAPI, HTTPException, Request
import cv2
import numpy as np
import math
import traceback

from schemas import ROIResult, ROISetting, PatternInspectionRequest, PatternInspectionResponse
from utils.preprocessing import preprocess_image
from utils.image_io import load_image_from_path
from services.matching import _determine_result, search_template_in_roi, similarity_template_matching
from result_image_generator import generate_result_image

app = FastAPI(title="Pattern_checker")

def crop_rotated_roi(image: np.ndarray, x: int, y: int, w: int, h: int, rotation_deg: float) -> Optional[np.ndarray]:
    """회전 보정하여 ROI 추출"""
    try:
        if abs(rotation_deg) < 0.1:
            # 이미지 경계 체크
            y1, y2 = max(0, y), min(image.shape[0], y + h)
            x1, x2 = max(0, x), min(image.shape[1], x + w)
            return image[y1:y2, x1:x2]

        # 중심점 계산
        cx = x + w / 2.0
        cy = y + h / 2.0
        
        # 회전 행렬 계산 (이미지를 반대로 돌려서 폄)
        M = cv2.getRotationMatrix2D((cx, cy), -rotation_deg, 1.0)
        
        # 이미지 전체 회전 (또는 ROI 주변만 회전) - 성능 최적화 필요 시 부분 회전 적용
        # 여기서는 간단하게 전체 이미지 회전 후 크롭 (또는 getRectSubPix 사용 추천)
        rotated_img = cv2.warpAffine(image, M, (image.shape[1], image.shape[0]))
        
        # warpAffine 과정에서 검은색 영역이 생길 수 있으므로 경계 체크 필요
        ix = int(x)
        iy = int(y)
        iw = int(w)
        ih = int(h)

        # 경계 보호
        if ix < 0 or iy < 0 or ix + iw > rotated_img.shape[1] or iy + ih > rotated_img.shape[0]:
             # 범위 벗어나면 안전하게 getRectSubPix 시도 (또는 예외처리)
             rect = ((cx, cy), (w, h), -rotation_deg)
             return cv2.getRectSubPix(image, (int(w), int(h)), (cx, cy))
        
        return rotated_img[iy:iy+ih, ix:ix+iw]
    except Exception:
        return None
    
# =========================================================
# [Helper 2] 시각화용 폴리곤 좌표 계산
# =========================================================
def calculate_rotated_polygon(x: int, y: int, w: int, h: int, rotation_deg: float) -> List[list]:
    """
    똑바로 선 박스(x,y,w,h)를 rotation_deg 만큼 회전시켰을 때의
    4개 꼭짓점 좌표를 계산합니다. (UI 그리기용)
    """
    if abs(rotation_deg) < 0.1:
        # 회전 없으면 그냥 사각형 (list 형식으로 반환)
        return [
            [x, y],
            [x + w, y],
            [x + w, y + h],
            [x, y + h]
        ]

    # 중심점
    cx = x + w / 2.0
    cy = y + h / 2.0

    # 회전 전의 4개 꼭짓점 (중심 기준 상대 좌표)
    half_w = w / 2.0
    half_h = h / 2.0
    corners = np.array([
        [-half_w, -half_h], # 좌상
        [ half_w, -half_h], # 우상
        [ half_w,  half_h], # 우하
        [-half_w,  half_h]  # 좌하
    ])

    # 회전 변환 (라디안)
    rad = math.radians(rotation_deg)
    cos_a = math.cos(rad)
    sin_a = math.sin(rad)

    # 회전 행렬 (2x2)
    # x' = x*cos - y*sin
    # y' = x*sin + y*cos
    rot_matrix = np.array([
        [cos_a, -sin_a],
        [sin_a,  cos_a]
    ])

    # 변환 적용 및 중심점 복원
    rotated_corners = np.dot(corners, rot_matrix.T) # (4,2)
    
    polygon = []
    for point in rotated_corners:
        polygon.append([
            int(point[0] + cx),
            int(point[1] + cy)
        ])
    
    return polygon

    
@app.post("/inspect", response_model=PatternInspectionResponse)
async def inspect_pattern(request: PatternInspectionRequest, http_request: Request = None):
    """패턴 검사 실행"""
    try:
        correlation_id = http_request.headers.get("X-Correlation-ID", "unknown") if http_request else "unknown"
        print(f"[pattern_checker] [cid={correlation_id}] 진입: /inspect inspection_id={request.inspection_id} template={request.template_image_path} test={request.test_image_path} roi_count={len(request.roi_settings)}")
        
        # 1. 템플릿 이미지 로드
        template_image = load_image_from_path(request.template_image_path)
        if template_image is None:
            print(f"[pattern_checker] [cid={correlation_id}] 템플릿 로드 실패: {request.template_image_path}")
            raise HTTPException(status_code=400, detail=f"템플릿 이미지를 로드할 수 없습니다: {request.template_image_path}")
        
        # 2. 테스트 이미지 로드
        test_image = load_image_from_path(request.test_image_path)
        if test_image is None:
            raise HTTPException(status_code=400, detail=f"테스트 이미지를 로드할 수 없습니다: {request.test_image_path}")
        
        # 3. 이미지 전처리
        # template_image = preprocess_image(template_image)
        # test_image = preprocess_image(test_image)
        
        rotation_deg = 0.0
        if request.alignment:
            rotation_deg = request.alignment.rotation_deg
            # dx, dy는 이미 checker_service에서 ROI 좌표(x, y)에 더해서 보냈다면 
            # 여기서는 rotation만 신경 쓰면 됨

        # ROI별 검사 수행
        roi_results = []
        for roi_setting in request.roi_settings:
            # 선택된 ROI만 검사
            if not roi_setting.is_selected:
                continue

            # (1) 좌표 파싱
            x = int(roi_setting.x)
            y = int(roi_setting.y)
            w = int(roi_setting.width)
            h = int(roi_setting.height)

            tx = x
            ty = y
            
            # 2. 이미지 펴기 (Rectify)
            # 아까 만든 함수에 rotation 값을 전달!
            roi_img = crop_rotated_roi(
                test_image, 
                x, y, w, h,
                rotation_deg  # <--- 이 값을 넘겨주기 위해 스키마를 확장한 겁니다.
            )

            if roi_img is None or roi_img.size == 0:
                print(f"[pattern_checker] ROI 추출 실패: {roi_setting.name}")
                roi_results.append(ROIResult(
                    name=roi_setting.name, score=0.0, result="NG", position={"x":x, "y":y, "width":w, "height":h}
                ))
                continue

            # 템플릿 이미지 준비 (여기서는 좌표 기반으로 자른다고 가정)
            # 실제로는 template_image_path가 '조각 이미지'인 경우가 많음.
            # 전체 이미지라면 아래 로직, 조각이라면 template_image 그대로 사용
            if template_image.shape[0] > h * 1.5: # 전체 이미지라고 추정
                 template_roi_img = template_image[y:y+h, x:x+w] # (주의: 보정 전 좌표 필요)
            else:
                 template_roi_img = template_image # 이미 잘린 템플릿 파일

            # (4) 매칭 수행 (유사도 검사)
            # 둘 다 똑바로 펴졌으므로 매칭이 잘 됨
            score = similarity_template_matching(template_roi_img, roi_img)
            
            # (5) 결과 판정
            result_str = _determine_result(score, roi_setting)
            
            # (6) 시각화용 폴리곤 좌표 계산 ★★★
            # "검사는 펴서 했지만, 그릴 때는 틀어진 위치에 그려야 함"
            polygon = calculate_rotated_polygon(x, y, w, h, rotation_deg)
            
            roi_results.append(ROIResult(
                name=roi_setting.name,
                score=score,
                result=result_str,
                position={
                    "x": x, "y": y, "width": w, "height": h,
                    "polygon": polygon,          # 회전된 사각형 좌표 (Polylines용)
                    "angle_deg": rotation_deg    # 회전 각도 정보
                }
            ))
        
        # 최종 판정 (모든 ROI가 OK면 최종 OK)
        final_result = 'OK' if all(r.result == 'OK' for r in roi_results) else 'NG'

        # 테스트 실행을 위한 결과 이미지 생성
        result_image_path = None
        try:
            result_image_path = generate_result_image(
                test_image_path=request.test_image_path,
                roi_results=roi_results,
                final_result=final_result
            )
        except Exception as e:
            print(f"[pattern_checker] [cid={correlation_id}] 결과 이미지 생성 실패: {e}")
        
        print(f"[pattern_checker] [cid={correlation_id}] 결과 준비: inspection_id={request.inspection_id} final_result={final_result} roi_count={len(roi_results)} result_image={result_image_path}")
        
        print(f"[결과 이미지 경로] {result_image_path}")
        return PatternInspectionResponse(
            inspection_id=request.inspection_id,
            roi_results=roi_results,
            final_result=final_result,
            result_image_path=result_image_path
        )
        
    except HTTPException:
        raise
    except Exception as e:
        traceback.print_exc()
        raise HTTPException(status_code=500, detail=f"검사 실행 중 오류 발생: {str(e)}")


@app.get("/")
async def read_root():
    return {"service": "pattern_checker", "status": "실행중!"}

# -----------------------------------------------------------참고용 --------------------------------------------------------------------------------------------

# 2단계 ROI 방식인지 확인 (search_roi와 template_roi가 모두 설정되어 있으면)
            # is_two_stage_roi = (
            #     roi_setting.search_roi_x is not None and
            #     roi_setting.search_roi_y is not None and
            #     roi_setting.search_roi_width is not None and
            #     roi_setting.search_roi_height is not None and
            #     roi_setting.template_roi_x is not None and
            #     roi_setting.template_roi_y is not None and
            #     roi_setting.template_roi_width is not None and
            #     roi_setting.template_roi_height is not None
            # )
            
            # if is_two_stage_roi:
            #     # 2단계 ROI 방식: 검색 ROI 내에서 템플릿 ROI 찾기
            #     # 검색 ROI 추출 (템플릿 이미지)
            #     search_x = roi_setting.search_roi_x
            #     search_y = roi_setting.search_roi_y
            #     search_w = roi_setting.search_roi_width
            #     search_h = roi_setting.search_roi_height
                
            #     print("##############################################################")
            #     print("##############   여기 방문하냐?         ? ? ?? ################")
            #     print("##############################################################")


            #     if search_y + search_h > template_image.shape[0] or search_x + search_w > template_image.shape[1]:
            #         continue
                
            #     template_search_area = template_image[search_y:search_y+search_h, search_x:search_x+search_w]
                
            #     # 템플릿 ROI 추출 (검색 영역 내 상대 좌표)
            #     template_rel_x = roi_setting.template_roi_x
            #     template_rel_y = roi_setting.template_roi_y
            #     template_w = roi_setting.template_roi_width
            #     template_h = roi_setting.template_roi_height
                
            #     # 상대 좌표 범위 체크
            #     if template_rel_y + template_h > template_search_area.shape[0] or template_rel_x + template_w > template_search_area.shape[1]:
            #         continue
                
            #     template_roi = template_search_area[template_rel_y:template_rel_y+template_h, template_rel_x:template_rel_x+template_w]
                
            #     # 테스트 이미지에서 검색 ROI 추출
            #     if search_y + search_h > test_image.shape[0] or search_x + search_w > test_image.shape[1]:
            #         continue
                
            #     test_search_area = test_image[search_y:search_y+search_h, search_x:search_x+search_w]
                
            #     # 검색 영역 내에서 템플릿 찾기
            #     score, (matched_x, matched_y, matched_w, matched_h) = search_template_in_roi(template_roi, test_search_area)
                
            #     # 절대 좌표로 변환 (검색 ROI 기준)
            #     matched_abs_x = search_x + matched_x
            #     matched_abs_y = search_y + matched_y
                
            #     # 판정
            #     result = _determine_result(score, roi_setting)
            #     # 폴리곤 좌표가 설정되어 있으면 전역 좌표로 변환하여 position에 포함
            #     position = {"x": matched_abs_x, "y": matched_abs_y, "width": matched_w, "height": matched_h}
            #     if getattr(roi_setting, 'pattern_polygon_points', None):
            #         try:
            #             rel_pts = np.array([[p.x, p.y] for p in roi_setting.pattern_polygon_points], dtype=np.int32)
            #             offset = np.array([matched_abs_x, matched_abs_y], dtype=np.int32)
            #             polygon_global = (rel_pts + offset).tolist()
            #             position["polygon"] = polygon_global
            #         except Exception:
            #             pass

            #     roi_results.append(ROIResult(
            #         roi_id=roi_setting.roi_id,
            #         name=roi_setting.name,
            #         score=score,
            #         result=result,
            #         position=position
            #     ))
            #     # 두-단계 ROI는 검색->템플릿 방식으로 처리했으므로
            #     # 이후 단일-ROI 경로로 중복 검사하지 않도록 건너뜀
            #     continue
                
            # # 템플릿용 좌표 (원본 좌표 사용, 없으면 보정된 좌표) - int로 변환
            # tmpl_x = int(roi_setting.orig_x if roi_setting.orig_x is not None else roi_setting.x)
            # tmpl_y = int(roi_setting.orig_y if roi_setting.orig_y is not None else roi_setting.y)
            # tmpl_w = int(roi_setting.orig_width if roi_setting.orig_width is not None else roi_setting.width)
            # tmpl_h = int(roi_setting.orig_height if roi_setting.orig_height is not None else roi_setting.height)
            
            # # 테스트용 좌표 (보정된 좌표) - int로 변환
            # test_x = int(roi_setting.x)
            # test_y = int(roi_setting.y)
            # test_w = int(roi_setting.width)
            # test_h = int(roi_setting.height)
            
            # # 템플릿 이미지에서 ROI 추출 (경계 체크)
            # tmpl_x1 = max(0, tmpl_x)
            # tmpl_y1 = max(0, tmpl_y)
            # tmpl_x2 = min(template_image.shape[1], tmpl_x + tmpl_w)
            # tmpl_y2 = min(template_image.shape[0], tmpl_y + tmpl_h)
            
            # if tmpl_x2 <= tmpl_x1 or tmpl_y2 <= tmpl_y1:
            #     print(f"[pattern_checker] 템플릿 ROI 범위 초과: {roi_setting.name}")
            #     continue
            
            # template_roi = template_image[tmpl_y1:tmpl_y2, tmpl_x1:tmpl_x2]
            # if template_roi is None or template_roi.size == 0:
            #     print(f"[pattern_checker] 템플릿 ROI 추출 실패: {roi_setting.name}")
            #     continue
            
            # # 테스트 이미지에서 ROI 영역 추출 (경계 체크)
            # test_x1 = max(0, test_x)
            # test_y1 = max(0, test_y)
            # test_x2 = min(test_image.shape[1], test_x + test_w)
            # test_y2 = min(test_image.shape[0], test_y + test_h)
            
            # if test_x2 <= test_x1 or test_y2 <= test_y1:
            #     print(f"[pattern_checker] 테스트 ROI 범위 초과: {roi_setting.name}")
            #     continue
            
            # test_roi = test_image[test_y1:test_y2, test_x1:test_x2]
            # if test_roi is None or test_roi.size == 0:
            #     print(f"[pattern_checker] 테스트 ROI 추출 실패: {roi_setting.name}")
            #     continue
            
            # # 유사도 계산
            # score = similarity_template_matching(template_roi, test_roi)
            
            # # 판정
            # result = _determine_result(score, roi_setting)
            # # position은 테스트 이미지 기준 (보정된 좌표) - 결과 이미지에 그릴 때 사용
            # position = {"x": test_x, "y": test_y, "width": test_w, "height": test_h}
            # if getattr(roi_setting, 'pattern_polygon_points', None):
            #     try:
            #         rel_pts = np.array([[p.x, p.y] for p in roi_setting.pattern_polygon_points], dtype=np.int32)
            #         offset = np.array([test_x, test_y], dtype=np.int32)
            #         polygon_global = (rel_pts + offset).tolist()
            #         position["polygon"] = polygon_global
            #     except Exception:
            #         pass

            # roi_results.append(ROIResult(
            #     roi_id=roi_setting.roi_id,
            #     name=roi_setting.name,
            #     score=score,
            #     result=result,
            #     position=position
            # ))