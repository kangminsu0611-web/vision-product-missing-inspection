from fastapi import APIRouter, Depends, HTTPException, BackgroundTasks, Request
from sqlalchemy.orm import Session
from typing import List, Optional, Dict, Tuple
from datetime import datetime
import asyncio
import httpx
import cv2
import numpy as np
import base64
import json
import re

import database, crud, tables
from common import schemas
from services import inspection_helpers as ins_helpers
from services import image_service as img_service

''' 실행 기록 테이블에 접근하여 데이터 처리하는 API 목록 '''

# 라우터 설정 : /runs 로 시작
router = APIRouter(
    prefix="/runs",
    tags=["Runs"]    # 해당 테이블의 API들을 하나의 그룹으로 모아줌
)

@router.get("/{run_id}", response_model=schemas.InspectionRun)
def read_run(run_id: int, db: Session = Depends(database.get_db)):
    db_run = crud.get_inspection_run(db, run_id=run_id)
    if db_run is None:
        raise HTTPException(status_code=404, detail="해당 검사 기록이 존재하지 않습니다.")
    
    return db_run

@router.get("/", response_model=List[schemas.InspectionRun])
def read_runs(skip: int = 0, limit: int = 100, start_date: Optional[datetime] = None, end_date: Optional[datetime] = None, db: Session = Depends(database.get_db)):
    if start_date and end_date:
        db_runs = crud.get_inspection_runs_by_date(db, start_date=start_date, end_date=end_date, skip=skip, limit=limit)
    else:
        db_runs = crud.get_inspection_runs(db, skip=skip, limit=limit) 

    return db_runs

