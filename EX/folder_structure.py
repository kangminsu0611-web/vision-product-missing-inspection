"""
각 기능별 폴더 구조를 관리하는 모듈
"""
import os

def create_function_folders(model_path):
    """
    모델 폴더에 각 기능별 하위 폴더 생성
    
    Args:
        model_path: 모델의 전체 경로
        
    Returns:
        dict: 각 기능별 폴더 경로
    """
    if not model_path or not os.path.exists(model_path):
        return {}
    
    # 각 기능별 폴더 구조
    folder_structure = {
        "normal_data": "normal_images",
        "test_data": "test_images",
        "position_correction": "position_correction",
        "pattern_inspection": "pattern_inspection",
        "brightness_inspection": "brightness_inspection"
    }
    
    folders = {}
    
    for function_id, folder_name in folder_structure.items():
        folder_path = os.path.join(model_path, folder_name)
        folders[function_id] = folder_path
        
        # 폴더가 없으면 생성
        if not os.path.exists(folder_path):
            os.makedirs(folder_path, exist_ok=True)
    
    return folders

def get_function_folder(model_path, function_id):
    """
    특정 기능의 폴더 경로 반환
    
    Args:
        model_path: 모델의 전체 경로
        function_id: 기능 ID (normal_data, test_data, position_correction 등)
        
    Returns:
        str: 폴더 경로
    """
    folder_names = {
        "normal_data": "normal_images",
        "test_data": "test_images",
        "position_correction": "position_correction",
        "pattern_inspection": "pattern_inspection",
        "brightness_inspection": "brightness_inspection"
    }
    
    folder_name = folder_names.get(function_id)
    if folder_name is None:
        # 알 수 없는 function_id인 경우 에러 발생
        raise ValueError(f"알 수 없는 function_id: {function_id}. 가능한 값: {list(folder_names.keys())}")
    
    return os.path.join(model_path, folder_name)


