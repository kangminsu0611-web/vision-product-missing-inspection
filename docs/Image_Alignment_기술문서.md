# 위치보정(Image Alignment) 기술 문서

## 1. 개요

위치보정은 **기준 이미지(템플릿)**와 **테스트 이미지** 사이의 위치·회전 차이를 계산하고, 그 결과를 이용해 **ROI(관심 영역) 좌표를 보정**하는 기능입니다.  
촬영 시 제품이 약간 밀리거나 회전해도, 기준점(Fiducial Mark)을 찾아 오프셋(dx, dy)과 회전 각도를 구한 뒤 ROI를 보정하여 **패턴/명암 검사의 정확도**를 유지합니다.

### 1.1 목적

- **이동 보정**: 테스트 이미지에서 제품이 좌우·상하로 밀렸을 때 ROI를 올바른 위치로 이동
- **회전 보정**: 제품이 회전했을 때 2개 기준점으로 회전 각도를 구하고, ROI 좌표를 회전 반영하여 변환
- **검사 품질**: 위치/각도 편차가 있어도 동일한 영역을 검사하여 OK/NG 판정의 일관성 확보

### 1.2 시스템 내 역할

| 구분 | 설명 |
|------|------|
| **서비스** | `image_alignment` (FastAPI, OpenCV) — 독립 마이크로서비스 |
| **호출 순서** | 검사 실행 시 **가장 먼저** 실행 (DB Service의 `checker_service`에서 1순위) |
| **연계** | 위치보정 결과(dx, dy, rotation_deg) → 패턴/명암 검사 시 ROI 좌표에 적용 후 검사 |

---

## 2. 기술 구조

### 2.1 알고리즘 요약

1. **입력**
   - **템플릿 이미지**: 기준(OK) 이미지 경로
   - **테스트 이미지**: 현재 촬영/업로드된 검사 대상 이미지 경로
   - **기준점(Fiducial Mark) 설정**: 각 기준점마다
     - **템플릿 쪽**: 기준점 영역 `(template_x, template_y, template_w, template_h)`
     - **테스트 쪽**: 기준점을 찾을 검색 영역 `(search_x, search_y, search_w, search_h)`

2. **처리**
   - 이미지 그레이스케일 로드 (한글 경로 지원: `np.fromfile` + `cv2.imdecode`)
   - 전처리: 가우시안 블러 → CLAHE(대비 향상)
   - **템플릿 매칭**: 각 기준점에 대해 테스트 이미지의 검색 영역 안에서 `cv2.matchTemplate(..., cv2.TM_CCOEFF_NORMED)`로 최적 위치 탐색
   - **오프셋·회전 계산**:
     - **기준점 1개**: 이동만 계산 → `dx = found_x - template_center_x`, `dy = found_y - template_center_y`, `rotation_deg = 0`
     - **기준점 2개 이상**: 1번·2번 기준점 벡터의 각도 차이로 `rotation_deg` 계산, 1번 점 기준 이동량 `dx`, `dy` 계산 및 Affine 변환 행렬 생성

3. **출력**
   - `success`, `dx`, `dy`, `rotation_deg`, `confidence`, `found_points`
   - 필요 시 `transformation_matrix` (2×3 Affine)

### 2.2 기준점 개수별 동작

| 기준점 개수 | 이동(dx, dy) | 회전(rotation_deg) | 비고 |
|-------------|--------------|---------------------|------|
| 1개 | ✅ | ❌ (0) | 평행 이동만 |
| 2개 이상 | ✅ | ✅ | 두 점 벡터의 각도 차이로 회전 계산, 첫 번째 점 기준 이동 |

### 2.3 ROI 좌표 변환

- **이동**: `new_x = roi_x + dx`, `new_y = roi_y + dy`
- **회전**: 회전 중심(pivot)을 지정하면 ROI 중심점을 pivot 기준으로 `rotation_deg`만큼 회전한 뒤, 새 사각형 좌표 반환 (가로·세로 크기 w, h는 유지)

