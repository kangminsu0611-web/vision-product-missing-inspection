import json
import asyncio
import httpx
import math
from typing import List, Optional, Tuple
import tables
from services import inspection_helpers as ins_helpers


async def call_alignment_service(client: httpx.AsyncClient, alignment_info: tables.InspectionInfo, template_image_path: str, test_image_path: str, correlation_id: str = "unknown") -> Optional[dict]:
    """위치 보정 서비스 호출 - offset (dx, dy, rotation) 반환"""
    service_url = "http://image_alignment:8000/align"
    
    try:
        params = alignment_info.parameters if isinstance(alignment_info.parameters, dict) else json.loads(alignment_info.parameters) if isinstance(alignment_info.parameters, str) else {}
        
        fiducial_marks = []
        for mark in params.get("FiducialMarks", []):
            fiducial_marks.append({
                "name": mark.get("Name", ""),
                "template_x": mark.get("TemplateX", 0),
                "template_y": mark.get("TemplateY", 0),
                "template_w": mark.get("TemplateW", 0),
                "template_h": mark.get("TemplateH", 0),
                "search_x": mark.get("SearchX", 0),
                "search_y": mark.get("SearchY", 0),
                "search_w": mark.get("SearchW", 0),
                "search_h": mark.get("SearchH", 0),
            })
        
        if not fiducial_marks:
            print(f"[alignment] [cid={correlation_id}] 기준점 설정이 없어 위치 보정을 건너뜁니다.")
            return None
        
        payload = {
            "template_image_path": template_image_path,
            "test_image_path": test_image_path,
            "fiducial_marks": fiducial_marks,
            "min_confidence": params.get("MinConfidence", 0.7)
        }
        
        print(f"[alignment] [cid={correlation_id}] POST {service_url} marks={len(fiducial_marks)}")
        response = await client.post(service_url, json=payload, timeout=30.0, headers={"X-Correlation-ID": correlation_id})
        response.raise_for_status()
        result = response.json()
        
        print(f"[alignment] [cid={correlation_id}] 결과: dx={result.get('dx')}, dy={result.get('dy')}, rotation={result.get('rotation_deg')}")
        return result
        
    except Exception as e:
        print(f"[alignment] [cid={correlation_id}] 위치 보정 실패: {str(e)}")
        return None


async def call_alignment_service_v2(client: httpx.AsyncClient, alignment_info: tables.InspectionInfo, template_image_path: str, test_image_path: str, correlation_id: str = "unknown") -> Optional[dict]:
    """image_alignment_ver2 호출용 - 특징점/ORB 기반 서비스 (container: image_alignment2)
    경로 기반 엔드포인트에 POST하여 결과를 반환합니다.
    """
    service_url = "http://image_alignment2:8000/align/paths"
    try:
        params = alignment_info.parameters if isinstance(alignment_info.parameters, dict) else json.loads(alignment_info.parameters) if isinstance(alignment_info.parameters, str) else {}

        print(f"[위치보정2 인자 점검] params 내용 : {params}")

        fiducial_marks = []
        for mark in params.get("FiducialMarks", []):
            fiducial_marks.append({
                "Id": mark.get("Id", ""),
                "name": mark.get("Name", ""),
                "template_x": mark.get("TemplateX", 0),
                "template_y": mark.get("TemplateY", 0),
                "template_w": mark.get("TemplateW", 0),
                "template_h": mark.get("TemplateH", 0),
                "search_x": mark.get("SearchX", 0),
                "search_y": mark.get("SearchY", 0),
                "search_w": mark.get("SearchW", 0),
                "search_h": mark.get("SearchH", 0),
            })

        if not fiducial_marks:
            print(f"[alignment2] [cid={correlation_id}] FiducialMarks 없음 - image_alignment2는 전체 템플릿 매칭도 지원하지만 설정이 비어있습니다.")
            # 계속 진행: image_alignment_ver2는 전체 템플릿 매칭도 수행할 수 있으므로 빈 marks 허용

        payload = {
            "template_image_path": template_image_path,
            "test_image_path": test_image_path,
            "fiducial_marks": fiducial_marks
        }

        print(f"[alignment2] [cid={correlation_id}] POST {service_url} marks={len(fiducial_marks)}")
        response = await client.post(service_url, json=payload, timeout=30.0, headers={"X-Correlation-ID": correlation_id})
        response.raise_for_status()
        result = response.json()
        print(f"[alignment2] [cid={correlation_id}] 결과: dx={result.get('dx')}, dy={result.get('dy')}, rotation={result.get('rotation_deg')}")
        return result
    except Exception as e:
        print(f"[alignment2] [cid={correlation_id}] 위치 보정 실패: {str(e)}")
        return None


