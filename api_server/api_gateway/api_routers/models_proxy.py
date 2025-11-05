from typing import List
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(prefix="/models", tags=["Proxy - Models"])



# =======================================================================
# 테이블 별 게이트웨이 프록시 생성해주고 모듈화 진행
# 다 작성 후 라이브러리 정리하기.
# 공통 함수는 utils로 따로 빼서 관리
# DB 라우터랑 게이트웨이 라우터랑 1:1로 매핑해주기
# 스키마는 절대경로로 불러온다.
# =======================================================================



