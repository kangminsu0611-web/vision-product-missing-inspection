from sqlalchemy.orm import Session
import tables
from common import schemas
from datetime import datetime
from sqlalchemy import func, Date, or_

''' 모델들의 정보를 생성/조회/수정/삭제하는 명령어들을 함수화 '''

# --- Models CRUD -----------------------------------------------------------------------------------------------------------------
''' 모델 테이블의 자원 다루는 함수들 '''
def get_model(db: Session, model_id: int):
    return db.query(tables.Models).filter(tables.Models.model_id == model_id).first()

def get_model_by_name(db: Session, name: str):
    return db.query(tables.Models).filter(tables.Models.model_name == name).first()

def get_models(db: Session, skip: int = 0, limit: int = 100): # 페이지네이션 : skip번째부터 한 번에 limit 개씩 데이터 보여줌
    return db.query(tables.Models).offset(skip).limit(limit).all()

def create_model(db: Session, model: schemas.ModelCreate):
    db_model = tables.Models(model_name = model.model_name)
    db.add(db_model)
    db.commit()
    db.refresh(db_model)

    return db_model

def update_model(db: Session, model_id: int, model_update: schemas.ModelUpdate):
    db_model = db.query(tables.Models).filter(tables.Models.model_id == model_id).first()
    if db_model:
        update_data = model_update.model_dump(exclude_unset=True, exclude_none=True) # 요청받은 필드만 작업 + 무결성 유지
        for key, value in update_data.items():
            setattr(db_model, key, value)
        db.commit()
        db.refresh(db_model)

    return db_model

def delete_model(db: Session, model_id: int):
    """모델 및 관련 데이터 삭제 (계단식 삭제)"""
    db_model = db.query(tables.Models).filter(tables.Models.model_id == model_id).first()
    if not db_model:
        return None
    
    try:
        # 트랜잭션으로 묶기
        # 1. 관련 데이터 조회
        recipes = db.query(tables.Recipes).filter(tables.Recipes.model_id == model_id).all()
        recipe_ids = [r.recipe_id for r in recipes]
        parts = db.query(tables.Parts).filter(tables.Parts.model_id == model_id).all()
        part_ids = [p.part_id for p in parts]
        
        # 2. 검사 정보 조회 (레시피 또는 부품에 연결된 것)
        inspection_infos = []
        if recipe_ids or part_ids:
            conditions = []
            if recipe_ids:
                conditions.append(tables.InspectionInfo.recipe_id.in_(recipe_ids))
            if part_ids:
                conditions.append(tables.InspectionInfo.part_id.in_(part_ids))
            if conditions:
                inspection_infos = db.query(tables.InspectionInfo).filter(or_(*conditions)).all()
        
        inspection_ids = [info.inspection_id for info in inspection_infos]
        
        # 3. 검사 결과 삭제 (중복 제거)
        if inspection_ids:
            db.query(tables.InspectionResults).filter(
                tables.InspectionResults.inspection_id.in_(inspection_ids)
            ).delete(synchronize_session=False)
        
        # 4. 실행 기록 조회 및 결과 삭제
        if recipe_ids:
            run_ids = db.query(tables.InspectionRuns.run_id).filter(
                tables.InspectionRuns.recipe_id.in_(recipe_ids)
            ).all()
            run_ids = [r[0] for r in run_ids]
            
            if run_ids:
                # 실행 기록의 결과 삭제 (중복 방지: inspection_id로 이미 삭제된 것 제외)
                if inspection_ids:
                    db.query(tables.InspectionResults).filter(
                        tables.InspectionResults.run_id.in_(run_ids),
                        ~tables.InspectionResults.inspection_id.in_(inspection_ids)
                    ).delete(synchronize_session=False)
                else:
                    db.query(tables.InspectionResults).filter(
                        tables.InspectionResults.run_id.in_(run_ids)
                    ).delete(synchronize_session=False)
            
            # 실행 기록 삭제
            db.query(tables.InspectionRuns).filter(
                tables.InspectionRuns.recipe_id.in_(recipe_ids)
            ).delete(synchronize_session=False)
        
        # 5. 검사 정보 삭제
        if inspection_infos:
            for info in inspection_infos:
                db.delete(info)
        
        # 6. 레시피 삭제
        for recipe in recipes:
            db.delete(recipe)
        
        # 7. 부품 삭제
        for part in parts:
            db.delete(part)
        
        # 8. 요약 정보 삭제
        db.query(tables.ResultSummaries).filter(
            tables.ResultSummaries.model_id == model_id
        ).delete(synchronize_session=False)
        
        # 9. 모델 삭제
        db.delete(db_model)
        db.commit()
        
    except Exception as e:
        db.rollback()
        raise e
    
    return db_model
