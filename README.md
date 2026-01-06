# 삼천산업 비전 검사 시스템 (VISION_SAMCO)

사출/조립 공정 제품의 불량 여부를 검사하는 머신 비전 검사 시스템

## 📋 프로젝트 소개

삼천산업 내의 사출/조립 공정에서 생산하는 제품들의 불량 여부(누락, 틈새 벌어짐 등)를 자동으로 검사하는 시스템
마이크로서비스 아키텍처(MSA)를 기반으로 설계되어 각 검사 모듈이 독립적으로 동작하며, WPF 클라이언트를 통해 직관적인 검사 관리를 제공

## 📅 개발 기간
* **2025.10.27 ~ 2026.02.28**

## 👥 멤버 구성
- **경남대 IPP 강민수**
- **경남대 IPP 김창모**

## 🏗️ 시스템 아키텍처

### 마이크로서비스 구조
```
┌─────────────────┐
│  WPF Client     │ (C# .NET)
└────────┬────────┘
         │ HTTP REST API
┌────────▼─────────────────────────────┐
│      API Gateway (Port: 8000)        │
└──┬────┬────────┬─────────────────┬───┘
   │    │        │                 │
   ▼    ▼        ▼                 ▼
┌──────┐┌──────────┐┌────────────┐┌───────────┐
│ DB   ││ Pattern  ││ Brightness ││ (Future)  │
│Service││ Checker  ││  Checker   ││  Modules  │
└──────┘└──────────┘└────────────┘└───────────┘
```

### 기술 스택

#### Backend
- **언어**: Python 3.11
- **프레임워크**: FastAPI
- **데이터베이스**: SQLite
- **ORM**: SQLAlchemy
- **컨테이너화**: Docker, Docker Compose
- **이미지 처리**: OpenCV, NumPy

#### Frontend (Client)
- **언어**: C# .NET
- **프레임워크**: WPF (Windows Presentation Foundation)
- **HTTP 통신**: HttpClient
- **JSON 처리**: Newtonsoft.Json

#### DevOps
- **컨테이너 오케스트레이션**: Docker Compose
- **버전 관리**: Git
- **API 문서**: Markdown

## 주요 기능
### 1. 검사 모듈 관리
- **패턴 검사 (Pattern Checker)**: 템플릿 매칭 기반 형상 검사
- **명도 검사 (Brightness Checker)**: RGB 기반 색상/밝기 검사
- ROI(Region of Interest) 기반 다중 영역 검사
- 실시간 검사 결과 판정 (OK/NG)

### 2. 데이터 관리
- **모델(Model)**: 검사 대상 제품 관리
- **레시피(Recipe)**: 검사 설정 프로파일 관리
- **부품(Part)**: 제품 구성 부품 관리
- **검사 정보(InspectionInfo)**: 검사 단계별 세부 설정
- **검사 실행(Run)**: 검사 이력 관리
- **검사 결과(Result)**: ROI별 검사 결과 저장
- **결과 집계(Summary)**: 모델별 통계 데이터

### 3. 이미지 처리
- Base64 인코딩 이미지 업로드
- 한글 경로 지원
- 템플릿 이미지 저장 및 관리
- 검사 결과 이미지 저장

### 4. 실행 흐름 추적
- Correlation ID 기반 요청 추적
- Sequence Index로 처리 순서 관리
- ExecutionLogs를 통한 백엔드 실행 흐름 가시화
- 콘솔 로그 실시간 출력

## 📁 프로젝트 구조

```
VISION_SAMCO/
├── api_server/                      # 백엔드 마이크로서비스
│   ├── api_gateway/                 # API 게이트웨이
│   │   ├── main.py                  # 메인 애플리케이션
│   │   ├── proxy_utils.py           # 프록시 유틸리티
│   │   ├── Dockerfile
│   │   └── api_routers/             # 라우터 모듈
│   │       ├── models_proxy.py      # 모델 API 프록시
│   │       ├── recipes_proxy.py     # 레시피 API 프록시
│   │       ├── inspections.py       # 검사 실행 프록시
│   │       └── ...
│   │
│   ├── db_service/                  # 데이터베이스 서비스
│   │   ├── main.py                  # FastAPI 앱
│   │   ├── database.py              # DB 연결 설정
│   │   ├── tables.py                # SQLAlchemy 모델
│   │   ├── crud.py                  # CRUD 연산
│   │   ├── Dockerfile
│   │   ├── routers/                 # API 라우터
│   │   │   ├── models_api.py
│   │   │   ├── recipes_api.py
│   │   │   └── ...
│   │   └── services/                # 비즈니스 로직
│   │       ├── inspection_service.py
│   │       ├── result_service.py
│   │       └── ...
│   │
│   ├── pattern_checker/             # 패턴 검사 서비스
│   │   ├── main.py                  # 패턴 매칭 로직
│   │   ├── Dockerfile
│   │   └── requirements.txt
│   │
│   └── brightness_checker/          # 명도 검사 서비스
│       ├── main.py                  # RGB 분석 로직
│       ├── Dockerfile
│       └── requirements.txt
│
├── Vision_Client/                   # WPF 클라이언트
│   ├── Models/                      # 데이터 모델
│   ├── ViewModels/                  # MVVM 뷰모델
│   ├── Views/                       # UI 화면
│   ├── Services/                    # API 통신 서비스
│   │   ├── RunService.cs            # 검사 실행 서비스
│   │   ├── ProductModelService.cs   # 모델 관리 서비스
│   │   └── ...
│   └── Common/                      # 공통 상수/유틸리티
│
├── common/                          # 공통 스키마
│   └── schemas.py                   # Pydantic 스키마 정의
│
├── Data/                            # 데이터 저장소
│   ├── databases/                   # SQLite DB 파일
│   └── images/                      # 이미지 파일
│
├── docs/                            # 문서
│   └── API_specification.md         # API 명세서
│
├── docker-compose.yml               # Docker Compose 설정
└── README.md                        # 프로젝트 문서

```

