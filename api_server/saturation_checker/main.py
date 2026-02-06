from fastapi import FastAPI, HTTPException

from schemas import  SaturationInspectionRequest, SaturationInspectionResponse
from images import generate_result_image, load_image_from_path
from matching import run_saturation_inspection


app = FastAPI(title="Saturation_checker")


@app.post("/inspect", response_model=SaturationInspectionResponse)
async def inspect_saturation(request: SaturationInspectionRequest):
    """saturation (채도) 검사 실행"""
    try:
        print(f"[saturation_checker] 진입: inspection_id={request.inspection_id} test_image={request.test_image_path} roi_count={len(request.roi_settings)}")
        
        # 테스트 이미지 로드 (컬러 이미지)
        test_image_bgr = load_image_from_path(request.test_image_path, color=True)
        if test_image_bgr is None:
            raise HTTPException(status_code=400, detail=f"테스트 이미지를 로드할 수 없습니다: {request.test_image_path}")
        
        # ROI별 검사 수행
        roi_results = []
        for roi_setting in request.roi_settings:
            # 선택된 ROI만 검사
            if not roi_setting.is_selected:
                continue
            
            roi_result = run_saturation_inspection(test_image_bgr, roi_setting)
            if roi_result is not None:
                roi_results.append(roi_result)
        
        # 최종 판정 (모든 ROI가 OK면 최종 OK)
        final_result = 'OK' if all(r.result == 'OK' for r in roi_results) else 'NG'
        
        print(f"[saturation_checker] 검사 완료: final_result={final_result} roi_results={len(roi_results)}")
        
        # 테스트 실행을 위한 결과 이미지 생성
        result_image_path = None
        try:
            result_image_path = generate_result_image(
                test_image_path=request.test_image_path,
                roi_results=roi_results,
                final_result=final_result
            )
            print(f"[saturation_checker] 결과 반환: result_image_path={result_image_path}")
        except Exception as e:
            print(f"[saturation_checker] 결과 이미지 생성 실패: {e}")
        
        return SaturationInspectionResponse(
            inspection_id=request.inspection_id,
            roi_results=roi_results,
            final_result=final_result,
            result_image_path=result_image_path
        )
        
    except HTTPException:
        raise
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"검사 실행 중 오류 발생: {str(e)}")


@app.get("/")
async def read_root():
    return {"service": "saturation_checker", "status": "running"}