# ---------------------------------------------------------------------------------------------------------------------------------



# --- Recipes CRUD ----------------------------------------------------------------------------------------------------------------
''' 레시피 테이블의 자원 다루는 함수들 '''
def get_recipes_by_model(db: Session, model_id: int, skip: int = 0, limit: int = 100):
    return db.query(tables.Recipes).filter(tables.Recipes.model_id == model_id).offset(skip).limit(limit).all()

def get_recipe_by_model(db: Session, model_id: int, recipe_name: str):
    return db.query(tables.Recipes).filter(tables.Recipes.model_id == model_id, tables.Recipes.recipe_name == recipe_name).first()

def get_recipe(db: Session, recipe_id: int):
    return db.query(tables.Recipes).filter(tables.Recipes.recipe_id == recipe_id).first()

def create_recipe(db: Session, recipe: schemas.RecipeCreate):
    db_recipe = tables.Recipes(**recipe.model_dump())
    db.add(db_recipe)
    db.commit()
    db.refresh(db_recipe)
    return db_recipe

def update_recipe(db: Session, recipe_id: int, recipe_update: schemas.RecipeUpdate):
    db_recipe = db.query(tables.Recipes).filter(tables.Recipes.recipe_id == recipe_id).first()
    if db_recipe:
        update_data = recipe_update.model_dump(exclude_unset=True, exclude_none=True) # 요청받은 필드만 작업 + 무결성 유지
        for key, value in update_data.items():
            setattr(db_recipe, key, value)
        db.commit()
        db.refresh(db_recipe)
    return db_recipe

def delete_recipe(db: Session, recipe_id: int):
    db_recipe = db.query(tables.Recipes).filter(tables.Recipes.recipe_id == recipe_id).first()
    if db_recipe:
        db.delete(db_recipe)
        db.commit()

    return db_recipe
# ---------------------------------------------------------------------------------------------------------------------------------

# --- Relationship helper functions -----------------------------------------------------------------------------------------------
def get_recipe_by_id_and_model(db: Session, recipe_id: int, model_id: int):
    """Return the recipe if it exists and belongs to the given model_id, otherwise None."""
    return db.query(tables.Recipes).filter(
        tables.Recipes.recipe_id == recipe_id,
        tables.Recipes.model_id == model_id
    ).first()

def get_part_by_id_and_model(db: Session, part_id: int, model_id: int):
    """Return the part if it exists and belongs to the given model_id, otherwise None."""
    return db.query(tables.Parts).filter(
        tables.Parts.part_id == part_id,
        tables.Parts.model_id == model_id
    ).first()

def get_inspection_info_by_id_and_recipe(db: Session, inspection_id: int, recipe_id: int):
    """Return the inspection info if it exists and belongs to the given recipe_id, otherwise None."""
    return db.query(tables.InspectionInfo).filter(
        tables.InspectionInfo.inspection_id == inspection_id,
        tables.InspectionInfo.recipe_id == recipe_id
    ).first()

def get_run_by_id_and_recipe(db: Session, run_id: int, recipe_id: int):
    """Return the inspection run if it exists and belongs to the given recipe_id, otherwise None."""
    return db.query(tables.InspectionRuns).filter(
        tables.InspectionRuns.run_id == run_id,
        tables.InspectionRuns.recipe_id == recipe_id
    ).first()

def get_result_by_id_and_run(db: Session, single_inspec_id: int, run_id: int):
    """Return the inspection result if it exists and belongs to the given run_id, otherwise None."""
    return db.query(tables.InspectionResults).filter(
        tables.InspectionResults.single_inspec_id == single_inspec_id,
        tables.InspectionResults.run_id == run_id
    ).first()