## 🔧 설치 및 실행

### 사전 요구사항
- **Docker Desktop** (Windows)
- **Python 3.11+** (로컬 개발 시)
- **Visual Studio 2022** (클라이언트 개발 시)
- **.NET 6.0 이상**

### 백엔드 실행 (Docker)

1. **프로젝트 클론**
   ```bash
   git clone <repository-url>
   cd VISION_SAMCO
   ```

2. **Docker Compose로 전체 서비스 실행**
   ```bash
   docker-compose up --build
   ```

3. **서비스 확인**
   - API Gateway: http://localhost:8000
   - Swagger UI: http://localhost:8000/docs
   - 각 마이크로서비스는 내부 네트워크에서 통신

4. **서비스 중지**
   ```bash
   docker-compose down
   ```

### 프론트엔드 실행 (WPF Client)

1. **Visual Studio에서 솔루션 열기**
   ```
   Vision_Client/Vision_Client.sln
   ```

2. **NuGet 패키지 복원**
   - Newtonsoft.Json
   - 기타 필요한 패키지들

3. **API 주소 확인**
   ```csharp
   // Vision_Client/Common/Constants.cs
   public const string ApiBaseUrl = "http://127.0.0.1:8000";
   ```

4. **실행**
   - F5 키 또는 "시작" 버튼 클릭

## 📡 API 엔드포인트

### 주요 엔드포인트

#### 모델 관리
- `POST /models` - 모델 생성
- `GET /models` - 모델 목록 조회
- `GET /models/{model_id}` - 특정 모델 조회
- `PUT /models/{model_id}` - 모델 수정
- `DELETE /models/{model_id}` - 모델 삭제

#### 레시피 관리
- `POST /models/{model_id}/recipes` - 레시피 생성
- `GET /models/{model_id}/recipes` - 모델의 레시피 목록
- `GET /recipes/{recipe_id}` - 특정 레시피 조회
- `PUT /recipes/{recipe_id}` - 레시피 수정
- `DELETE /recipes/{recipe_id}` - 레시피 삭제

#### 검사 실행
- `POST /runs` - 검사 실행 (자동으로 모든 InspectionInfo 처리)
- `GET /runs/{run_id}` - 검사 실행 기록 조회
- `GET /runs/{run_id}/results` - 검사 결과 조회

#### 검사 서비스
- `POST /inspections/pattern/inspect` - 패턴 검사 실행
- `POST /inspections/brightness/inspect` - 명도 검사 실행

상세 API 명세는 [API_specification.md](docs/API_specification.md) 참조

## 🔍 검사 흐름

```
1. 클라이언트에서 검사 실행 요청
   └─> POST /runs (recipe_id, test_image_path)

2. API Gateway가 요청 수신
   └─> Correlation ID 생성
   └─> DB Service에 Run 생성 요청

3. DB Service가 검사 정보 조회
   └─> InspectionInfo 목록 가져오기
   └─> 각 검사 타입별로 처리

4. 검사 서비스 호출 (병렬 또는 순차)
   ├─> Pattern Checker (패턴 검사)
   └─> Brightness Checker (명도 검사)

5. 검사 결과 저장
   └─> InspectionResult 테이블에 저장
   └─> ROI별 판정 결과 (OK/NG)

6. 최종 결과 반환
   └─> 클라이언트에 Run 정보 전달
   └─> ExecutionLogs 포함
```

## 🐛 디버깅 및 로그

### 로그 레벨
- 각 마이크로서비스는 콘솔에 로그 출력
- Docker Compose 로그 확인:
  ```bash
  docker-compose logs -f [service_name]
  ```

### Correlation ID 추적
- 모든 요청에 `X-Correlation-ID` 헤더 포함
- `X-Sequence-Index`로 처리 순서 추적
- ExecutionLogs에 실행 흐름 기록

### 로그 형식
```
[서비스명] [cid=<correlation_id>] [seq=<sequence>] 메시지
```

## 📊 데이터베이스 스키마

### 주요 테이블
- **models** - 제품 모델
- **recipes** - 검사 레시피
- **parts** - 제품 부품
- **inspection_infos** - 검사 설정 정보
- **inspection_runs** - 검사 실행 기록
- **inspection_results** - 검사 결과
- **result_summaries** - 결과 집계

상세 스키마는 `api_server/db_service/tables.py` 참조

## 🔐 보안 고려사항

현재 버전에서는 인증 기능이 구현되지 않았습니다.
추후 시스템 고도화 단계에서 다음 기능을 추가할 예정:
- 사용자 인증 (JWT)
- 권한 관리 (RBAC)
- API 키 관리
- HTTPS 지원

## 🚧 향후 개발 계획

- [ ] 추가 검사 모듈 (형태 검사, 크기 측정 등)
- [ ] 실시간 검사 스트리밍
- [ ] 웹 기반 모니터링 대시보드
- [ ] 통계 및 리포트 기능 강화
- [ ] 머신러닝/딥러닝 기반 불량 분류

## 📝 라이선스

이 프로젝트는 삼천산업과 경남대학교 IPP 프로그램의 산학협력 프로젝트입니다.

## 📞 문의

- **이메일**: ---
- **이슈 트래킹**: GitHub Issues

---

**Last Updated**: 2026년 1월 6일