def apply_offset_to_roi_settings(roi_settings: list, dx: float, dy: float) -> list:
    """
    ROI 좌표에 offset 적용 (이동만)
    
    - dx, dy: 이동 오프셋
    """
    adjusted = []
    for roi in roi_settings:
        new_roi = roi.copy()
        # 단순 이동만 적용
        new_roi["x"] = roi["x"] + dx
        new_roi["y"] = roi["y"] + dy
        adjusted.append(new_roi)
    
    return adjusted


def apply_affine_offset_to_roi_settings(roi_settings: list, alignment_offset: dict) -> list:
    """
    ROI 좌표에 affine(이동 + 회전) 적용
    - alignment_offset: {dx, dy, rotation_deg, center_x, center_y}
    """
    dx = alignment_offset.get("dx", 0)
    dy = alignment_offset.get("dy", 0)
    rotation_deg = alignment_offset.get("rotation_deg", 0) or 0
    px = alignment_offset.get("center_x")
    py = alignment_offset.get("center_y")

    adjusted = []
    for roi in roi_settings:
        new_roi = roi.copy()
        # Two-stage ROI (search + template) handling
        if "search_roi_x" in roi:
            # search ROI coordinates (absolute)
            sx = roi.get("search_roi_x", 0) + dx
            sy = roi.get("search_roi_y", 0) + dy
            sw = roi.get("search_roi_width", roi.get("search_roi_w", 0))
            sh = roi.get("search_roi_height", roi.get("search_roi_h", 0))

            # template ROI is relative to search ROI (as stored in DB)
            tx_rel = roi.get("template_roi_x", 0)
            ty_rel = roi.get("template_roi_y", 0)
            tw = roi.get("template_roi_width", roi.get("template_roi_w", 0))
            th = roi.get("template_roi_height", roi.get("template_roi_h", 0))

            # 기본 위치(이동만 반영)
            new_sx = sx
            new_sy = sy

            # 회전 적용: pivot이 유효한 경우에만
            if abs(rotation_deg) > 0.01 and px is not None and py is not None and not (px == 0 and py == 0):
                rad = math.radians(rotation_deg)
                cos_a = math.cos(rad)
                sin_a = math.sin(rad)

                # search ROI 중심
                scx = sx + sw / 2.0
                scy = sy + sh / 2.0

                new_scx = cos_a * (scx - px) - sin_a * (scy - py) + px
                new_scy = sin_a * (scx - px) + cos_a * (scy - py) + py

                new_sx = new_scx - sw / 2.0
                new_sy = new_scy - sh / 2.0

                # template absolute center (relative to search ROI)
                tcx = sx + tx_rel + tw / 2.0
                tcy = sy + ty_rel + th / 2.0

                new_tcx = cos_a * (tcx - px) - sin_a * (tcy - py) + px
                new_tcy = sin_a * (tcx - px) + cos_a * (tcy - py) + py

                # compute new template relative top-left within rotated search ROI
                new_tx = new_tcx - tw / 2.0 - new_sx
                new_ty = new_tcy - th / 2.0 - new_sy
            else:
                new_tx = tx_rel
                new_ty = ty_rel

            # save back
            new_roi["search_roi_x"] = int(round(new_sx))
            new_roi["search_roi_y"] = int(round(new_sy))
            new_roi["search_roi_width"] = int(round(sw))
            new_roi["search_roi_height"] = int(round(sh))

            new_roi["template_roi_x"] = int(round(new_tx))
            new_roi["template_roi_y"] = int(round(new_ty))
            new_roi["template_roi_width"] = int(round(tw))
            new_roi["template_roi_height"] = int(round(th))

            adjusted.append(new_roi)
            continue

        # Single-stage ROI handling
        x = roi.get("x", 0) + dx
        y = roi.get("y", 0) + dy
        w = roi.get("width", roi.get("orig_width", roi.get("width", 0)))
        h = roi.get("height", roi.get("orig_height", roi.get("height", 0)))

        # 회전 적용: pivot이 유효한 경우에만
        if abs(rotation_deg) > 0.01 and px is not None and py is not None and not (px == 0 and py == 0):
            rad = math.radians(rotation_deg)
            cos_a = math.cos(rad)
            sin_a = math.sin(rad)

            cx = x + w / 2.0
            cy = y + h / 2.0

            new_cx = cos_a * (cx - px) - sin_a * (cy - py) + px
            new_cy = sin_a * (cx - px) + cos_a * (cy - py) + py

            x = new_cx - w / 2.0
            y = new_cy - h / 2.0

        new_roi["x"] = int(round(x))
        new_roi["y"] = int(round(y))
        new_roi["width"] = int(round(w))
        new_roi["height"] = int(round(h))
        adjusted.append(new_roi)

    return adjusted


