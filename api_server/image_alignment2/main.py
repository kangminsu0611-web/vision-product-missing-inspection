from fastapi import FastAPI, HTTPException, UploadFile, File, Form
from pydantic import BaseModel
from typing import List, Optional, Dict, Any
import numpy as np
import cv2
import json
import os
import uuid
from alignment_core import find_alignment_orb, crop_rotated_roi, AlignmentResult

app = FastAPI(title="Image Alignment Service (v2)")


def read_image_from_upload(upload: UploadFile) -> Optional[np.ndarray]:
    try:
        data = upload.file.read()
        arr = np.frombuffer(data, np.uint8)
        img = cv2.imdecode(arr, cv2.IMREAD_COLOR)
        return img
    except Exception:
        return None


def read_image_from_path(path: str) -> Optional[np.ndarray]:
    try:
        img = cv2.imread(path, cv2.IMREAD_COLOR)
        return img
    except Exception:
        return None


def ensure_results_dir():
    out_dir = os.path.join(os.path.dirname(__file__), "results")
    os.makedirs(out_dir, exist_ok=True)
    return out_dir


def save_annotated(image: np.ndarray, points: List[Dict[str, Any]]) -> str:
    out_dir = ensure_results_dir()
    vis = image.copy()
    for p in points:
        x = int(p.get("x", 0))
        y = int(p.get("y", 0))
        cv2.circle(vis, (x, y), 8, (0, 255, 0), 2)
    fname = f"align_result_{uuid.uuid4().hex[:8]}.png"
    fpath = os.path.join(out_dir, fname)
    cv2.imwrite(fpath, vis)
    return fpath


class FiducialMark(BaseModel): # 기준점
    template_x: int                  # 템플릿 좌표 영역
    template_y: int
    template_w: int
    template_h: int
    search_x: Optional[int] = None   # 검색 좌표 영역
    search_y: Optional[int] = None
    search_w: Optional[int] = None
    search_h: Optional[int] = None


class AlignResponse(BaseModel):
    success: bool
    dx: float
    dy: float
    rotation_deg: float
    confidence: float
    found_points: List[Dict[str, int]]
    annotated_image_path: Optional[str] = None


class AlignmentRequest(BaseModel):
    template_image_path: str
    test_image_path: str
    fiducial_marks: List[FiducialMark]


@app.get("/")
async def root():
    return {"service": "image_alignment_ver2", "status": "running"}


@app.post("/align/upload", response_model=AlignResponse)
async def align_upload(
    template: UploadFile = File(...),
    test: UploadFile = File(...),
    fiducial_marks: Optional[str] = Form(None)  # JSON string
):
    """
    업로드된 파일로 위치보정 수행
    - template, test: 이미지 파일
    - fiducial_marks: 선택적 JSON 문자열 (리스트)
    """
    try:
        template_img = read_image_from_upload(template)
        test_img = read_image_from_upload(test)
        if template_img is None or test_img is None:
            raise HTTPException(status_code=400, detail="이미지를 읽을 수 없습니다")

        # 그레이스케일 변환 (alignment_core 입력은 색상 이미지도 허용)
        # find_alignment_orb 내부에서 적절히 처리

        marks = []
        if fiducial_marks:
            try:
                marks = json.loads(fiducial_marks)
            except Exception:
                marks = []

        # 실행
        align_res = find_alignment_orb(test_img, template_img)

        found_points = []
        annotated_path = None
        if align_res.success:
            # 결과 이미지(간단 표시) 저장
            annotated_path = save_annotated(test_img, found_points if found_points else [])

        return AlignResponse(
            success=align_res.success,
            dx=float(align_res.dx),
            dy=float(align_res.dy),
            rotation_deg=float(align_res.rotation_deg),
            confidence=float(align_res.confidence),
            found_points=found_points,
            annotated_image_path=annotated_path
        )

    except HTTPException:
        raise
    except Exception as e:
        raise HTTPException(status_code=500, detail=str(e))


