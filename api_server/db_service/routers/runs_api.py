from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from typing import List, Optional, Dict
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
async def run_inspection(run: schemas.InspectionRunCreate, db: Session = Depends(database.get_db)):
    ''' 클라이언트에서 검사를 실행했을 때 '''
    try:
        db_recipe = crud.get_recipe(db, recipe_id=run.recipe_id)
        if not db_recipe:
            raise HTTPException(status_code=404, detail="해당 레시피를 찾을 수 없습니다.")

        db_run = crud.create_inspection_run(db, run=run)

        inspection_infos = crud.get_inspection_infos_by_recipe(db, recipe_id=run.recipe_id) # 저장된 레시피의 모든 검사 정보를 가져옴

        tasks_by_type: Dict[str, List[tables.InspectionInfo]] = {}
        for info in inspection_infos:
            if info.inspection_type not in tasks_by_type:
                tasks_by_type[info.inspection_type] = []
            tasks_by_type[info.inspection_type].append(info)

        # 기준 이미지 경로 가져오기
        reference_image_info = None
        template_image_path = None
        for info in inspection_infos:
            if info.inspection_type == "image":
                reference_image_info = info
                if info.parameters:
                    # parameters가 dict인지 문자열인지 확인
                    try:
                        params = info.parameters if isinstance(info.parameters, dict) else json.loads(info.parameters) if isinstance(info.parameters, str) else {}
                        # 클라이언트에서 TemplateImagePath (대문자 T)로 저장하므로 대문자로 접근
                        template_image_path = params.get("TemplateImagePath") or params.get("template_image_path")
                    except Exception as e:
                        print(f"기준 이미지 경로 파싱 오류: {e}, parameters: {info.parameters}")
                break
        
        if not template_image_path:
            raise HTTPException(status_code=400, detail="기준 이미지가 설정되지 않았습니다.")
        
        tasks_to_run = []
        async with httpx.AsyncClient() as client:
            for inspection_type, items in tasks_by_type.items():
                if inspection_type == "Pattern Match" or inspection_type == "Pattern":
                    service_url = "http://pattern_checker:8000/inspect"     # 패턴검사 컨테이너 주소
                    tasks_to_run.append(call_checker_service(client, service_url, items, template_image_path, run.test_image_path))
                elif inspection_type == "Brightness" or inspection_type == "Brightness Check":
                    service_url = "http://brightness_checker:8000/inspect"  # 명암검사 컨테이너 주소
                    tasks_to_run.append(call_checker_service(client, service_url, items, None, run.test_image_path))
        
            results_from_checkers = await asyncio.gather(*tasks_to_run)

        # 모든 결과 DB에 저장
        target_hour = db_run.inspection_time.replace(minute=0, second=0, microsecond=0)
        final_result_is_ok = True

        for result_list in results_from_checkers:
            for result_data_dict in result_list:

                try:
                    # 검사 서비스 응답을 InspectionResultCreate 형식으로 변환
                    # pattern_checker/brightness_checker는 final_result를 "OK"/"NG"로 반환
                    final_result_str = result_data_dict.get("final_result", "NG")
                    result_bool = (final_result_str == "OK")
                    
                    # details에 ROI 결과 포함
                    details = {
                        "final_result": final_result_str,
                        "roi_results": result_data_dict.get("roi_results", []),
                        "result_image_path": result_data_dict.get("result_image_path")
                    }
                    
                    result_schema = schemas.InspectionResultCreate(
                        result=result_bool,
                        details=details
                    )
                except Exception as e:
                    print(f"스키마 변환 오류: {e}, 데이터: {result_data_dict}")
                    final_result_is_ok = False
                    continue

                try:
                    db_result = crud.create_inspection_result(
                        db=db,
                        result=result_schema,
                        run_id=db_run.run_id,
                        inspection_id=result_data_dict.get("inspection_id", 0)
                    )

                    if not db_result.result:
                        final_result_is_ok = False

                    crud.increase_summary_count(
                        db=db,
                        model_id=db_recipe.model_id,
                        hour=target_hour,
                        is_ok=db_result.result
                    )
                except Exception as e:
                    print(f"DB 저장 오류: {e}")
                    import traceback
                    traceback.print_exc()
                    final_result_is_ok = False

        db_run.overall_result = final_result_is_ok
        db.commit()
        db.refresh(db_run)

        # 결과 이미지 생성
        result_image_data = None
        if run.test_image_path:
            try:
                # 검사 결과 수집 (패턴/명암 분리)
                pattern_results = []
                brightness_results = []
                
                for result_list in results_from_checkers:
                    for result_data_dict in result_list:
                        roi_results = result_data_dict.get("roi_results", [])
                        inspection_id = result_data_dict.get("inspection_id")
                        inspection_type = None
                        inspection_info = None
                        
                        # 어떤 검사 타입인지 확인 및 원본 ROI 설정 가져오기
                        for info in inspection_infos:
                            if info.inspection_id == inspection_id:
                                inspection_type = info.inspection_type
                                inspection_info = info
                                break
                        
                        if not inspection_info:
                            continue
                        
                        # 원본 ROI 설정에서 좌표 가져오기
                        try:
                            params = inspection_info.parameters if isinstance(inspection_info.parameters, dict) else json.loads(inspection_info.parameters) if isinstance(inspection_info.parameters, str) else {}
                            roi_list = params.get("RoiList", [])
                        except Exception as e:
                            print(f"ROI 설정 파싱 오류: {e}, parameters: {inspection_info.parameters}")
                            roi_list = []
                        
                        # ROI 결과와 원본 ROI를 이름으로 매칭
                        for roi_result in roi_results:
                            roi_name = roi_result.get("name", "")
                            original_roi = None
                            
                            # 원본 ROI 찾기
                            for roi_item in roi_list:
                                roi_data = roi_item.get("Roi", {})
                                if roi_data.get("Name") == roi_name:
                                    original_roi = roi_data
                                    break
                            
                            if not original_roi:
                                # 원본 ROI를 찾지 못하면 position 사용
                                position = roi_result.get("position", {})
                                x = position.get("x", 0)
                                y = position.get("y", 0)
                                w = position.get("width", 0)
                                h = position.get("height", 0)
                            else:
                                # 원본 ROI 좌표 사용
                                x = original_roi.get("X", 0)
                                y = original_roi.get("Y", 0)
                                w = original_roi.get("W", 0)
                                h = original_roi.get("H", 0)
                            
                            roi_data = {
                                "roi_id": roi_result.get("roi_id"),
                                "name": roi_name,
                                "x": x,
                                "y": y,
                                "width": w,
                                "height": h,
                                "result": roi_result.get("result", "NG"),
                                "score": roi_result.get("score"),
                                "mean_rgb": roi_result.get("mean_rgb")
                            }
                            
                            if inspection_type == "Pattern" or inspection_type == "Pattern Match":
                                pattern_results.append(roi_data)
                            elif inspection_type == "Brightness" or inspection_type == "Brightness Check":
                                brightness_results.append(roi_data)
                
                # 결과 이미지 생성
                result_image_data = generate_result_image_base64(
                    run.test_image_path,
                    pattern_results,
                    brightness_results,
                    "OK" if final_result_is_ok else "NG"
                )
            except Exception as e:
                print(f"결과 이미지 생성 오류: {e}")
                import traceback
                traceback.print_exc()
                result_image_data = None

        # 응답 생성 (result_image_data 포함)
        response_data = {
            "run_id": db_run.run_id,
            "recipe_id": db_run.recipe_id,
            "overall_result": db_run.overall_result,
            "inspection_time": db_run.inspection_time,
            "result_image_data": result_image_data
        }
        
        return schemas.InspectionRun(**response_data)
    except HTTPException:
        raise
    except Exception as e:
        print(f"검사 실행 중 오류 발생 (전체): {type(e).__name__}: {e}")
        import traceback
        traceback.print_exc()
        raise HTTPException(status_code=500, detail=f"검사 실행 중 오류 발생: {str(e)}")

