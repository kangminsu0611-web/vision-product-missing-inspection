from typing import List
from fastapi import APIRouter
import httpx

from common import schemas
from proxy_utils import forward_request


router = APIRouter(prefix="/recipes", tags=["Proxy - Recipes"])