# ---------------------------------------------------------------------------------------------------------------------------------



# --- Parts CRUD ------------------------------------------------------------------------------------------------------------------
''' 부품 테이블의 자원 다루는 함수들 '''
def get_part(db: Session, part_id: int):
    return db.query(tables.Parts).filter(tables.Parts.part_id == part_id).first()

def get_parts_by_model(db: Session, model_id: int, skip: int = 0, limit: int = 100):
    return db.query(tables.Parts).filter(tables.Parts.model_id == model_id).offset(skip).limit(limit).all()

def get_part_by_name_and_model(db: Session, model_id: int, part_name: str):
    ''' 부품 이름과 모델 id로 조회 '''
    return db.query(tables.Parts).filter(tables.Parts.model_id == model_id, tables.Parts.part_name == part_name).first()
    
def create_part(db: Session, part: schemas.PartCreate):
    db_part = tables.Parts(**part.model_dump())
    db.add(db_part)
    db.commit()
    db.refresh(db_part)
    return db_part

def update_part(db: Session, part_id: int, part_update: schemas.PartUpdate):
    db_part = db.query(tables.Parts).filter(tables.Parts.part_id == part_id).first()
    if db_part:
        update_data = part_update.model_dump(exclude_unset=True, exclude_none=True) # 요청받은 필드만 작업 + 무결성 유지
        for key, value in update_data.items():
            setattr(db_part, key, value)
        db.commit()
        db.refresh(db_part)
    return db_part

def delete_part(db: Session, part_id: int):
    db_part = db.query(tables.Parts).filter(tables.Parts.part_id == part_id).first()
    if db_part:
        db.delete(db_part)
        db.commit()
    return db_part
# ---------------------------------------------------------------------------------------------------------------------------------



# --- InspectionInfo CRUD ---------------------------------------------------------------------------------------------------------
''' 검사 정보 테이블의 자원 다루는 함수들 '''
def get_inspection_info(db: Session, inspection_id: int):
    return db.query(tables.InspectionInfo).filter(tables.InspectionInfo.inspection_id == inspection_id).first()

def get_inspection_infos(db: Session, recipe_id: int = None, model_id: int = None, skip: int = 0, limit: int = 100):
    query = db.query(tables.InspectionInfo)

    # 모델 아이디를 전달받는다면,
    if model_id is not None:
        # 레시피 테이블과 검사 정보 테이블을 조인 (recipe_id로)
        query = query.join(
            tables.Recipes,
            tables.InspectionInfo.recipe_id == tables.Recipes.recipe_id
            )

    # model_id가 전달된다면 레시피 테이블의 model_id와 같은 데이터들 불러옴
    if model_id is not None:
        query = query.filter(tables.Recipes.model_id == model_id)
    # recipe_id가 전달된다면 검사 정보의 recipe_id와 같은 데이터도 불러옴
    if recipe_id is not None:
        query = query.filter(tables.InspectionInfo.recipe_id == recipe_id)

    return query.order_by(tables.InspectionInfo.inspection_id.asc()).offset(skip).limit(limit).all() # 검사 id순으로 정렬


def get_inspection_infos_by_recipe(db: Session, recipe_id: int, skip: int = 0, limit: int = 100):
    return db.query(tables.InspectionInfo).filter(tables.InspectionInfo.recipe_id == recipe_id).offset(skip).limit(limit).all()

def get_inspection_info_by_recipe_name(db: Session, recipe_id: int, inspection_name: str):
    return db.query(tables.InspectionInfo).filter(
        tables.InspectionInfo.recipe_id == recipe_id,
        tables.InspectionInfo.inspection_name == inspection_name).first()

def create_inspection_info(db: Session, info: schemas.InspectionInfoCreate):
    db_info = tables.InspectionInfo(**info.model_dump())
    db.add(db_info)
    db.commit()
    db.refresh(db_info)
    return db_info

