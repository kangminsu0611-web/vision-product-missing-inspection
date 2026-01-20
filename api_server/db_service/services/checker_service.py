import json
import asyncio
import httpx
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


def apply_offset_to_roi_settings(roi_settings: list, dx: float, dy: float, rotation_deg: float = 0.0, center_x: float = 0.0, center_y: float = 0.0) -> list:
    """ROI 좌표에 offset 적용 (회전 포함)"""
    import math
    
    adjusted = []
    for roi in roi_settings:
        new_roi = roi.copy()
        
        if abs(rotation_deg) < 0.001:
            # 회전 없으면 단순 이동
            new_roi["x"] = roi["x"] + dx
            new_roi["y"] = roi["y"] + dy
        else:
            # 회전 있으면 중심점 기준 회전 후 이동
            rad = math.radians(rotation_deg)
            cos_r = math.cos(rad)
            sin_r = math.sin(rad)
            
            rx = roi["x"] - center_x
            ry = roi["y"] - center_y
            
            new_x = rx * cos_r - ry * sin_r + center_x + dx
            new_y = rx * sin_r + ry * cos_r + center_y + dy
            
            new_roi["x"] = new_x
            new_roi["y"] = new_y
        
        adjusted.append(new_roi)
    
    return adjusted


async def call_checker_service(client: httpx.AsyncClient, service_url: str, items: List[tables.InspectionInfo], template_image_path: Optional[str] = None, test_image_path: Optional[str] = None, correlation_id: str = "unknown", seq_index: int = 0, alignment_offset: Optional[dict] = None):
    """내부에서 사용하는 검사 서비스 호출 헬퍼(패턴/명암 공통)"""
    # payload 생성
    if "pattern_checker" in service_url:
        roi_settings = []
        for item in items:
            if item.parameters:
                params = item.parameters if isinstance(item.parameters, dict) else json.loads(item.parameters) if isinstance(item.parameters, str) else {}
                roi_list = params.get("RoiList", [])
                for roi_item in roi_list:
                    roi_data = roi_item.get("Roi", {})
                    # 원본 좌표 저장
                    orig_x = roi_data.get("X", 0)
                    orig_y = roi_data.get("Y", 0)
                    orig_w = roi_data.get("W", 0)
                    orig_h = roi_data.get("H", 0)
                    
                    roi_settings.append({
                        "roi_id": None,
                        "name": roi_data.get("Name", ""),
                        "x": orig_x,
                        "y": orig_y,
                        "width": orig_w,
                        "height": orig_h,
                        # 원본 좌표도 함께 저장 (템플릿 추출용)
                        "orig_x": orig_x,
                        "orig_y": orig_y,
                        "orig_width": orig_w,
                        "orig_height": orig_h,
                        "ok_min": roi_item.get("MinScore"),
                        "ok_max": roi_item.get("MaxScore"),
                        "threshold": roi_item.get("Threshold"),
                        "is_selected": True
                    })
        
        # 위치 보정 offset 적용 (x, y만 변경, orig_x, orig_y는 유지)
        if alignment_offset:
            roi_settings = apply_offset_to_roi_settings(
                roi_settings,
                alignment_offset.get("dx", 0),
                alignment_offset.get("dy", 0),
                alignment_offset.get("rotation_deg", 0),
                alignment_offset.get("center_x", 0),
                alignment_offset.get("center_y", 0)
            )
            print(f"[call_checker] [cid={correlation_id}] ROI에 위치 보정 적용: dx={alignment_offset.get('dx')}, dy={alignment_offset.get('dy')}")

        payload = {
            "inspection_id": items[0].inspection_id if items else 0,
            "template_image_path": template_image_path or "",
            "test_image_path": test_image_path or "",
            "roi_settings": roi_settings,
            "parameters": None
        }
    else:
        roi_settings = []
        for item in items:
            if item.parameters:
                params = item.parameters if isinstance(item.parameters, dict) else json.loads(item.parameters) if isinstance(item.parameters, str) else {}
                roi_list = params.get("RoiList", [])
                for roi_item in roi_list:
                    roi_data = roi_item.get("Roi", {})
                    roi_settings.append({
                        "roi_id": None,
                        "name": roi_data.get("Name", ""),
                        "x": roi_data.get("X", 0),
                        "y": roi_data.get("Y", 0),
                        "width": roi_data.get("W", 0),
                        "height": roi_data.get("H", 0),
                        "rgb_min": roi_item.get("RgbMin", 0.0),
                        "rgb_max": roi_item.get("RgbMax", 60.0),
                        "is_selected": True
                    })
        
        # 위치 보정 offset 적용
        if alignment_offset:
            roi_settings = apply_offset_to_roi_settings(
                roi_settings,
                alignment_offset.get("dx", 0),
                alignment_offset.get("dy", 0),
                alignment_offset.get("rotation_deg", 0),
                alignment_offset.get("center_x", 0),
                alignment_offset.get("center_y", 0)
            )
            print(f"[call_checker] [cid={correlation_id}] ROI에 위치 보정 적용: dx={alignment_offset.get('dx')}, dy={alignment_offset.get('dy')}")

        payload = {
            "inspection_id": items[0].inspection_id if items else 0,
            "test_image_path": test_image_path or "",
            "roi_settings": roi_settings,
            "parameters": None
        }

    try:
        # Debug: print payload summary to help trace missing ROI issues
        try:
            sample_rois = payload.get("roi_settings", [])[:5]
            print(f"[call_checker] [cid={correlation_id}] POST {service_url} inspection_id={payload.get('inspection_id')} template={payload.get('template_image_path')} test_image={payload.get('test_image_path')} roi_count={len(payload.get('roi_settings', []))}")
            print(f"[call_checker] [cid={correlation_id}] roi_sample={sample_rois}")
        except Exception:
            pass

        response = await client.post(service_url, json=payload, timeout=30.0, headers={"X-Correlation-ID": correlation_id, "X-Sequence-Index": str(seq_index)})
        response.raise_for_status()
        result = response.json()
        # Debug: 출력된 응답의 샘플(첫 항목의 roi_results 및 score 확인)
        try:
            if isinstance(result, dict):
                sample = result
            else:
                sample = result[0] if len(result) > 0 else result
            print(f"[call_checker] response_sample_inspection_id={sample.get('inspection_id')} final_result={sample.get('final_result')}")
            roi_rs = sample.get('roi_results', [])
            if roi_rs:
                first_roi = roi_rs[0]
                print(f"[call_checker] first_roi name={first_roi.get('name')} score={first_roi.get('score')} position={first_roi.get('position')}")
            else:
                print(f"[call_checker] roi_results empty")
        except Exception:
            pass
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

    # 위치 보정 먼저 실행 (있는 경우)
    alignment_offset = None
    alignment_items = tasks_by_type.pop("image_alignment", []) or tasks_by_type.pop("alignment", [])
    
    async with httpx.AsyncClient() as client:
        if alignment_items and test_image_path and global_template_image_path:
            log_msg = f"[seq={seq_index}] image_alignment 호출 (위치 보정)"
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
                log_msg = f"[seq={seq_index}] 위치 보정 완료: dx={alignment_offset['dx']:.2f}, dy={alignment_offset['dy']:.2f}"
                print(f"[checker_service] [cid={correlation_id}] {log_msg}")
                logs.append(log_msg)
            else:
                log_msg = f"[seq={seq_index}] 위치 보정 실패 또는 건너뜀"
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
                        tasks.append(call_checker_service(client, service_url, items, template_image_path=use_template, test_image_path=test_image_path, correlation_id=correlation_id, seq_index=seq_index, alignment_offset=alignment_offset))

            elif "bright" in (inspection_type or "").lower():
                service_url = "http://brightness_checker:8000/inspect"
                if not test_image_path:
                    tasks.append(_immediate_error(items, "테스트 이미지 경로(test_image_path)가 제공되지 않았습니다."))
                else:
                    log_msg = f"[seq={seq_index}] brightness_checker 호출"
                    print(f"[checker_service] [cid={correlation_id}] {log_msg}")
                    logs.append(log_msg)
                    tasks.append(call_checker_service(client, service_url, items, None, test_image_path, correlation_id=correlation_id, seq_index=seq_index, alignment_offset=alignment_offset))

        results_from_checkers = await asyncio.gather(*tasks) if tasks else []

    log_msg = f"[seq={seq_index}] checker_service 완료"
    print(f"[checker_service] [cid={correlation_id}] {log_msg}")
    logs.append(log_msg)
    
    return results_from_checkers, logs
