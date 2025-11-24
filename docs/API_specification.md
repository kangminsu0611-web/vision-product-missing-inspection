
Base URL: http://localhost:8000

## 1. 공통 규칙
데이터 형식
모든 요청과 응답의 본문(Body)은 JSON 형식을 사용한다.

이미지 데이터는 Base64로 인코딩된 문자열로 변환하여 JSON의 image 필드에 담아 전송한다.

## 2. 인증
현재 단계에서는 아직 인증이 필요하지 않음.
추후 시스템 고도화 단계에서 사용자 권한 등 인증 진행.

## 3. API 엔드포인트 (Endpoints)

# Models
- Endpoint: POST   /models            : 새로운 모델 생성
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body):
    필드            타입     필수 여부  설명
    model_name     string   Required  생성할 모델의 이름
  - 응답 형태 (Response - 201 Created)
    Content-Type: application/json
    본문 (Body):
    {
      "model_id": 1,
      "model_name": "Engine_Block_v1"
    }

- Endpoint: GET    /models/{model_id} : 저장된 모델 조회 (단일)
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    {
      "model_id": 1,
      "model_name": "Engine_Block_v1"
    }

- Endpoint: GET    /models            : 저장된 모델 조회 (복수)
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    [
      {
        "model_id": 1,
        "model_name": "Engine_Block_v1"
      },
      {
        "model_id": 2,
        "model_name": "Piston_Head_v3"
      }
    ]
    
- Endpoint: PUT    /models/{model_id} : 모델 정보 수정
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body):
    필드            타입     필수 여부  설명
    model_name     string   Required  수정할 모델의 이름
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    {
      "model_id": 1,
      "model_name": "Engine_Block_v1"
    }

- Endpoint: DELETE /models/{model_id} : 모델 삭제
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 204 No Content)
    Content-Type: application/json
    본문 (Body): 없음


# Recipes 수정 - RESTfulf하게
- Endpoint: GET    /models/{model_id}/recipes : 모델의 레시피들 조회
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    [
      {
        "recipe_id": 1,
        "recipe_name": "recipe_1",
        "model_id": 3
      },
      {
        "recipe_id": 2,
        "recipe_name": "recipe_2",
        "model_id": 3
      }
    ]

- Endpoint: GET    /models/{model_id}/recipes/{recipe_id} : 모델의 레시피를 조회
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    {
      "recipe_id": 1,
      "recipe_name": "recipe_1",
      "model_id": 3
    }

- Endpoint: POST   /models/{model_id}/recipes : 모델의 새로운 레시피 생성
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body):
    필드            타입     필수 여부  설명
    recipe_name    string   Required  생성할 레시피의 이름
  - 응답 형태 (Response - 201 Created)
    Content-Type: application/json
    본문 (Body):
    {
      "recipe_id": 3,
      "recipe_name": "recipe_3",
      "model_id": 4
    }

- Endpoint: PUT    /models/{model_id}/recipes/{recipe_id} : 모델의 레시피를 수정
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body):
    필드            타입     필수 여부  설명
    recipe_name    string   Required  수정할 레시피의 이름
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    {
      "recipe_id": 3,
      "recipe_name": "recipe_3",
      "model_id": 4
    }

- Endpoint: DELETE /models/{model_id}/recipes/{recipe_id} : 모델의 레시피를 삭제
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 204 No Content)
    Content-Type: application/json
    본문 (Body): 없음

# Parts 수정 - RESTfulf하게
- Endpoint: GET    /models/{model_id}/parts : 모델의 모든 부품 조회
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    [
      {
        "part_id": 1,
        "part_name": "part_1",
        "model_id": 4
      },
      {
        "part_id": 2,
        "part_name": "part_2",
        "model_id": 4
      }
    ]

- Endpoint: GET    /models/{model_id}/parts/{part_id}   : 저장된 부품 조회 (단일)
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    {
      "part_id": 1,
      "part_name": "part_1",
      "model_id": 4
    }

- Endpoint: POST   /models/{model_id}/parts : 모델에 새로운 부품 생성
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body):
    필드          타입     필수 여부  설명
    part_name    string   Required  생성할 부품의 이름
  - 응답 형태 (Response - 201 Created)
    Content-Type: application/json
    본문 (Body):
    {
      "part_id": 1,
      "part_name": "part_1",
      "model_id": 4
    }

- Endpoint: PUT    /models/{model_id}/parts/{part_id}   : 모델의 부품 정보 수정
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body):
    필드          타입     필수 여부  설명
    part_name    string   Required  수정할 부품의 이름
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    {
      "part_id": 1,
      "part_name": "part_1",
      "model_id": 4
    }

- Endpoint: DELETE /models/{model_id}/parts/{part_id}   : 모델의 부품 삭제
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 204 No Content)
    Content-Type: application/json
    본문 (Body): 없음

# Infos 수정 - RESTfulf하게
- Endpoint: POST   /models/{model_id}/recipes/{recipe_id}/infos : 레시피에 새로운 검사 생성
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body):
    필드              타입     필수 여부  설명
    inspection_type  string   Required  생성할 검사의 종류
    inspection_name  string   Required  생성할 검사의 이름
    camera_id        Integer  Required  생성할 검사의 카메라 번호
    part_id          Integer  Required  검사할 부품의 ID
    parameters       JSON     Optional  검사의 설정값들
  - 응답 형태 (Response - 201 Created)
    Content-Type: application/json
    본문 (Body):
    {
      "inspection_id": 1,
      "inspection_type": "패턴",
      "inspection_name": "패턴검사1번",
      "camera_id": 1,
      "parameters": {},
      "recipe_id": 2,
      "part_id": 4
    }