async def call_checker_service(client: httpx.AsyncClient, service_url: str, items: List[tables.InspectionInfo], template_image_path: Optional[str] = None, test_image_path: Optional[str] = None):
    """
    검사 서비스 호출
    :param client: httpx 클라이언트
    :param service_url: 서비스 URL
    :param items: 검사 정보 리스트
    :param template_image_path: 템플릿 이미지 경로 (패턴 검사용)
    :param test_image_path: 테스트 이미지 경로
    """
    import json
    
    # 패턴 검사의 경우 PatternInspectionRequest 형식으로 변환
    if "pattern_checker" in service_url:
        # ROI 설정 추출
        roi_settings = []
        for item in items:
            if item.parameters:
                params = item.parameters if isinstance(item.parameters, dict) else json.loads(item.parameters) if isinstance(item.parameters, str) else {}
                roi_list = params.get("RoiList", [])
                for roi_item in roi_list:
                    roi_data = roi_item.get("Roi", {})
                    roi_settings.append({
                        "roi_id": None,
                        "name": roi_data.get("Name", ""),
                        "x": roi_data.get("X", 0),
                        "y": roi_data.get("Y", 0),
                        "width": roi_data.get("W", 0),
                        "height": roi_data.get("H", 0),
                        "ok_min": roi_item.get("MinScore"),
                        "ok_max": roi_item.get("MaxScore"),
                        "threshold": roi_item.get("Threshold"),
                        "is_selected": True
                    })
        
        payload = {
            "inspection_id": items[0].inspection_id if items else 0,
            "template_image_path": template_image_path or "",
            "test_image_path": test_image_path or "",
            "roi_settings": roi_settings,
            "parameters": None
        }
    else:
        # 명암 검사의 경우 BrightnessInspectionRequest 형식
        roi_settings = []
        for item in items:
            if item.parameters:
                params = item.parameters if isinstance(item.parameters, dict) else json.loads(item.parameters) if isinstance(item.parameters, str) else {}
                # Brightness ROI 설정 추출 (Pattern과 유사한 구조 가정)
                roi_list = params.get("RoiList", [])
                for roi_item in roi_list:
                    roi_data = roi_item.get("Roi", {})
                    roi_settings.append({
                        "roi_id": None,
                        "name": roi_data.get("Name", ""),
                        "x": roi_data.get("X", 0),
                        "y": roi_data.get("Y", 0),
                        "width": roi_data.get("W", 0),
                        "height": roi_data.get("H", 0),
                        "rgb_min": roi_item.get("RgbMin", 0.0),
                        "rgb_max": roi_item.get("RgbMax", 60.0),
                        "is_selected": True
                    })
        
        payload = {
            "inspection_id": items[0].inspection_id if items else 0,
            "test_image_path": test_image_path or "",
            "roi_settings": roi_settings,
            "parameters": None
        }

    try:
        response = await client.post(service_url, json=payload, timeout=30.0)
        response.raise_for_status()
        result = response.json()
        
        # 응답 형식에 따라 변환 (단일 객체인 경우 리스트로 변환)
        if isinstance(result, dict):
            return [result]
        return result
    except httpx.RequestError as e:
        return [{"inspection_id": info.inspection_id, "result": False, "details": {"error": f" 서비스 호출 실패: {service_url}"}} for info in items]


