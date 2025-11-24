# 공통 기능을 위한 헬퍼 파일
import httpx
import json
from fastapi import HTTPException

# =======================================================================
# 공통 함수 및 변수 utils로 묶어서 관리
# 요청 및 오류 처리하는 공통 함수도 여기서 정리해주기
# =======================================================================


# 도커 컨테이너 목록 (호출 경로)
SERVICE_REGISTRY = {
    "pattern" : "http://pattern_checker:8000",          # 패턴 검사 컨테이너
    "brightness" : "http://brightness_checker:8000",    # 명도 검사 컨테이너
    "database": "http://db_service:8000"                # DB 관리 컨테이너
}


# --- 포워딩 형식 ---
async def forward_request(
    client: httpx.AsyncClient, 
    service: str, 
    method: str, 
    path: str, 
    json_data: dict = None, 
    params: dict = None
):
    """
    내부 서비스로 요청을 전달하고 오류를 처리하는 공통 함수
    """
    service_url = f"{SERVICE_REGISTRY[service]}{path}"
    
    # 메서드별 요청 처리. 에러 처리는 공통
    try:
        if   method == "GET":
            response = await client.get(service_url, params=params)
        elif method == "POST":
            response = await client.post(service_url, json=json_data, params=params)
        elif method == "PUT":
            response = await client.put(service_url, json=json_data, params=params)
        elif method == "DELETE":
            response = await client.delete(service_url, params=params)
        else:
            raise HTTPException(status_code=405, detail="해당 메서드는 지원하지 않습니다.")

        response.raise_for_status()
        return response.json()

    except httpx.HTTPStatusError as e:
        try:
            detail = e.response.json().get("detail", "내부 서비스 오류")
        except json.decoder.JSONDecodeError:
            detail = e.response.text
        raise HTTPException(status_code=e.response.status_code, detail=detail)
    except httpx.RequestError as e:
        raise HTTPException(status_code=503, detail=f"{service} 서비스({e.request.url}) 호출 실패")