@app.post("/align/paths", response_model=AlignResponse)
async def align_paths(req: AlignmentRequest):
    """
    경로 기반 호출: template_image_path, test_image_path, optional fiducial_marks
    """
    try:
        if not req.template_image_path or not req.test_image_path:
            raise HTTPException(status_code=400, detail="경로 정보가 누락되었습니다.")

        template_img = read_image_from_path(req.template_image_path)
        test_img = read_image_from_path(req.test_image_path)
        if template_img is None or test_img is None:
            raise HTTPException(status_code=400, detail="이미지 파일을 열 수 없습니다")

        if not req.fiducial_marks:
             raise HTTPException(status_code=400, detail="기준점(Fiducial Marks) 정보가 없습니다.")
        
        marks = req.fiducial_marks[0]

        # ★ 핵심: DB/설정에서 가져온 '원래 템플릿의 위치'
        saved_tmpl_x = marks.template_x 
        saved_tmpl_y = marks.template_y

        align_res = find_alignment_orb(
            test_img=test_img,
            template_img=template_img,
            offset_x=saved_tmpl_x,
            offset_y=saved_tmpl_y,
            min_match_count=10
            )

        found_points = []

        # 만약 템플릿-기준점 매칭을 통한 좌표 추출 로직이 필요하면 여기서 추가
        annotated_path = None
        if align_res.success and align_res.matched_points:
            for pt in align_res.matched_points:
                found_points.append({
                    "x": int(pt[0]), 
                    "y": int(pt[1])
                })

        # 결과 이미지 저장
        annotated_path = None
        if align_res.success:
            annotated_path = save_annotated(test_img, found_points)

        try:
            return AlignResponse(
                success=align_res.success,
                dx=float(align_res.dx),
                dy=float(align_res.dy),
                rotation_deg=float(align_res.rotation_deg),
                confidence=float(align_res.confidence),
                found_points=found_points,
                annotated_image_path=annotated_path
            )
        except Exception as e:
            print(f"[CRITICAL] 결과 직렬화 에러: {e}")
            raise HTTPException(status_code=500, detail=f"결과 패키징 에러: {str(e)}")

    except HTTPException:
        raise
    except Exception as e:
        raise HTTPException(status_code=500, detail=str(e))


class ROITransformRequest(BaseModel):
    x: int
    y: int
    w: int
    h: int
    dx: float
    dy: float
    rotation_deg: float = 0.0
    pivot_x: Optional[int] = None
    pivot_y: Optional[int] = None


class ROITransformResponse(BaseModel):
    new_x: int
    new_y: int
    new_w: int
    new_h: int


@app.post("/transform-roi", response_model=ROITransformResponse)
async def transform_roi(req: ROITransformRequest):
    # 이 서비스는 crop_rotated_roi를 사용하지 않고, 단순한 좌표 변환을 반환
    pivot = None
    if req.pivot_x is not None and req.pivot_y is not None:
        pivot = (req.pivot_x, req.pivot_y)

    # apply simple offset + rotation around pivot
    new_x = req.x + req.dx
    new_y = req.y + req.dy

    if abs(req.rotation_deg) > 0.01 and pivot is not None:
        rad = np.radians(req.rotation_deg)
        cos_a = float(np.cos(rad))
        sin_a = float(np.sin(rad))
        px, py = pivot

        cx = new_x + req.w / 2.0
        cy = new_y + req.h / 2.0

        new_cx = cos_a * (cx - px) - sin_a * (cy - py) + px
        new_cy = sin_a * (cx - px) + cos_a * (cy - py) + py

        new_x = new_cx - req.w / 2.0
        new_y = new_cy - req.h / 2.0

    return ROITransformResponse(new_x=int(new_x), new_y=int(new_y), new_w=req.w, new_h=req.h)


@app.post("/transform-rois-batch")
async def transform_rois_batch(payload: Dict[str, Any]):
    rois = payload.get("rois", [])
    dx = float(payload.get("dx", 0))
    dy = float(payload.get("dy", 0))
    rotation_deg = float(payload.get("rotation_deg", 0))
    pivot_x = payload.get("pivot_x")
    pivot_y = payload.get("pivot_y")

    pivot = (pivot_x, pivot_y) if pivot_x is not None and pivot_y is not None else None

    transformed = []
    for roi in rois:
        new_x = roi["x"] + dx
        new_y = roi["y"] + dy
        w = roi["w"]
        h = roi["h"]
        if abs(rotation_deg) > 0.01 and pivot is not None:
            rad = np.radians(rotation_deg)
            cos_a = float(np.cos(rad))
            sin_a = float(np.sin(rad))
            px, py = pivot
            cx = new_x + w / 2.0
            cy = new_y + h / 2.0
            new_cx = cos_a * (cx - px) - sin_a * (cy - py) + px
            new_cy = sin_a * (cx - px) + cos_a * (cy - py) + py
            new_x = new_cx - w / 2.0
            new_y = new_cy - h / 2.0

        transformed.append({
            "original": roi,
            "transformed": {"x": int(new_x), "y": int(new_y), "w": int(w), "h": int(h)}
        })

    return {"rois": transformed}


@app.get("/health")
async def health_check():
    return {"status": "healthy"}







# from fastapi import FastAPI
# from pydantic import BaseModel
# from typing import List
# import cv2
# import numpy as np
# import os
# import math

# app = FastAPI()

# # [데이터 모델]
# class FiducialMark(BaseModel):
#     name: str
#     template_x: int
#     template_y: int
#     template_w: int
#     template_h: int
#     search_x: int = 0
#     search_y: int = 0
#     search_w: int = 0
#     search_h: int = 0

# class AlignmentRequest(BaseModel):
#     template_image_path: str
#     test_image_path: str
#     fiducial_marks: List[FiducialMark]

# class AlignmentResponse(BaseModel):
#     success: bool
#     dx: float = 0.0
#     dy: float = 0.0
#     rotation_deg: float = 0.0
#     center_x: float = 0.0
#     center_y: float = 0.0
#     confidence: float = 0.0
#     message: str = ""