구현 위치: `api_server/image_alignment/alignment.py`  
- `apply_offset_to_roi()`: 단일 ROI 변환  
- 서비스 API: `POST /transform-roi`, `POST /transform-rois-batch`로 다중 ROI 일괄 변환

---

## 3. API 명세

### 3.1 위치보정 실행

**엔드포인트**  
- 내부: `POST http://image_alignment:8000/align`  
- Gateway 경유: `POST http://{gateway}:8000/inspections/alignment/align`

**요청 Body (JSON)**

```json
{
  "template_image_path": "/app/images/.../template.png",
  "test_image_path": "/app/images/.../test.png",
  "fiducial_marks": [
    {
      "name": "기준점1",
      "template_x": 100, "template_y": 100, "template_w": 50, "template_h": 50,
      "search_x": 80, "search_y": 80, "search_w": 120, "search_h": 120
    },
    {
      "name": "기준점2",
      "template_x": 300, "template_y": 100, "template_w": 50, "template_h": 50,
      "search_x": 280, "search_y": 80, "search_w": 120, "search_h": 120
    }
  ]
}
```

| 필드 | 설명 |
|------|------|
| `template_image_path` | 기준(템플릿) 이미지 전체 경로 |
| `test_image_path` | 테스트 이미지 전체 경로 |
| `fiducial_marks` | 기준점 배열. 각 항목은 템플릿 내 기준점 영역 + 테스트 내 검색 영역 |

**응답 (200 OK)**

```json
{
  "success": true,
  "dx": 5.0,
  "dy": -3.0,
  "rotation_deg": 0.52,
  "confidence": 0.95,
  "found_points": [{"x": 125, "y": 97}, {"x": 325, "y": 97}],
  "message": "위치보정 성공"
}
```

- 기준점을 찾지 못하면 `success: false`, `dx/dy/rotation_deg` 0, `found_points: []` 반환.

### 3.2 ROI 좌표 변환 (단일)

**엔드포인트**: `POST http://image_alignment:8000/transform-roi`

**요청 Body**

```json
{
  "roi_x": 100, "roi_y": 200, "roi_w": 80, "roi_h": 60,
  "dx": 5.0, "dy": -3.0,
  "rotation_deg": 0.5,
  "pivot_x": 200, "pivot_y": 150
}
```

**응답**: `{"new_x": 105, "new_y": 197, "new_w": 80, "new_h": 60}`  
(회전 시 중심이 이동하므로 new_x, new_y가 회전 반영값)

### 3.3 ROI 좌표 변환 (다중)

**엔드포인트**  
- 내부: `POST http://image_alignment:8000/transform-rois-batch`  
- Gateway: `POST http://{gateway}:8000/inspections/alignment/transform-rois-batch`

**요청 Body**

```json
{
  "rois": [{"x": 100, "y": 200, "w": 80, "h": 60}, ...],
  "dx": 5.0, "dy": -3.0,
  "rotation_deg": 0.5,
  "pivot_x": 200, "pivot_y": 150
}
```

**응답**: `{"rois": [{"original": {...}, "transformed": {"x": ..., "y": ..., "w": ..., "h": ...}}, ...]}`

---

## 4. 검사 흐름 연계

### 4.1 DB Service 오케스트레이션

1. 클라이언트가 `POST /runs` (recipe_id, test_image_path) 호출
2. API Gateway → DB Service `runs_api` → `checker_service.run_checkers()` 호출
3. **검사 타입 그룹화** 후 `image_alignment` 타입을 **맨 먼저** 처리:
   - 레시피에 `inspection_type == "image_alignment"` 인 InspectionInfo가 있고, 기준점(FiducialMarks)이 설정되어 있으면
   - `call_alignment_service()`로 `image_alignment:8000/align` 호출
   - 결과로 `alignment_offset = { dx, dy, rotation_deg, center_x, center_y }` 수신
