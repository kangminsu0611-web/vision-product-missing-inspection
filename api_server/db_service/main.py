from fastapi import FastAPI, Depends, HTTPException
from contextlib import asynccontextmanager # FastAPI 앱 생명주기 관리
# sqlalchemy : 파이썬으로 DB 조작하기 위한 ORM 라이브러리
from sqlalchemy import text
from database import engine, Base, get_db
from sqlalchemy.orm import Session

from routers import models_api, recipes_api, results_api, runs_api, infos_api, parts_api, summaries_api, rois_api

# 프로그램의 생명주기 간 실행할 명령어들 관리
@asynccontextmanager
async def lifespan(app: FastAPI):
    # 앱이 시작될 때 실행할 코드
    Base.metadata.create_all(bind=engine) # Base에 저장된 모든 테이블들을(metadata) DB에 생성함 : bind=engine은 어떤 DB에 연결할지 지정
    print("✅ DB 서비스: 데이터베이스 테이블 생성 완료!")
    yield


app = FastAPI(lifespan=lifespan)


# 프록시 API 라우팅
app.include_router(models_api.router)       # 모델 테이블 관련 API
app.include_router(recipes_api.router)      # 레시피 테이블 관련 API
app.include_router(results_api.router)      # 검사 결과 테이블 관련 API
app.include_router(runs_api.router)         # 실행 기록 테이블 관련 API
app.include_router(infos_api.router)        # 검사 정보 테이블 관련 API
app.include_router(parts_api.router)        # 부품 테이블 관련 API
app.include_router(summaries_api.router)    # 결과 집계 테이블 관련 API
app.include_router(rois_api.router)         # ROI 설정 테이블 관련 API


# --------   라우팅 (연결 테스트용)   ---------
@app.get("/")
def read_root(db: Session = Depends(get_db)):
    """데이터베이스 연결 상태 확인"""
    try:
        # 가장 간단한 쿼리를 실행하여 실제 연결을 테스트합니다.
        db.execute(text("SELECT 1"))
        print("✅ DB 서비스: 헬스 체크 성공!")
        return {"status": "ok", "message": "Database connection is healthy."}
    except Exception as e:
        print(f"❌ DB 서비스: 헬스 체크 실패! - {e}")
        # 연결 실패 시 503 Service Unavailable 에러를 반환합니다.
        raise HTTPException(status_code=503, detail="Database connection failed.")