- Endpoint: GET    /models/{model_id}/recipes/{recipe_id}/infos/{inspection_id} : 레시피에 저장된 검사 조회 (단일)
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    {
      "inspection_id": 1,
      "inspection_type": "패턴",
      "inspection_name": "패턴검사1번",
      "camera_id": 1,
      "parameters": {},
      "recipe_id": 2,
      "part_id": 4
    }

- Endpoint: GET    /models/{model_id}/recipes/{recipe_id}/infos : 레시피의 모든 검사 조회
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    [
      {
        "inspection_id": 1,
        "inspection_type": "패턴",
        "inspection_name": "패턴검사1번",
        "camera_id": 1,
        "parameters": {},
        "recipe_id": 2,
        "part_id": 4
      },
      {
        "inspection_id": 2,
        "inspection_type": "패턴",
        "inspection_name": "패턴검사2번",
        "camera_id": 1,
        "parameters": {},
        "recipe_id": 2,
        "part_id": 3
      }
    ]

- Endpoint: PUT    /models/{model_id}/recipes/{recipe_id}/infos/{inspection_id} : 레시피의 검사 정보 수정
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body):
    필드              타입     필수 여부  설명
    inspection_type  string   Required  수정할 검사의 종류
    inspection_name  string   Required  수정할 검사의 이름
    camera_id        Integer  Required  수정할 검사의 카메라 번호
    part_id          Integer  Required  검사할 부품의 ID
    parameters       JSON     Optional  검사의 설정값들
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    {
      "inspection_id": 1,
      "inspection_type": "패턴",
      "inspection_name": "패턴검사1번",
      "camera_id": 1,
      "parameters": {},
      "recipe_id": 2,
      "part_id": 4
    }

- Endpoint: DELETE /models/{model_id}/recipes/{recipe_id}/infos/{inspection_id} : 레시피의 검사 삭제
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 204 No-Content)
    Content-Type: application/json
    본문 (Body): 없음

# Runs 수정 - RESTfulf하게
- Endpoint: GET    /models/{model_id}/recipes/{recipe_id}/runs/{run_id} : 해당 레시피의 실행 기록 조회 (단일)
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    {
      "run_id": 1,
      "overall_result": 1, (1/0으로 T/F bool값임)
      "inspection_time": "2025-11-05 11:15:00",
      "recipe_id": 2
    }

- Endpoint: GET    /models/{model_id}/recipes/{recipe_id}/runs : 지정 날짜 내 해당 레시피의 실행 기록들 조회
  - 요청 형태 (Request)
    Content-Type: application/json
    쿼리 파라미터 (Query Parameters):
    필드            타입     필수 여부  설명
    start_date     string   Optional  조회 시작 날짜 (YYYY-MM-DD)
    end_date       string   Optional  조회 종료 날짜 (YYYY-MM-DD)
    본문 (Body): 없음
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    [
      {
        "run_id": 1,
        "overall_result": 1, (1/0으로 T/F bool값임)
        "inspection_time": "2025-11-05 11:15:00",
        "recipe_id": 2
      },
      {
        "run_id": 2,
        "overall_result": 1, (1/0으로 T/F bool값임)
        "inspection_time": "2025-11-05 11:17:00",
        "recipe_id": 2
      }
    ]

# Results - RESTfulf하게
- Endpoint: GET    /models/{model_id}/recipes/{recipe_id}/runs/{run_id}/results : 해당 실행 기록의 모든 검사 결과 조회
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    [
      {
        "single_inspec_id": 1,
        "result" : 1,
        "result_time" : "2025-11-05 11:15:00",
        "details" : {},
        "run_id" : 1,
        "inspection_id" : 2
      },
      {
        "single_inspec_id": 2,
        "result" : 1,
        "result_time" : "2025-11-05 11:16:00",
        "details" : {},
        "run_id" : 1,
        "inspection_id" : 2
      }
    ]
- Endpoint: GET    /models/{model_id}/recipes/{recipe_id}/runs/{run_id}/results/{single_inspec_id} : 해당 검사 결과 조회
  - 요청 형태 (Request)
    Content-Type: application/json
    본문 (Body): 없음
  - 응답 형태 (Response - 200 OK)
    Content-Type: application/json
    본문 (Body):
    {
        "single_inspec_id": 1,
        "result" : 1,
        "result_time" : "2025-11-05 11:15:00",
        "details" : {},
        "run_id" : 1,
        "inspection_id" : 2
      }

# Summaries - RESTfulf하게 : 일단 이 부분은 추후에 데이터 쌓이고 상세하게 작성함
- Endpoint: GET    /models/{model_id}/summaries/hourly : 지정 시간 내 모델의 시간 당 생산량 조회
- Endpoint: GET    /models/{model_id}/summaries/daily  : 지정 기간 내 모델의 일별 생산량 조회


# 에러/예외 처리
- 400 Bad Request :
  {
    "detail" : "필수 필드가 누락되었습니다."
  }

- 404 Not Found :
  {
    "detail" : "요청한 자원이 존재하지 않습니다."
  }

- 500 Internal Server Error :
  {
    "detail" : "서버 연결에 실패했습니다."
  }