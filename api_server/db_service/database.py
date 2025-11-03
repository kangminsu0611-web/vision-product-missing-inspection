import os
from sqlalchemy.ext.declarative import declarative_base
from sqlalchemy.orm import sessionmaker
from sqlalchemy import create_engine


# DB 생성할 경로 지정 -> docker에서 관리되는 폴더 의미함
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
    db = SessionLocal()     # 통신에 사용할 세션 생성 (호출한 API에)
    try:
        yield db            # DB 작업 수행까지 기다림
    finally:
        db.close()          # DB 작업 수행이 종료되면 세션 닫음