def update_inspection_info(db: Session, inspection_id: int, info_update: schemas.InspectionInfoUpdate):
    db_info = db.query(tables.InspectionInfo).filter(tables.InspectionInfo.inspection_id == inspection_id).first()

    if db_info:
        update_data = info_update.model_dump(exclude_unset=True, exclude_none=True) # 실제 요청에 포함시킨 필드만 딕셔너리로 변환
                                                                                    # 무결성 유지
        for key, value in update_data.items():
            setattr(db_info, key, value)

        db.commit()
        db.refresh(db_info)
    
    return db_info

def delete_inspection_info(db: Session, inspection_id: int):
    db_info = db.query(tables.InspectionInfo).filter(tables.InspectionInfo.inspection_id == inspection_id).first()

    if db_info:
        # 각각의 검사들(패턴,명암,특징점)의 실행 기록(결과)이 있어도 삭제하는 코드
        db.query(tables.InspectionResults).filter(
            tables.InspectionResults.inspection_id == inspection_id
        ).delete(synchronize_session=False)
        db.delete(db_info)
        db.commit()

    return db_info
# ---------------------------------------------------------------------------------------------------------------------------------



# --- InspectionRuns CRUD ---------------------------------------------------------------------------------------------------------
''' 검사 실행 테이블의 자원 다루는 함수들 '''
def get_inspection_run(db: Session, run_id: int):
    return db.query(tables.InspectionRuns).filter(tables.InspectionRuns.run_id == run_id).first()

def get_inspection_runs(db: Session, skip: int = 0, limit: int = 100):
    return db.query(tables.InspectionRuns).order_by(tables.InspectionRuns.inspection_time.desc()).offset(skip).limit(limit).all()

def get_inspection_runs_by_date(db: Session, start_date: datetime, end_date: datetime, skip: int = 0, limit: int = 100):
    return db.query(tables.InspectionRuns)\
        .filter(tables.InspectionRuns.inspection_time >= start_date, tables.InspectionRuns.inspection_time <= end_date)\
        .order_by(tables.InspectionRuns.inspection_time.desc())\
        .offset(skip).limit(limit).all()

def create_inspection_run(db: Session, run: schemas.InspectionRunCreate):
    # test_image_path, test_only는 DB에 저장하지 않으므로 제외
    run_data = run.model_dump(exclude={'test_image_path', 'test_only'})
    db_run = tables.InspectionRuns(**run_data)
    db.add(db_run)
    db.commit()
    db.refresh(db_run)

    return db_run
# ---------------------------------------------------------------------------------------------------------------------------------



# --- InspectionResults CRUD ------------------------------------------------------------------------------------------------------
''' 검사 결과 테이블의 자원 다루는 함수들 '''
def get_inspection_result(db: Session, single_inspec_id: int):
    return db.query(tables.InspectionResults).filter(tables.InspectionResults.single_inspec_id == single_inspec_id).first()

def get_inspection_results(db: Session, skip: int = 0, limit: int = 100, run_id: int = None, recipe_id: int = None, model_id: int = None):
    query = db.query(tables.InspectionResults)

    # model_id로 필터링이 필요한 경우, InspectionRuns와 Recipes 테이블을 조인
    if model_id is not None:
        query = query.join(
            tables.InspectionRuns,
            tables.InspectionResults.run_id == tables.InspectionRuns.run_id
            ).join(tables.Recipes,
                   tables.InspectionRuns.recipe_id == tables.Recipes.recipe_id)
    
    # recipe_id로 필터링이 필요한 경우, InspectionRuns 테이블을 조인
    elif recipe_id is not None:
        query = query.join(tables.InspectionRuns,
                           tables.InspectionRuns.run_id == tables.InspectionResults.run_id
                           )

    if model_id is not None:
        query = query.filter(tables.Recipes.model_id == model_id)
    
    if recipe_id is not None:
        # model_id 필터링 시 이미 조인되었으므로, 필터는 항상 추가 가능
        query = query.filter(tables.InspectionRuns.recipe_id == recipe_id)

    if run_id is not None:
        query = query.filter(tables.InspectionResults.run_id == run_id)

    # 최신 결과부터 정렬하여 반환
    return query.order_by(tables.InspectionResults.result_time.desc()).offset(skip).limit(limit).all()

def create_inspection_result(db: Session, result: schemas.InspectionResultCreate, run_id: int, inspection_id: int):
    db_result = tables.InspectionResults(**result.model_dump(), run_id=run_id, inspection_id=inspection_id)
    db.add(db_result)
    db.commit()
    db.refresh(db_result)

    return db_result