def load_image_from_path(image_path: str, color: bool = True) -> Optional[np.ndarray]:
    """파일 경로에서 이미지 로드"""
    import os
    try:
        # 파일 존재 여부 확인
        if not os.path.exists(image_path):
            print(f"이미지 파일이 존재하지 않습니다: {image_path}")
            return None
        
        if color:
            img = cv2.imread(image_path, cv2.IMREAD_COLOR)
            if img is None:
                # 한글 경로 등 특수한 경우를 위해 np.fromfile 사용
                try:
                    img_array = np.fromfile(image_path, np.uint8)
                    img = cv2.imdecode(img_array, cv2.IMREAD_COLOR)
                except Exception as e:
                    print(f"이미지 디코딩 오류: {image_path}, {e}")
                    return None
        else:
            img = cv2.imread(image_path, cv2.IMREAD_GRAYSCALE)
            if img is None:
                try:
                    img_array = np.fromfile(image_path, np.uint8)
                    img = cv2.imdecode(img_array, cv2.IMREAD_GRAYSCALE)
                except Exception as e:
                    print(f"이미지 디코딩 오류: {image_path}, {e}")
                    return None
        return img
    except Exception as e:
        print(f"이미지 로드 오류: {image_path}, {e}")
        import traceback
        traceback.print_exc()
        return None