async def call_pattern_checker_service(client: httpx.AsyncClient, service_url: str, items: List[tables.InspectionInfo], template_image_path: Optional[str] = None, test_image_path: Optional[str] = None, correlation_id: str = "unknown", seq_index: int = 0, alignment_offset: Optional[dict] = None):
    """패턴 검사 서비스 호출"""
    
    roi_settings = []
    
    for item in items:
        if item.parameters:
            params = item.parameters if isinstance(item.parameters, dict) else json.loads(item.parameters) if isinstance(item.parameters, str) else {}
            roi_list = params.get("RoiList", [])
        for item in items:
            if item.parameters:
                params = item.parameters if isinstance(item.parameters, dict) else json.loads(item.parameters) if isinstance(item.parameters, str) else {}
                roi_list = params.get("RoiList", [])
                for roi_item in roi_list:
                    roi_data = roi_item.get("Roi", {})
                    # 원본 좌표
                    orig_x = roi_data.get("X", 0)
                    orig_y = roi_data.get("Y", 0)
                    orig_w = roi_data.get("W", 0)
                    orig_h = roi_data.get("H", 0)
                    
                    search_roi = roi_item.get("SearchRoi")
                    template_roi = roi_item.get("TemplateRoi")

                    # 2단계 ROI 확인
                    is_two_stage_roi = search_roi is not None and template_roi is not None
                    
                    if is_two_stage_roi:
                        roi_setting = {
                            "roi_id": None,
                            "name": search_roi.get("Name", "") or roi_data.get("Name", ""),
                            "x": search_roi.get("X", 0),
                            "y": search_roi.get("Y", 0),
                            "width": search_roi.get("W", 0),
                            "height": search_roi.get("H", 0),
                            "search_roi_x": search_roi.get("X", 0),
                            "search_roi_y": search_roi.get("Y", 0),
                            "search_roi_width": search_roi.get("W", 0),
                            "search_roi_height": search_roi.get("H", 0),
                            "template_roi_x": template_roi.get("X", 0),
                            "template_roi_y": template_roi.get("Y", 0),
                            "template_roi_width": template_roi.get("W", 0),
                            "template_roi_height": template_roi.get("H", 0),
                            "ok_min": roi_item.get("MinScore"),
                            "ok_max": roi_item.get("MaxScore"),
                            "threshold": roi_item.get("Threshold"),
                            "is_selected": True
                        }
                    else:
                        roi_setting = {
                            "roi_id": None,
                            "name": roi_data.get("Name", ""),
                            "x": orig_x,
                            "y": orig_y,
                            "width": orig_w,
                            "height": orig_h,
                            "orig_x": orig_x,
                            "orig_y": orig_y,
                            "orig_width": orig_w,
                            "orig_height": orig_h,
                            "ok_min": roi_item.get("MinScore"),
                            "ok_max": roi_item.get("MaxScore"),
                            "threshold": roi_item.get("Threshold"),
                            "is_selected": True
                        }
                    roi_settings.append(roi_setting)
    
    # 위치 보정 적용
    if alignment_offset:
        if "dx" in alignment_offset:
            roi_settings = apply_affine_offset_to_roi_settings(roi_settings, alignment_offset)
            print(f"[call_pattern_checker] [cid={correlation_id}] ROI 위치 보정 적용: {len(roi_settings)}개")

    payload = {
        "inspection_id": items[0].inspection_id if items else 0,
        "template_image_path": template_image_path or "",
        "test_image_path": test_image_path or "",
        "roi_settings": roi_settings,
        "alignment": alignment_offset if alignment_offset else None,
        "parameters": None,
    }

    try:
        print(f"[call_pattern_checker] [cid={correlation_id}] POST {service_url} ROI={len(roi_settings)}")
        
        response = await client.post(
            service_url, 
            json=payload, 
            timeout=30.0, 
            headers={"X-Correlation-ID": correlation_id, "X-Sequence-Index": str(seq_index)}
        )
        response.raise_for_status()
        result = response.json()
        
        if isinstance(result, dict):
            return [result]
        return result
    except httpx.HTTPStatusError as e:
        err_msg = f"패턴 검사 서비스 응답 오류: {e.response.status_code} - {e.response.text}"
        print(f"[call_pattern_checker ERROR] {err_msg}")
        return [{"inspection_id": info.inspection_id, "final_result": "NG", "roi_results": [], "error": err_msg} for info in items]
    except httpx.RequestError as e:
        err_msg = f"패턴 검사 서비스 호출 실패: {service_url} - {str(e)}"
        print(f"[call_pattern_checker ERROR] {err_msg}")
        return [{"inspection_id": info.inspection_id, "final_result": "NG", "roi_results": [], "error": err_msg} for info in items]