4. **패턴/명암 검사** 호출 시:
   - `alignment_offset`이 있으면 **ROI 좌표에 (dx, dy) 적용** 후 각 checker 서비스로 전달
   - 현재 DB Service 내부에서는 이동(dx, dy)만 ROI에 적용하고, 회전이 필요하면 Image Alignment 서비스의 `transform-rois-batch`를 별도 호출하도록 확장 가능

### 4.2 데이터 형식 (클라이언트 ↔ DB)

**DB 저장 (InspectionInfo.parameters, type=image_alignment)**

```json
{
  "FiducialMarks": [
    {
      "Name": "기준점1",
      "TemplateX": 100, "TemplateY": 100, "TemplateW": 50, "TemplateH": 50,
      "SearchX": 80, "SearchY": 80, "SearchW": 120, "SearchH": 120
    }
  ],
  "MinConfidence": 0.7
}
```

- 클라이언트(WPF) `ImageAlignmentParams` → `FiducialMarks` (PascalCase)로 직렬화되어 저장
- DB Service의 `call_alignment_service()`에서 위 키를 읽어 Image Alignment 서비스의 snake_case 필드로 변환 후 `/align` 호출

---

## 5. 파일 구조

| 경로 | 설명 |
|------|------|
| `api_server/image_alignment/alignment.py` | 핵심 알고리즘: 이미지 로드·전처리, 기준점 탐색, 1/2점 보정 계산, ROI 변환 |
| `api_server/image_alignment/main.py` | FastAPI 앱: `/align`, `/transform-roi`, `/transform-rois-batch`, `/health` |
| `api_server/db_service/services/checker_service.py` | `call_alignment_service()`, `apply_offset_to_roi_settings()`, `run_checkers()` 내 위치보정 1순위 호출 및 offset 적용 |
| `Vision_Client/Models/ImageAlignmentParams.cs` | `FiducialMark`, `ImageAlignmentParams`, `AlignmentResult` 등 클라이언트 모델 |
| `Vision_Client/ViewModels/InspectionSettings/ImageAlignmentViewModel.cs` | 위치보정 설정 UI 로직, 기준점 추가/삭제/테스트, 저장·로드 |
| `Vision_Client/Views/InspectionWindows/ImageAlignment.xaml` | 위치보정 설정 창 (기준점 목록, 영역 편집) |

---

## 6. 사용 시 유의사항

1. **기준점 영역**: 템플릿에서 추출한 기준점 패턴이 검색 영역보다 작아야 함. 검색 영역은 테스트 이미지에서 제품이 어느 정도 밀려도 기준점이 들어올 수 있도록 여유 있게 설정.
2. **한글 경로**: 서버 측 이미지 로드는 `cv2.imread` 실패 시 `np.fromfile` + `cv2.imdecode`로 한글 경로를 지원.
3. **기준점 실패**: 한 개라도 기준점을 찾지 못하면 전체 위치보정이 실패(success=false). 조명·대비·검색 영역 크기를 점검.
4. **회전 중심**: 2점 보정 시 회전 중심은 서버에서 첫 번째 찾은 점(found_pos1) 기준으로 계산. 클라이언트에서 pivot을 지정해 ROI만 변환할 때는 `transform-roi(s)`의 `pivot_x`, `pivot_y` 사용.

---

## 7. 참고

- **OpenCV**: `cv2.matchTemplate` (TM_CCOEFF_NORMED), `cv2.GaussianBlur`, `cv2.createCLAHE`
- **수학**: 2점 기준 회전 각도 = `atan2(found_vec) - atan2(orig_vec)` (라디안 → 도 변환)
- **배포**: `docker-compose.yml`에 `image_alignment` 서비스 정의됨, Gateway의 `SERVICE_REGISTRY["alignment"]`로 라우팅