def generate_result_image_base64(
    test_image_path: str,
    pattern_results: List[Dict],
    brightness_results: List[Dict],
    final_result: str
) -> Optional[str]:
    """결과 이미지 생성 및 base64 인코딩"""
    import os
    try:
        # 파일 존재 여부 먼저 확인
        if not test_image_path or not os.path.exists(test_image_path):
            print(f"테스트 이미지 파일이 존재하지 않습니다: {test_image_path}")
            return None
        
        # 테스트 이미지 로드 (그레이스케일로 먼저 로드)
        test_image_gray = load_image_from_path(test_image_path, color=False)
        if test_image_gray is None:
            # 그레이스케일 로드 실패 시 컬러로 시도
            test_image_bgr = load_image_from_path(test_image_path, color=True)
            if test_image_bgr is None:
                print(f"테스트 이미지를 로드할 수 없습니다: {test_image_path}")
                return None
            # 컬러를 그레이스케일로 변환
            test_image_gray = cv2.cvtColor(test_image_bgr, cv2.COLOR_BGR2GRAY)
        
        # 컬러 이미지로 변환
        result_image = cv2.cvtColor(test_image_gray, cv2.COLOR_GRAY2BGR)
        
        # 이미지 크기에 따른 동적 폰트 크기 및 박스 두께 계산
        img_height, img_width = result_image.shape[:2]
        img_diagonal = np.sqrt(img_width**2 + img_height**2)
        
        # 해상도에 비례한 폰트 크기 계산
        base_font_scale = 0.6
        font_scale = base_font_scale * (img_diagonal / 2000.0)
        font_scale = max(0.8, min(3.0, font_scale))
        
        # 박스 두께도 동적으로 조정
        box_thickness = max(2, int(3 * (img_diagonal / 2000.0)))
        box_thickness = min(10, box_thickness)
        
        # 텍스트 두께도 조정
        text_thickness = max(1, int(2 * (img_diagonal / 2000.0)))
        text_thickness = min(5, text_thickness)
        
        # 패턴 검사 결과 시각화
        for roi_result in pattern_results:
            x = roi_result.get("x", 0)
            y = roi_result.get("y", 0)
            w = roi_result.get("width", 0)
            h = roi_result.get("height", 0)
            result_str = roi_result.get("result", "NG")
            
            # ROI 영역 색상 결정 (OK: 초록색, NG: 빨간색)
            color = (0, 255, 0) if result_str == "OK" else (0, 0, 255)
            
            # ROI 사각형 그리기
            cv2.rectangle(result_image, (x, y), (x + w, y + h), color, box_thickness)
            
            # 패턴 검사: 유사도 점수 표시 (ROI 번호만 추출)
            roi_name = roi_result.get("name", "")
            # ROI 이름에서 숫자 추출 (예: "패턴 ROI 1" -> "1")
            roi_number_match = re.search(r'\d+', roi_name)
            roi_display = f"ROI {roi_number_match.group()}" if roi_number_match else "ROI"
            score = roi_result.get("score", 0.0)
            text = f"{roi_display}: {result_str} ({score:.2f})"
            
            # 텍스트 위치
            text_x = x
            text_y = y - 10 if y > 20 else y + 30
            
            # 텍스트 배경 박스 추가
            (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, text_thickness)
            cv2.rectangle(result_image, 
                         (text_x - 2, text_y - text_height - 2), 
                         (text_x + text_width + 2, text_y + baseline + 2), 
                         (0, 0, 0), -1)  # 검은색 배경
            
            cv2.putText(result_image, text, (text_x, text_y),
                       cv2.FONT_HERSHEY_SIMPLEX, font_scale, color, text_thickness)
        
        # 명암 검사 결과 시각화
        for roi_result in brightness_results:
            x = roi_result.get("x", 0)
            y = roi_result.get("y", 0)
            w = roi_result.get("width", 0)
            h = roi_result.get("height", 0)
            result_str = roi_result.get("result", "NG")
            
            # ROI 영역 색상 결정 (OK: 초록색, NG: 빨간색)
            color = (0, 255, 0) if result_str == "OK" else (0, 0, 255)
            
            # ROI 사각형 그리기
            cv2.rectangle(result_image, (x, y), (x + w, y + h), color, box_thickness)
            
            # 명암 검사: RGB 평균값 표시 (ROI 번호만 추출)
            roi_name = roi_result.get("name", "")
            # ROI 이름에서 숫자 추출 (예: "명암 ROI 1" -> "1")
            roi_number_match = re.search(r'\d+', roi_name)
            roi_display = f"ROI {roi_number_match.group()}" if roi_number_match else "ROI"
            mean_rgb = roi_result.get("mean_rgb", 0.0)
            text = f"{roi_display}: {result_str} (RGB={mean_rgb:.0f})"
            
            # 텍스트 위치
            text_x = x
            text_y = y - 10 if y > 20 else y + 30
            
            # 텍스트 배경 박스 추가
            (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, text_thickness)
            cv2.rectangle(result_image, 
                         (text_x - 2, text_y - text_height - 2), 
                         (text_x + text_width + 2, text_y + baseline + 2), 
                         (0, 0, 0), -1)  # 검은색 배경
            
            cv2.putText(result_image, text, (text_x, text_y),
                       cv2.FONT_HERSHEY_SIMPLEX, font_scale, color, text_thickness)
        
        # 최종 결과 표시 (더 크게) - 오른쪽 하단에 표시
        final_font_scale = font_scale * 2.0
        final_font_scale = min(5.0, final_font_scale)
        final_thickness = max(2, int(text_thickness * 1.5))
        final_color = (0, 255, 0) if final_result == "OK" else (0, 0, 255)
        final_text = f"Final Result: {final_result}"
        
        # 텍스트 크기 계산하여 오른쪽 하단 위치 계산
        (final_text_width, final_text_height), baseline = cv2.getTextSize(
            final_text, cv2.FONT_HERSHEY_SIMPLEX, final_font_scale, final_thickness)
        
        # 오른쪽 하단 위치 (여백 20px)
        final_text_x = img_width - final_text_width - 20
        final_text_y = img_height - 20
        
        cv2.putText(result_image, final_text, (final_text_x, final_text_y),
                   cv2.FONT_HERSHEY_SIMPLEX, final_font_scale, final_color, final_thickness)
        
        # 이미지를 JPEG로 인코딩하여 base64로 변환
        _, buffer = cv2.imencode('.jpg', result_image)
        image_base64 = base64.b64encode(buffer).decode('utf-8')
        
        return image_base64
        
    except Exception as e:
        print(f"결과 이미지 생성 오류: {e}")
        return None