async def call_brightness_checker_service(client: httpx.AsyncClient, service_url: str, items: List[tables.InspectionInfo], test_image_path: Optional[str] = None, correlation_id: str = "unknown", seq_index: int = 0, alignment_offset: Optional[dict] = None):
    """명도 검사 서비스 호출"""
    
    roi_settings = []
    
    for item in items:
        if item.parameters:
            params = item.parameters if isinstance(item.parameters, dict) else json.loads(item.parameters) if isinstance(item.parameters, str) else {}
            roi_list = params.get("RoiList", [])
        for item in items:
            if item.parameters:
                params = item.parameters if isinstance(item.parameters, dict) else json.loads(item.parameters) if isinstance(item.parameters, str) else {}
                roi_list = params.get("RoiList", [])
                for roi_item in roi_list:
                    roi_data = roi_item.get("Roi", {})
                    
                    # Brightness는 rgb_min/max 사용
                    try:
                        r_min = int(float(roi_item.get("RgbMin", 0)))
                        r_max = int(float(roi_item.get("RgbMax", 255)))
                    except:
                        r_min = 0
                        r_max = 255

                    roi_settings.append({
                        "roi_id": None,
                        "name": roi_data.get("Name", ""),
                        "x": roi_data.get("X", 0),
                        "y": roi_data.get("Y", 0),
                        "width": roi_data.get("W", 0),
                        "height": roi_data.get("H", 0),
                        "rgb_min": r_min,
                        "rgb_max": r_max,
                        "is_selected": True
                    })
    
    # 위치 보정 적용
    if alignment_offset:
        if "dx" in alignment_offset:
            roi_settings = apply_affine_offset_to_roi_settings(roi_settings, alignment_offset)
            print(f"[call_brightness_checker] [cid={correlation_id}] ROI 위치 보정 적용: {len(roi_settings)}개")

    payload = {
        "inspection_id": items[0].inspection_id if items else 0,
        "test_image_path": test_image_path or "",
        "roi_settings": roi_settings,
        "parameters": None,
    }

    try:
        print(f"[call_brightness_checker] [cid={correlation_id}] POST {service_url} ROI={len(roi_settings)}")
        
        response = await client.post(
            service_url, 
            json=payload, 
            timeout=30.0, 
            headers={"X-Correlation-ID": correlation_id, "X-Sequence-Index": str(seq_index)}
        )
        response.raise_for_status()
        result = response.json()
        
        if isinstance(result, dict):
            return [result]
        return result
    except httpx.HTTPStatusError as e:
        err_msg = f"명도 검사 서비스 응답 오류: {e.response.status_code} - {e.response.text}"
        print(f"[call_brightness_checker ERROR] {err_msg}")
        return [{"inspection_id": info.inspection_id, "final_result": "NG", "roi_results": [], "error": err_msg} for info in items]
    except httpx.RequestError as e:
        err_msg = f"명도 검사 서비스 호출 실패: {service_url} - {str(e)}"
        print(f"[call_brightness_checker ERROR] {err_msg}")
        return [{"inspection_id": info.inspection_id, "final_result": "NG", "roi_results": [], "error": err_msg} for info in items]


