from fastapi import FastAPI, HTTPException, Request
import cv2
import numpy as np

from result_image_generator import generate_feature_based_result_image
from schemas import ( FeatureBasedROIResult,
                      FeatureBasedROISetting,
                      FeatureBasedInspectionRequest,
                      FeatureBasedInspectionResponse,
                    )
from utils.images_io import load_image_from_path
from preprocessing import preprocess_image
from services.matching import _determine_result

app = FastAPI(title="Sliding Window")

# ================= 특징점 기반 매칭 ====================
@app.post("/inspect/feature-based", response_model=FeatureBasedInspectionResponse)
async def inspect_pattern_feature_based(
    request: FeatureBasedInspectionRequest,
    http_request: Request = None
):
    """
    특징점 기반 패턴 검사 (회전 + 이동 + 스케일 대응)
    
    기존 /inspect/sliding-window와의 차이점:
    - 특징점 기반으로 360° 회전 대응
    - 위치/회전/스케일을 한 번에 추정
    - 처리 시간이 훨씬 빠름 (0.25~0.5초)
    
    사용 시나리오:
    - 검사 대상이 회전할 수 있는 경우
    - 위치와 각도를 동시에 확인해야 하는 경우
    - 실시간 검사가 필요한 경우
    """
    try:
        correlation_id = http_request.headers.get("X-Correlation-ID", "unknown") if http_request else "unknown"
        print(f"[pattern_checker] [cid={correlation_id}] 특징점 기반 검사 진입: inspection_id={request.inspection_id}")
        
        # 이미지 로드
        template_image = load_image_from_path(request.template_image_path)
        test_image = load_image_from_path(request.test_image_path)
        
        if template_image is None:
            raise HTTPException(status_code=400, detail=f"템플릿 이미지를 로드할 수 없습니다: {request.template_image_path}")
        
        if test_image is None:
            raise HTTPException(status_code=400, detail=f"테스트 이미지를 로드할 수 없습니다: {request.test_image_path}")
        
        # 이미지 전처리
        template_image = preprocess_image(template_image)
        test_image = preprocess_image(test_image)
        
        # 특징점 매칭 모듈 import
        from feature_matcher import feature_based_match_with_verification
        
        roi_results = []
        for roi_setting in request.roi_settings:
            if not roi_setting.is_selected:
                continue
            
            # 검색 영역 추출
            sx, sy = roi_setting.search_x, roi_setting.search_y
            sw, sh = roi_setting.search_width, roi_setting.search_height
            
            if sy + sh > test_image.shape[0] or sx + sw > test_image.shape[1]:
                print(f"[pattern_checker] 검색 영역이 테스트 이미지 범위를 벗어남: {roi_setting.name}")
                continue
            
            search_roi = test_image[sy:sy+sh, sx:sx+sw]
            
            # 템플릿에서 패턴 및 마스크 추출
            if not roi_setting.pattern_polygon_points or len(roi_setting.pattern_polygon_points) < 3:
                print(f"[pattern_checker] 패턴 폴리곤 포인트가 부족함 (최소 3개 필요): {roi_setting.name}")
                continue
            
            # 폴리곤 포인트를 numpy 배열로 변환 (검색 ROI 내부 상대 좌표)
            relative_polygon_points = np.array(
                [[p.x, p.y] for p in roi_setting.pattern_polygon_points], 
                dtype=np.int32
            )
            
            # 폴리곤의 바운딩 박스 계산 (상대 좌표 기준)
            rel_min_x = int(np.min(relative_polygon_points[:, 0]))
            rel_max_x = int(np.max(relative_polygon_points[:, 0]))
            rel_min_y = int(np.min(relative_polygon_points[:, 1]))
            rel_max_y = int(np.max(relative_polygon_points[:, 1]))
            
            # 템플릿 이미지에서 패턴 추출 위치 계산
            template_pattern_x = sx + rel_min_x
            template_pattern_y = sy + rel_min_y
            template_pattern_x2 = sx + rel_max_x + 1
            template_pattern_y2 = sy + rel_max_y + 1
            
            # 템플릿 이미지 범위 체크
            if (template_pattern_x < 0 or template_pattern_y < 0 or
                template_pattern_x2 > template_image.shape[1] or 
                template_pattern_y2 > template_image.shape[0]):
                print(f"[pattern_checker] 패턴 폴리곤이 템플릿 범위를 벗어남: {roi_setting.name}")
                continue
            
            # 바운딩 박스 크기 계산
            bbox_width = rel_max_x - rel_min_x + 1
            bbox_height = rel_max_y - rel_min_y + 1
            
            # 템플릿 이미지에서 패턴 영역 추출
            pattern_roi = template_image[
                template_pattern_y:template_pattern_y2,
                template_pattern_x:template_pattern_x2
            ].copy()
            
            # 마스크 생성
            mask = np.zeros((bbox_height, bbox_width), dtype=np.uint8)
            mask_relative_polygon = relative_polygon_points - [rel_min_x, rel_min_y]
            cv2.fillPoly(mask, [mask_relative_polygon], 255)
            # 안티앨리어싱
            mask_blurred = cv2.GaussianBlur(mask.astype(np.float32), (3, 3), 0.5)
            mask = mask_blurred.astype(np.uint8)
            
            # 특징점 기반 매칭 수행
            match_result = feature_based_match_with_verification(
                search_image=search_roi,
                template_image=pattern_roi,
                template_mask=mask,
                search_offset=(sx, sy),
                detector_type=roi_setting.feature_detector,
                min_match_count=roi_setting.min_match_count,
                min_inlier_ratio=roi_setting.min_inlier_ratio,
                ransac_threshold=roi_setting.ransac_threshold,
                use_verification=roi_setting.use_template_verification,
                verification_method=roi_setting.verification_method,
                verification_threshold=roi_setting.verification_threshold
            )
            
            # 판정 (inlier 비율과 검증 점수 모두 고려)
            final_score = match_result.score
            if match_result.template_verification_score is not None:
                final_score = (final_score * 0.6 + match_result.template_verification_score * 0.4)
            
            result = _determine_result(final_score, roi_setting)
            
            # 변환된 폴리곤 좌표 계산
            polygon_global = None
            if match_result.transformed_polygon is not None:
                polygon_global = (match_result.transformed_polygon + [sx, sy]).tolist()
            
            # 원래 패턴 ROI 위치 계산 (절대 좌표)
            original_pattern_x = sx + rel_min_x
            original_pattern_y = sy + rel_min_y
            original_pattern_polygon = None
            if relative_polygon_points is not None and len(relative_polygon_points) > 0:
                # 상대 좌표를 절대 좌표로 변환
                original_pattern_polygon = (relative_polygon_points + [sx, sy]).tolist()
            
            roi_results.append(FeatureBasedROIResult(
                roi_id=roi_setting.roi_id,
                name=roi_setting.name,
                score=final_score,
                result=result,
                found_position={
                    "x": match_result.found_x_global,
                    "y": match_result.found_y_global,
                    "width": bbox_width,
                    "height": bbox_height,
                    "angle_deg": match_result.found_angle_deg,
                    "scale": match_result.scale,
                    "polygon": polygon_global
                },
                search_area={
                    "x": sx, "y": sy, "width": sw, "height": sh
                },
                original_pattern_roi={
                    "x": original_pattern_x,
                    "y": original_pattern_y,
                    "width": bbox_width,
                    "height": bbox_height,
                    "polygon": original_pattern_polygon
                },
                method_scores={
                    "match_count": match_result.match_count,
                    "inlier_count": match_result.inlier_count,
                    "inlier_ratio": match_result.inlier_ratio,
                    "verification_score": match_result.template_verification_score or 0.0
                },
                found_angle_deg=match_result.found_angle_deg
            ))
        
        # 최종 판정
        final_result = 'OK' if all(r.result == 'OK' for r in roi_results) else 'NG'
        
        # 결과 이미지 생성
        result_image_path = None
        try:
            result_image_path = generate_feature_based_result_image(
                test_image_path=request.test_image_path,
                roi_results=roi_results,
                final_result=final_result
            )
        except Exception as e:
            print(f"[pattern_checker] [cid={correlation_id}] 특징점 기반 결과 이미지 생성 실패: {e}")
        
        print(f"[pattern_checker] [cid={correlation_id}] 특징점 기반 결과: final_result={final_result} roi_count={len(roi_results)} result_image={result_image_path}")
        
        return FeatureBasedInspectionResponse(
            inspection_id=request.inspection_id,
            roi_results=roi_results,
            final_result=final_result,
            result_image_path=result_image_path
        )
        
    except HTTPException:
        raise
    except Exception as e:
        import traceback
        print(f"[pattern_checker] 특징점 기반 검사 오류: {str(e)}")
        print(traceback.format_exc())
        raise HTTPException(status_code=500, detail=f"특징점 기반 검사 중 오류 발생: {str(e)}")