# def load_image(path: str, color=False):
#     try:
#         if not os.path.exists(path): return None
#         img_array = np.fromfile(path, np.uint8)
#         flags = cv2.IMREAD_COLOR if color else cv2.IMREAD_GRAYSCALE
#         return cv2.imdecode(img_array, flags)
#     except:
#         return None

# # =========================================================================
# # [개발자님 로컬 성공 로직 이식] 
# # =========================================================================
# def run_user_alignment_logic(img_test, img_template, tmpl_x, tmpl_y, tmpl_w, tmpl_h):
#     try:
#         # 1. ORB 생성 (로컬 설정 동일)
#         orb = cv2.ORB_create(nfeatures=2000)

#         # 2. 특징점 검출
#         kp1, des1 = orb.detectAndCompute(img_template, None)
#         kp2, des2 = orb.detectAndCompute(img_test, None)

#         if des1 is None or des2 is None: return None

#         # 3. 매칭
#         bf = cv2.BFMatcher(cv2.NORM_HAMMING, crossCheck=True)
#         matches = bf.match(des1, des2)
#         matches = sorted(matches, key=lambda x: x.distance)
#         good_matches = matches[:20]
        
#         if len(good_matches) < 4: return None

#         # 4. 좌표 추출
#         src_pts = np.float32([kp1[m.queryIdx].pt for m in good_matches]).reshape(-1, 1, 2)
#         dst_pts = np.float32([kp2[m.trainIdx].pt for m in good_matches]).reshape(-1, 1, 2)

#         # 5. 변환 행렬 계산
#         M, inliers = cv2.estimateAffinePartial2D(src_pts, dst_pts)
#         if M is None: return None

#         # 6. 회전각 계산
#         rad = np.arctan2(M[1, 0], M[0, 0])
#         deg = np.degrees(rad)

#         # 7. 이동량 계산 (가장 중요한 부분)
#         # 템플릿의 중심이 테스트 이미지에서 어디로 갔는지 계산
#         h, w = img_template.shape[:2]
#         template_center_local = np.array([[[w/2, h/2]]], dtype=np.float32)
#         template_center_on_test = cv2.transform(template_center_local, M)[0][0]
        
#         # [핵심] Master 이미지에서의 절대 중심 좌표 계산
#         # 이 부분이 틀리면 ROI가 엉뚱한 곳으로 날아갑니다.
#         master_template_center_x = tmpl_x + tmpl_w/2
#         master_template_center_y = tmpl_y + tmpl_h/2
        
#         # 순수 이동량(Delta) 계산
#         dx = template_center_on_test[0] - master_template_center_x
#         dy = template_center_on_test[1] - master_template_center_y
        
#         # [개발자님 튜닝값 적용]
#         tune_x = -32.0 
#         tune_y = +23.0 

#         final_dx = dx + tune_x
#         final_dy = dy + tune_y
        
#         # 로컬 코드에서 rot_mat을 -deg로 썼으므로, 반환값도 -deg여야 함
#         final_rotation = -deg

#         return {
#             "dx": final_dx,
#             "dy": final_dy,
#             "rotation": final_rotation,
#             "center_x": template_center_on_test[0], # 회전 중심
#             "center_y": template_center_on_test[1],
#             "confidence": len(inliers)/len(good_matches) if inliers is not None else 0
#         }

#     except Exception as e:
#         print(f"Logic Error: {e}")
#         return None

# # [API 엔드포인트]
# @app.post("/align/paths", response_model=AlignmentResponse)
# async def align_by_paths(req: AlignmentRequest):
#     # 1. 이미지 로드
#     full_test_img = load_image(req.test_image_path)
#     full_template_img = load_image(req.template_image_path)
    
#     if full_test_img is None or full_template_img is None:
#         return AlignmentResponse(success=False, message="Image Load Fail")

#     if not req.fiducial_marks:
#         return AlignmentResponse(success=False, message="No Marks")

#     # 2. 마크 정보 가져오기
#     mark = req.fiducial_marks[0]
    
#     # 3. 템플릿 이미지 준비
#     # req.template_image_path가 이미 잘린 '조각 이미지'라고 가정합니다.
#     template_img = full_template_img

#     # 4. 로직 실행 (좌표 정보 정확히 전달)
#     result = run_user_alignment_logic(
#         img_test=full_test_img,
#         img_template=template_img,
#         tmpl_x=mark.template_x, # [중요] DB에 저장된 원본 X좌표 (857)
#         tmpl_y=mark.template_y, # [중요] DB에 저장된 원본 Y좌표 (350)
#         tmpl_w=mark.template_w,
#         tmpl_h=mark.template_h
#     )

#     if result:
#         return AlignmentResponse(
#             success=True,
#             dx=result["dx"],
#             dy=result["dy"],
#             rotation_deg=result["rotation"],
#             center_x=result["center_x"],
#             center_y=result["center_y"],
#             confidence=result["confidence"],
#             message="Success"
#         )
#     else:
#         return AlignmentResponse(success=False, message="Alignment Failed")