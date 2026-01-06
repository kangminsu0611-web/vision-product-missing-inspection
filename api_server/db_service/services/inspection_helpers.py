from typing import List, Optional
import json
import tables


def get_template_image_path(inspection_infos: List[tables.InspectionInfo]) -> Optional[str]:
    """InspectionInfo 목록에서 템플릿(기준) 이미지 경로를 찾아 반환합니다.

    - `TemplateImagePath` 또는 `template_image_path` 키를 순서대로 확인합니다.
    - 대소문자 구분 없이 `inspection_type`이 'image'인 항목을 우선 탐색합니다.
    - 없으면 None 반환.
    """
    try:
        for info in inspection_infos:
            try:
                if not info or not getattr(info, "inspection_type", None):
                    continue
                if str(info.inspection_type).lower() != "image":
                    continue
                params = info.parameters if isinstance(info.parameters, dict) else json.loads(info.parameters) if isinstance(info.parameters, str) else {}
                template = params.get("TemplateImagePath") or params.get("template_image_path")
                if template:
                    print(f"[get_template_image_path] found template: {template}")
                    return template
            except Exception:
                continue
        # fallback: scan any info for template fields
        for info in inspection_infos:
            try:
                params = info.parameters if isinstance(info.parameters, dict) else json.loads(info.parameters) if isinstance(info.parameters, str) else {}
                template = params.get("TemplateImagePath") or params.get("template_image_path")
                if template:
                    print(f"[get_template_image_path] found template (fallback): {template}")
                    return template
            except Exception:
                continue
    except Exception:
        pass
    return None
