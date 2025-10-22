from fastapi import FastAPI, Depends, HTTPException
from contextlib import asynccontextmanager # FastAPI 앱 생명주기 관리
# sqlalchemy : 파이썬으로 DB 조작하기 위한 ORM 라이브러리
from sqlalchemy import create_engine, Column, Integer, String, Float, text
from sqlalchemy.orm import Session, sessionmaker
from sqlalchemy.ext.declarative import declarative_base
import os

##### DB 생성부터 조작, 관리 코드 작성

# DB 생성할 경로 지정
DATABASE_URL = "sqlite:///./data/vision_system.db"
os.makedirs("./data", exist_ok=True) # 폴더가 없으면 생성


''' 아래는 SQLAlchemy의 DB 사용을 위한 규칙임 '''
engine = create_engine( # 컨넥션 풀 생성 : 동시성 처리로 처리 효율 높임
    DATABASE_URL, connect_args={"check_same_thread": False} # 여러 작업 동시 접근 허용
)
# 클라이언트와 통신할 세션 생성
SessionLocal = sessionmaker(autocommit=False, autoflush=False, bind=engine) # autocommit은 False로 무조건 지정! - True는 rollback 안됨
Base = declarative_base() # 연결된 DB의 모든 테이블을 관리


def get_db():
    db = SessionLocal()
    try:
        yield db
    finally:
        db.close()


class InspectionConfig(Base):   # 테이블 상세 구조 **(임시 테이블임 스키마 작성하고 수정하기)
    __tablename__ = "inspection_configs"
    id = Column(Integer, primary_key=True, index=True)
    name = Column(String, unique=True, index=True, nullable=False)


@asynccontextmanager
async def lifespan(app: FastAPI):
    # 앱이 시작될 때 실행할 코드
    Base.metadata.create_all(bind=engine) # Base에 저장된 모든 테이블들을(metadata) DB에 생성함 : bind=engine은 어떤 DB에 연결할지 지정
    print("✅ DB 서비스: 데이터베이스 테이블 생성 완료!")
    yield


app = FastAPI(lifespan=lifespan)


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