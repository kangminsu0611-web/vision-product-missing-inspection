from fastapi import FastAPI, HTTPException
from pydantic import BaseModel
import httpx
from api_routers import models_proxy, recipes_proxy, parts_proxy, results_proxy, runs_proxy, summaries_proxy, infos_proxy

# /app 기준으로 경로 지정 -> 기본 root폴더는 api_gateway


app = FastAPI()

# C# 클라이언트로부터 이미지 받아옴 (문자열 형태로 인코딩)
class ImageData(BaseModel):
    image: str


# 도커 컨테이너 목록 (호출 경로)
SERVICE_REGISTRY = {
    "pattern" : "http://pattern_checker:8000",
    "brightness" : "http://brightness_checker:8000",
    "database": "http://db_service:8000"
}


app.include_router(models_proxy.router)
app.include_router(recipes_proxy.router)
app.include_router(parts_proxy.router)
app.include_router(infos_proxy.router)
app.include_router(runs_proxy.router)
app.include_router(results_proxy.router)
app.include_router(summaries_proxy.router)


# ------------------ TEST용 엔드포인트 --------------------
@app.get("/") # 게이트웨이 연결 테스트용 엔드포인트
async def read_root():
    return {"Hello": "gateway"}

@app.get("/inspections/{inspection_name}")
async def run_single_inspection(inspection_name: str):
    if inspection_name not in SERVICE_REGISTRY:
        raise HTTPException(status_code=404, detail=f"'{inspection_name}'검사를 찾을 수 없습니다.")
    
    service_url = SERVICE_REGISTRY[inspection_name]
    print(f"GATEWAY: 핑 테스트 요청 -> '{service_url}' 호출")

    try:
        async with httpx.AsyncClient() as client:
            response = await client.get(service_url)
            response.raise_for_status()
            return response.json()
    except httpx.RequestError:
        raise HTTPException(status_code=503, detail=f"'{inspection_name}' 서비스에 접속할 수 없습니다.")
    

@app.get("/configs")
async def access_database():

    service_statuses = {"api_gateway": "ok"}

    try:
        # 내부망으로 DB 서비스의 응답 테스트 엔드포인트를 호출
        async with httpx.AsyncClient(timeout=5.0) as client:
            print(f"GATEWAY: DB 서비스 헬스 체크 중...")
            response = await client.get(f"{SERVICE_REGISTRY['database']}")
            response.raise_for_status() # 200 OK가 아니면 에러 발생
            service_statuses["database"] = "ok"
            
    except httpx.RequestError:
        service_statuses["database"] = "Fail"
        raise HTTPException(status_code=503, detail=service_statuses)
    
    print("✅ GATEWAY: 모든 서비스 정상 확인!")
    return {"status": "success", "services": service_statuses}
# ------------------------------------------------------------