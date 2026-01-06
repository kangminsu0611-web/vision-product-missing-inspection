import traceback
from typing import List, Tuple
from datetime import datetime

import crud
from common import schemas
import tables


def process_and_save_results(db, db_run: tables.InspectionRuns, recipe: tables.Recipes, checker_results: List[List[dict]], correlation_id: str = "unknown", seq_index: int = 0) -> Tuple[str, List[tables.InspectionResults]]:
    """Checker 응답을 DB에 저장하고 요약 통계를 업데이트합니다.

    반환: (final_result_str, saved_results_list)
    final_result_str: "OK" if 모든 검사 OK, else "NG"
    """
    print(f"[result_service] [cid={correlation_id}] [seq={seq_index}] 진입: process_and_save_results run_id={db_run.run_id} checker_groups={len(checker_results)}")
    target_hour = db_run.inspection_time.replace(minute=0, second=0, microsecond=0)
    final_result_is_ok = True
    saved_results = []

    for result_list in checker_results:
        for result_data_dict in result_list:
            try:
                final_result_str = result_data_dict.get("final_result", "NG")
                result_bool = (final_result_str == "OK")

                details = {
                    "final_result": final_result_str,
                    "roi_results": result_data_dict.get("roi_results", []),
                    "result_image_path": result_data_dict.get("result_image_path")
                }

                result_schema = schemas.InspectionResultCreate(
                    result=result_bool,
                    details=details
                )
            except Exception:
                final_result_is_ok = False
                continue

            try:
                print(f"[result_service] [cid={correlation_id}] [seq={seq_index}] DB 저장 시도: inspection_id={result_data_dict.get('inspection_id')} final_result={result_data_dict.get('final_result')}")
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
                    model_id=recipe.model_id,
                    hour=target_hour,
                    is_ok=db_result.result
                )

                saved_results.append(db_result)
            except Exception:
                final_result_is_ok = False
                traceback.print_exc()
                continue

    db_run.overall_result = final_result_is_ok
    db.commit()
    db.refresh(db_run)

    return ("OK" if final_result_is_ok else "NG"), saved_results
