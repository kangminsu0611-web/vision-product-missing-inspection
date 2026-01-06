import json
import asyncio
import httpx
from typing import List, Optional
import tables
from services import inspection_helpers as ins_helpers


async def call_checker_service(client: httpx.AsyncClient, service_url: str, items: List[tables.InspectionInfo], template_image_path: Optional[str] = None, test_image_path: Optional[str] = None, correlation_id: str = "unknown", seq_index: int = 0):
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
                    roi_settings.append({
                        "roi_id": None,
                        "name": roi_data.get("Name", ""),
                        "x": roi_data.get("X", 0),
                        "y": roi_data.get("Y", 0),
                        "width": roi_data.get("W", 0),
                        "height": roi_data.get("H", 0),
                        "ok_min": roi_item.get("MinScore"),
                        "ok_max": roi_item.get("MaxScore"),
                        "threshold": roi_item.get("Threshold"),
                        "is_selected": True
                    })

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
                        tasks.append(call_checker_service(client, service_url, items, template_image_path=use_template, test_image_path=test_image_path, correlation_id=correlation_id, seq_index=seq_index))

            elif "bright" in (inspection_type or "").lower():
                service_url = "http://brightness_checker:8000/inspect"
                if not test_image_path:
                    tasks.append(_immediate_error(items, "테스트 이미지 경로(test_image_path)가 제공되지 않았습니다."))
                else:
                    log_msg = f"[seq={seq_index}] brightness_checker 호출"
                    print(f"[checker_service] [cid={correlation_id}] {log_msg}")
                    logs.append(log_msg)
                    tasks.append(call_checker_service(client, service_url, items, None, test_image_path, correlation_id=correlation_id, seq_index=seq_index))

        results_from_checkers = await asyncio.gather(*tasks) if tasks else []

    log_msg = f"[seq={seq_index}] checker_service 완료"
    print(f"[checker_service] [cid={correlation_id}] {log_msg}")
    logs.append(log_msg)
    
    return results_from_checkers, logs