async def call_saturation_checker_service(client: httpx.AsyncClient, service_url: str, items: List[tables.InspectionInfo], test_image_path: Optional[str] = None, correlation_id: str = "unknown", seq_index: int = 0, alignment_offset: Optional[dict] = None):
    """채도 검사 서비스 호출"""
    
    roi_settings = []
    
    for item in items:
        if item.parameters:
            params = item.parameters if isinstance(item.parameters, dict) else json.loads(item.parameters) if isinstance(item.parameters, str) else {}
            roi_list = params.get("RoiList", [])
            roi_list = params.get("RoiList", [])
            for roi_item in roi_list:
                roi_data = roi_item.get("Roi", {})
                
                # Saturation은 sat_min/max 사용 (HSV의 S 채널)
                try:
                    s_min = int(float(roi_item.get("SatMin", 0)))
                    s_max = int(float(roi_item.get("SatMax", 255)))
                except:
                    s_min = 0
                    s_max = 255

                roi_settings.append({
                    "roi_id": None,
                    "name": roi_data.get("Name", ""),
                    "x": roi_data.get("X", 0),
                    "y": roi_data.get("Y", 0),
                    "width": roi_data.get("W", 0),
                    "height": roi_data.get("H", 0),
                    "sat_min": s_min,
                    "sat_max": s_max,
                    "is_selected": True
                })
    
    # 위치 보정 적용
    if alignment_offset:
        if "dx" in alignment_offset:
            roi_settings = apply_affine_offset_to_roi_settings(roi_settings, alignment_offset)
            print(f"[call_saturation_checker] [cid={correlation_id}] ROI 위치 보정 적용: {len(roi_settings)}개")

    payload = {
        "inspection_id": items[0].inspection_id if items else 0,
        "test_image_path": test_image_path or "",
        "roi_settings": roi_settings,
        "parameters": None,
    }

    try:
        print(f"[call_saturation_checker] [cid={correlation_id}] POST {service_url} ROI={len(roi_settings)}")
        
        response = await client.post(
            service_url, 
            json=payload, 
            timeout=30.0, 
            headers={"X-Correlation-ID": correlation_id, "X-Sequence-Index": str(seq_index)}
        )
        response.raise_for_status()
        result = response.json()
        
        if isinstance(result, dict):
            return [result]
        return result
    except httpx.HTTPStatusError as e:
        err_msg = f"채도 검사 서비스 응답 오류: {e.response.status_code} - {e.response.text}"
        print(f"[call_saturation_checker ERROR] {err_msg}")
        return [{"inspection_id": info.inspection_id, "final_result": "NG", "roi_results": [], "error": err_msg} for info in items]
    except httpx.RequestError as e:
        err_msg = f"채도 검사 서비스 호출 실패: {service_url} - {str(e)}"
        print(f"[call_saturation_checker ERROR] {err_msg}")
        return [{"inspection_id": info.inspection_id, "final_result": "NG", "roi_results": [], "error": err_msg} for info in items]