@router.post("/", response_model=schemas.InspectionRun)
async def run_inspection(run: schemas.InspectionRunCreate, db: Session = Depends(database.get_db), request: Request = None):
    ''' 클라이언트에서 검사를 실행했을 때 (동기적으로 검사 실행 후 결과 반환) '''
    try:
        correlation_id = request.headers.get("X-Correlation-ID", "unknown") if request else "unknown"
        seq_index = int(request.headers.get("X-Sequence-Index", "0")) + 1 if request else 3
        test_only = run.test_only  # 테스트 전용 모드 여부
        
        # 실행 로그 수집 리스트
        execution_logs = []
        
        log_msg = f"[seq={seq_index}] runs_api 진입: run.recipe_id={run.recipe_id} test_only={test_only}"
        print(f"[runs_api] [cid={correlation_id}] {log_msg}")
        execution_logs.append(log_msg)
        
        # 우선 레시피 정보 조회
        db_recipe = crud.get_recipe(db, recipe_id=run.recipe_id)
        if not db_recipe:
            raise HTTPException(status_code=404, detail="해당 레시피를 찾을 수 없습니다.")

        # 검사 실행 정보 생성 (test_only가 아닐 때만 DB에 저장)
        db_run = None
        if not test_only:
            db_run = crud.create_inspection_run(db, run=run)
            log_msg = f"[seq={seq_index}] Run 생성됨: run_id={db_run.run_id}"
            print(f"[runs_api] [cid={correlation_id}] {log_msg}")
            execution_logs.append(log_msg)
        else:
            log_msg = f"[seq={seq_index}] 테스트 모드 - Run 생성 스킵"
            print(f"[runs_api] [cid={correlation_id}] {log_msg}")
            execution_logs.append(log_msg)

        # 저장된 레시피의 모든 검사 정보를 가져옴
        inspection_infos = crud.get_inspection_infos_by_recipe(db, recipe_id=run.recipe_id) 

        tasks_by_type: Dict[str, List[tables.InspectionInfo]] = {}
        for info in inspection_infos:
            if info.inspection_type not in tasks_by_type:
                tasks_by_type[info.inspection_type] = []
            tasks_by_type[info.inspection_type].append(info)

        # 기준(템플릿) 이미지 경로 탐색을 헬퍼로 분리
        template_image_path = ins_helpers.get_template_image_path(inspection_infos)
        if not template_image_path:
            raise HTTPException(status_code=400, detail="기준 이미지가 설정되지 않았습니다.")
        
        # 외부 검사 서비스 호출은 services.checker_service로 분리
        from services import checker_service
        log_msg = f"[seq={seq_index}] checker_service 호출"
        print(f"[runs_api] [cid={correlation_id}] {log_msg}")
        execution_logs.append(log_msg)
        results_from_checkers, checker_logs = await checker_service.run_checkers(run.test_image_path, inspection_infos, correlation_id=correlation_id, seq_index=seq_index)
        execution_logs.extend(checker_logs)
        
        log_msg = f"[seq={seq_index}] checker_service 완료"
        print(f"[runs_api] [cid={correlation_id}] {log_msg}")
        execution_logs.append(log_msg)

        # 모든 결과 DB 저장/통계 업데이트를 서비스로 위임 (test_only가 아닐 때만)
        final_result_str = "OK"
        saved_results = []
        
        if not test_only:
            from services import result_service
            log_msg = f"[seq={seq_index}] 결과 저장 처리 시작"
            print(f"[runs_api] [cid={correlation_id}] {log_msg}")
            execution_logs.append(log_msg)
            final_result_str, saved_results = result_service.process_and_save_results(db, db_run, db_recipe, results_from_checkers, correlation_id=correlation_id, seq_index=seq_index)
            
            log_msg = f"[seq={seq_index}] 결과 저장 처리 완료: final_result={final_result_str}"
            print(f"[runs_api] [cid={correlation_id}] {log_msg}")
            execution_logs.append(log_msg)
        else:
            # test_only 모드: 결과만 계산하고 DB 저장/통계 업데이트는 스킵
            log_msg = f"[seq={seq_index}] 테스트 모드 - 결과 저장/통계 업데이트 스킵"
            print(f"[runs_api] [cid={correlation_id}] {log_msg}")
            execution_logs.append(log_msg)
            
            # 검사 결과에서 final_result 계산
            all_results_ok = True
            for result_list in results_from_checkers:
                for result_data in result_list:
                    if result_data.get("final_result", "NG") != "OK":
                        all_results_ok = False
                        break
            final_result_str = "OK" if all_results_ok else "NG"
        
        # 결과 이미지 생성 (이미지 서비스로 위임)
        result_image_data = None
        if run.test_image_path:
            try:
                # 검사 결과를 이미지 생성용 ROI 리스트로 변환
                log_msg = f"[seq={seq_index}] 이미지 생성용 ROI 빌드"
                print(f"[runs_api] [cid={correlation_id}] {log_msg}")
                execution_logs.append(log_msg)
                pattern_results, brightness_results, sliding_results = img_service.build_roi_lists(inspection_infos, results_from_checkers)
                
                log_msg = f"[seq={seq_index}] ROI 빌드 완료 (pattern={len(pattern_results)}, brightness={len(brightness_results)}, sliding={len(sliding_results)})"
                print(f"[runs_api] [cid={correlation_id}] {log_msg}")
                execution_logs.append(log_msg)

                # 결과 이미지 생성
                result_image_data = img_service.generate_result_image_base64(
                    run.test_image_path,
                    pattern_results,
                    brightness_results,
                    final_result_str,
                    sliding_results
                    )
                log_msg = f"[seq={seq_index}] 결과 이미지 생성 완료"
                print(f"[runs_api] [cid={correlation_id}] {log_msg}")
                execution_logs.append(log_msg)
            except Exception as e:
                log_msg = f"[seq={seq_index}] 결과 이미지 생성 오류: {e}"
                print(f"[runs_api] [cid={correlation_id}] {log_msg}")
                execution_logs.append(log_msg)
                result_image_data = None

        # 현재 결과 이미지는 서버 X 클라이언트에서 저장함 (Windows 경로 직접 접근 가능하며 ) -  ResultImageSaveService.cs에서 확인

        # 8. 응답 생성
        if test_only:
            # 테스트 모드: 임시 응답 데이터 생성
            response_data = {
                "run_id": 0,  # 테스트 모드에서는 run_id가 없음
                "recipe_id": run.recipe_id,
                "overall_result": final_result_str == "OK",
                "inspection_time": datetime.now(),
                "result_image_data": result_image_data,
                "execution_logs": execution_logs
            }
        else:
            response_data = {
                "run_id": db_run.run_id,
                "recipe_id": db_run.recipe_id,
                "overall_result": db_run.overall_result,
                "inspection_time": db_run.inspection_time,
                "result_image_data": result_image_data,
                "execution_logs": execution_logs
            }
        
        log_msg = f"[seq={seq_index}] === 요청 완료 ==="
        print(f"[runs_api] [cid={correlation_id}] {log_msg}")
        return schemas.InspectionRun(**response_data)
    except HTTPException:
        raise
    except Exception as e:
        print(f"[runs_api] 검사 실행 중 오류 발생: {type(e).__name__}: {e}")
        import traceback
        traceback.print_exc()
        raise HTTPException(status_code=500, detail=f"검사 실행 중 오류 발생: {str(e)}")