# ---------------------------------------------------------------------------------------------------------------------------------



# --- ResultSummaries CRUD --------------------------------------------------------------------------------------------------------
''' 결과 집계 테이블의 자원 다루는 함수들 '''
def get_summaries_by_model_and_hour_range(db: Session, model_id: int, start_hour: datetime, end_hour: datetime):
    ''' 시간별 집계 데이터 조회 '''
    return db.query(tables.ResultSummaries)\
        .filter(
            tables.ResultSummaries.model_id == model_id,
            tables.ResultSummaries.hour >= start_hour,
            tables.ResultSummaries.hour <= end_hour
        ).order_by(tables.ResultSummaries.hour.asc()).all()

def get_summaries_by_model_and_day_range(db: Session, model_id: int, start_day: datetime, end_day: datetime):
    ''' 일별 집계 데이터 조회 '''
    return db.query(
        func.date(tables.ResultSummaries.hour).label("day"),
        func.sum(tables.ResultSummaries.ok_count).label("total_ok_count"),
        func.sum(tables.ResultSummaries.ng_count).label("total_ng_count")
    ).filter(
        tables.ResultSummaries.model_id == model_id,
        tables.ResultSummaries.hour >= start_day,
        tables.ResultSummaries.hour <= end_day
    ).group_by(
        func.date(tables.ResultSummaries.hour)
    ).order_by(
        func.date(tables.ResultSummaries.hour).asc()
    ).all()

def increase_summary_count(db: Session, model_id: int, hour: datetime, is_ok: bool):
    ''' 결과 카운트 함수 '''
    # inspection_time이 이미 KST naive datetime으로 저장되므로 별도 변환 불필요
    hour_kst = hour

    db_summary = db.query(tables.ResultSummaries).filter(
        tables.ResultSummaries.model_id == model_id,
        tables.ResultSummaries.hour == hour_kst
    ).first()

    if not db_summary:
        if is_ok:
            db_summary = tables.ResultSummaries(hour=hour_kst, model_id=model_id, ok_count=1, ng_count=0)
        else:
            db_summary = tables.ResultSummaries(hour=hour_kst, model_id=model_id, ok_count=0, ng_count=1)
        db.add(db_summary)
    
    else:
        if is_ok:
            db_summary.ok_count += 1
        else:
            db_summary.ng_count += 1
    
    db.commit()
    db.refresh(db_summary)

    return db_summary


def get_roi_ng_counts_by_model_and_time_range(db: Session, model_id: int, start_time: datetime, end_time: datetime):
    '''
    모델·기간 조건으로 NG 결과만 조회한 뒤, details.roi_results에서 ROI별 NG 건수를 집계하여 반환.
    반환: [ {"inspection_id": int, "roi_name": str, "ng_count": int}, ... ]
    '''
    from collections import defaultdict
    q = (
        db.query(tables.InspectionResults)
        .join(tables.InspectionRuns, tables.InspectionResults.run_id == tables.InspectionRuns.run_id)
        .join(tables.Recipes, tables.InspectionRuns.recipe_id == tables.Recipes.recipe_id)
        .filter(
            tables.Recipes.model_id == model_id,
            tables.InspectionResults.result == False,
            tables.InspectionResults.result_time >= start_time,
            tables.InspectionResults.result_time <= end_time,
        )
    )
    rows = q.all()
    # (inspection_id, roi_name) -> ng_count
    counts = defaultdict(int)
    for row in rows:
        if not row.details or not isinstance(row.details, dict):
            continue
        roi_results = row.details.get("roi_results") or []
        for roi in roi_results:
            if not isinstance(roi, dict):
                continue
            if (roi.get("result") or "").upper() != "NG":
                continue
            name = roi.get("name") or roi.get("roi_name") or ""
            if name:
                counts[(row.inspection_id, name)] += 1
    return [
        {"inspection_id": ins_id, "roi_name": name, "ng_count": cnt}
        for (ins_id, name), cnt in counts.items()
    ]


# ---------------------------------------------------------------------------------------------------------------------------------