async def call_sliding_checker_service(client: httpx.AsyncClient, service_url: str, items: List[tables.InspectionInfo], template_image_path: Optional[str] = None, test_image_path: Optional[str] = None, correlation_id: str = "unknown", seq_index: int = 0):
    """슬라이딩 윈도우 검사 서비스 호출 헬퍼"""
    roi_settings = []
    for item in items:
        if item.parameters:
            params = item.parameters if isinstance(item.parameters, dict) else json.loads(item.parameters) if isinstance(item.parameters, str) else {}
            print(f"[call_sliding_checker] DB params keys: {list(params.keys())}")
            roi_list = params.get("RoiList", [])
            print(f"[call_sliding_checker] RoiList count: {len(roi_list)}")
            for idx, roi_item in enumerate(roi_list):
                print(f"[call_sliding_checker] roi_item[{idx}] keys: {list(roi_item.keys())}")
                roi_data = roi_item.get("Roi", {})
                print(f"[call_sliding_checker] roi_data[{idx}] keys: {list(roi_data.keys())}")
                print(f"[call_sliding_checker] roi_data[{idx}] values: SearchX={roi_data.get('SearchX')}, SearchY={roi_data.get('SearchY')}, SearchW={roi_data.get('SearchW')}, SearchH={roi_data.get('SearchH')}")
                # 폴리곤 포인트 추출
                pattern_polygon_points = None
                if roi_data.get("PatternPolygonPoints"):
                    polygon_points = roi_data.get("PatternPolygonPoints", [])
                    if isinstance(polygon_points, list) and len(polygon_points) >= 3:
                        pattern_polygon_points = [{"x": p.get("X", p.get("x", 0)), "y": p.get("Y", p.get("y", 0))} for p in polygon_points]
                
                roi_settings.append({
                    "roi_id": None,
                    "name": roi_data.get("Name", ""),
                    "search_x": roi_data.get("SearchX", 0),
                    "search_y": roi_data.get("SearchY", 0),
                    "search_width": roi_data.get("SearchW", 0),
                    "search_height": roi_data.get("SearchH", 0),
                    "pattern_polygon_points": pattern_polygon_points,
                    "ok_min": roi_item.get("MinScore", 0.7),
                    "ok_max": roi_item.get("MaxScore", 1.0),
                    "threshold": roi_item.get("Threshold", 0.6),
                    "is_selected": True,
                    # 특징점 기반 매칭 옵션 (기본값 사용, 필요시 DB에서 파라미터로 받을 수 있음)
                    "feature_detector": roi_item.get("FeatureDetector", "ORB"),
                    "min_match_count": roi_item.get("MinMatchCount", 8),
                    "min_inlier_ratio": roi_item.get("MinInlierRatio", 0.2),
                    "ransac_threshold": roi_item.get("RansacThreshold", 10.0),
                    "use_template_verification": roi_item.get("UseTemplateVerification", True),
                    "verification_threshold": roi_item.get("VerificationThreshold", 0.7),
                    "verification_method": roi_item.get("VerificationMethod", "TM_CCORR_NORMED")
                })

    payload = {
        "inspection_id": items[0].inspection_id if items else 0,
        "template_image_path": template_image_path or "",
        "test_image_path": test_image_path or "",
        "roi_settings": roi_settings,
        "parameters": None
    }

    try:
        print(f"[call_sliding_checker] [cid={correlation_id}] POST {service_url} roi_count={len(roi_settings)}")
        response = await client.post(service_url, json=payload, timeout=30.0, headers={"X-Correlation-ID": correlation_id, "X-Sequence-Index": str(seq_index)})
        response.raise_for_status()
        result = response.json()
        print(f"[call_sliding_checker] response final_result={result.get('final_result')}")
        if isinstance(result, dict):
            return [result]
        return result
    except httpx.HTTPStatusError as e:
        return [{"inspection_id": info.inspection_id, "final_result": "NG", "roi_results": [], "error": f"서비스 응답 오류: {e.response.status_code}"} for info in items]
    except httpx.RequestError:
        return [{"inspection_id": info.inspection_id, "final_result": "NG", "roi_results": [], "error": f"서비스 호출 실패: {service_url}"} for info in items]


async def run_checkers(test_image_path: Optional[str], inspection_infos: List[tables.InspectionInfo], correlation_id: str = "unknown", seq_index: int = 0):
    """Group inspection_infos by type, discover templates, and call checker services concurrently."""
    seq_index = seq_index + 1  # checker_service는 다음 seq
    logs = []
    
    log_msg = f"[seq={seq_index}] checker_service 진입"
    print(f"[checker_service] [cid={correlation_id}] {log_msg}")
    logs.append(log_msg)
    
    # 전체 inspection_infos에서 template_image_path를 헬퍼로 탐색
    global_template_image_path = ins_helpers.get_template_image_path(inspection_infos)
    if global_template_image_path:
        log_msg = f"[seq={seq_index}] 템플릿 경로 발견"
        print(f"[checker_service] [cid={correlation_id}] {log_msg}")
        logs.append(log_msg)

    # 검사 타입별로 그룹화
    tasks_by_type = {}
    for info in inspection_infos:
        tasks_by_type.setdefault(info.inspection_type, []).append(info)
    
    print(f"[검사 잘 들어가있나?] {tasks_by_type}")

    # 위치 보정 먼저 실행 (선택에 따라 v2 또는 v1 단독 호출)
    alignment_offset = None
    # 사용자가 선택한 검사 항목에 따라 분리해서 꺼냄
    alignment_items_v2 = tasks_by_type.pop("image_alignment2", [])
    alignment_items = tasks_by_type.pop("image_alignment", [])

    async with httpx.AsyncClient() as client:
        # 1) 사용자가 image_alignment2를 지정한 경우 -> v2만 호출
        if alignment_items_v2 and test_image_path and global_template_image_path:
            log_msg = f"[seq={seq_index}] image_alignment2 호출 (위치 보정 - v2)\n[위치보정 정보] {alignment_items_v2}, 검사용 : {test_image_path}, 기준이미지 : {global_template_image_path}"
            print(f"[checker_service] [cid={correlation_id}] {log_msg}")
            logs.append(log_msg)

            alignment_result = await call_alignment_service_v2(
                client,
                alignment_items_v2[0],
                global_template_image_path,
                test_image_path,
                correlation_id
            )

            print(f"[위치보정 반환값 확인용] result : {alignment_result}")

            if alignment_result:
                alignment_offset = {
                    "dx": alignment_result.get("dx", 0),
                    "dy": alignment_result.get("dy", 0),
                    "rotation_deg": alignment_result.get("rotation_deg", 0),
                    "center_x": alignment_result.get("center_x", 0),
                    "center_y": alignment_result.get("center_y", 0),
                }
                log_msg = f"[seq={seq_index}] 위치 보정(v2) 완료: dx={alignment_offset['dx']:.2f}, dy={alignment_offset['dy']:.2f}, rot={alignment_offset['rotation_deg']:.2f}"
                print(f"[checker_service] [cid={correlation_id}] {log_msg}")
                logs.append(log_msg)
            else:
                log_msg = f"[seq={seq_index}] 위치 보정(v2) 실패 또는 건너뜀"
                print(f"[checker_service] [cid={correlation_id}] {log_msg}")
                logs.append(log_msg)

        # 2) 사용자가 image_alignment(v1)를 지정한 경우 -> v1만 호출
        elif alignment_items and test_image_path and global_template_image_path:
            log_msg = f"[seq={seq_index}] image_alignment 호출 (위치 보정 - v1)"
            print(f"[checker_service] [cid={correlation_id}] {log_msg}")
            logs.append(log_msg)

            alignment_result = await call_alignment_service(
                client,
                alignment_items[0],
                global_template_image_path,
                test_image_path,
                correlation_id
            )

            if alignment_result and alignment_result.get("success"):
                alignment_offset = {
                    "dx": alignment_result.get("dx", 0),
                    "dy": alignment_result.get("dy", 0),
                    "rotation_deg": alignment_result.get("rotation_deg", 0),
                    "center_x": alignment_result.get("center_x", 0),
                    "center_y": alignment_result.get("center_y", 0),
                }
                log_msg = f"[seq={seq_index}] 위치 보정(v1) 완료: dx={alignment_offset['dx']:.2f}, dy={alignment_offset['dy']:.2f}"
                print(f"[checker_service] [cid={correlation_id}] {log_msg}")
                logs.append(log_msg)
            else:
                log_msg = f"[seq={seq_index}] 위치 보정(v1) 실패 또는 건너뜀"
                print(f"[checker_service] [cid={correlation_id}] {log_msg}")
                logs.append(log_msg)

    tasks = []

    async def _immediate_error(items, message: str):
        await asyncio.sleep(0)
        return [{"inspection_id": it.inspection_id, "final_result": "NG", "roi_results": [], "error": message} for it in items]

    async with httpx.AsyncClient() as client:
        for inspection_type, items in tasks_by_type.items():
            # 그룹 내부에서 템플릿을 찾고, 없으면 전체에서 찾은 global_template_image_path 사용
            template_image_path = None
            for it in items:
                if it.parameters:
                    try:
                        params = it.parameters if isinstance(it.parameters, dict) else json.loads(it.parameters) if isinstance(it.parameters, str) else {}
                        template_image_path = params.get("TemplateImagePath") or params.get("template_image_path")
                        if template_image_path:
                            break
                    except Exception:
                        continue

            if "pattern" in (inspection_type or "").lower():
                use_template = template_image_path or global_template_image_path
                if not use_template:
                    tasks.append(_immediate_error(items, "패턴 검사용 템플릿 이미지 경로가 설정되지 않았습니다."))
                else:
                    service_url = "http://pattern_checker:8000/inspect"
                    if not test_image_path:
                        tasks.append(_immediate_error(items, "테스트 이미지 경로(test_image_path)가 제공되지 않았습니다."))
                    else:
                        log_msg = f"[seq={seq_index}] pattern_checker 호출"
                        print(f"[checker_service] [cid={correlation_id}] {log_msg}")
                        logs.append(log_msg)
                        tasks.append(call_pattern_checker_service(client, service_url, items, template_image_path=use_template, test_image_path=test_image_path, correlation_id=correlation_id, seq_index=seq_index, alignment_offset=alignment_offset))

            elif "bright" in (inspection_type or "").lower():
                service_url = "http://brightness_checker:8000/inspect"
                if not test_image_path:
                    tasks.append(_immediate_error(items, "테스트 이미지 경로(test_image_path)가 제공되지 않았습니다."))
                else:
                    log_msg = f"[seq={seq_index}] brightness_checker 호출"
                    print(f"[checker_service] [cid={correlation_id}] {log_msg}")
                    logs.append(log_msg)
                    tasks.append(call_brightness_checker_service(client, service_url, items, test_image_path, correlation_id=correlation_id, seq_index=seq_index, alignment_offset=alignment_offset))
            
            elif "saturation" in (inspection_type or "").lower():
                service_url = "http://saturation_checker:8000/inspect"
                if not test_image_path:
                    tasks.append(_immediate_error(items, "테스트 이미지 경로(test_image_path)가 제공되지 않았습니다."))
                else:
                    log_msg = f"[seq={seq_index}] saturation_checker 호출"
                    print(f"[checker_service] [cid={correlation_id}] {log_msg}")
                    logs.append(log_msg)
                    tasks.append(call_saturation_checker_service(client, service_url, items, test_image_path, correlation_id=correlation_id, seq_index=seq_index, alignment_offset=alignment_offset))

            elif "sliding" in (inspection_type or "").lower():
                use_template = template_image_path or global_template_image_path
                if not use_template:
                    tasks.append(_immediate_error(items, "슬라이딩 검사용 템플릿 이미지 경로가 설정되지 않았습니다."))
                else:
                    # 특징점 기반 검사 사용 (회전 대응)
                    service_url = "http://sliding_checker:8000/inspect/feature-based"
                    if not test_image_path:
                        tasks.append(_immediate_error(items, "테스트 이미지 경로(test_image_path)가 제공되지 않았습니다."))
                    else:
                        log_msg = f"[seq={seq_index}] feature_based_checker 호출 (회전 대응)"
                        print(f"[checker_service] [cid={correlation_id}] {log_msg}")
                        logs.append(log_msg)
                        tasks.append(call_sliding_checker_service(client, service_url, items, template_image_path=use_template, test_image_path=test_image_path, correlation_id=correlation_id, seq_index=seq_index))

        results_from_checkers = await asyncio.gather(*tasks) if tasks else []

    log_msg = f"[seq={seq_index}] checker_service 완료"
    print(f"[checker_service] [cid={correlation_id}] {log_msg}")
    logs.append(log_msg)
    
    return results_from_checkers, logs
