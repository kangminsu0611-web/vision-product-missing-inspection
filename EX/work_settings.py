import customtkinter as ctk
from tkinter import filedialog, messagebox, simpledialog
import os
import json
from nomal_image import NormalDataAcquisitionWindow
from sample_image import ImageProcessingWindow
from position import PositionCorrectionWindow
from pattern_inspection import PatternInspectionWindow
from brightness_inspection import BrightnessInspectionWindow
from folder_structure import create_function_folders

# 테마 설정
ctk.set_appearance_mode("light")
ctk.set_default_color_theme("blue")

class WorkSettingsWindow(ctk.CTkToplevel):
    def __init__(self, parent, callback=None, selected_folder_path="", mode="create"):
        super().__init__(parent)
        
        # 윈도우 설정
        self.title("작업 설정")
        self.geometry("1200x800")
        self.resizable(False, False)
        
        # 배경색 통일
        self.configure(fg_color="gray85")
        
        # 부모 윈도우 참조
        self.parent = parent
        self.callback = callback
        self.mode = mode  # "create" 또는 "edit"
        
        # 현재 선택된 모델 (전달받은 폴더 경로 사용)
        if mode == "create":
            # 생성 모드: 부모 폴더 경로
            self.current_model_path = selected_folder_path
            self.current_model_name = ""
        else:
            # 수정 모드: 모델 폴더 경로
            self.current_model_path = selected_folder_path
            self.current_model_name = os.path.basename(selected_folder_path) if selected_folder_path else ""
        
        # 모달 상태 저장
        self.is_modal = True
        
        self.create_widgets()
        
        # 수정 모드일 때 기존 데이터 로드
        if self.mode == "edit":
            self.load_existing_data()
        
        # 창을 맨 앞으로 가져오기
        self.lift()
        self.focus_force()
        self.attributes('-topmost', True)
        self.after(100, lambda: self.attributes('-topmost', False))
        
    def create_widgets(self):
        # 메인 프레임
        main_frame = ctk.CTkFrame(self, fg_color="gray85")
        main_frame.pack(fill="both", expand=True, padx=10, pady=10)
        
        # 상단 헤더
        self.create_header(main_frame)
        
        # 메인 콘텐츠 영역
        content_frame = ctk.CTkFrame(main_frame, fg_color="gray85")
        content_frame.pack(fill="both", expand=True, pady=10)
        
        # 좌측 패널 (모델 관리)
        self.create_left_panel(content_frame)
        
        # 우측 패널 (기능 관리)
        self.create_right_panel(content_frame)
        
        # 하단 버튼들
        self.create_bottom_buttons(main_frame)
        
        # 모달 상태 저장 (초기값)
        self.is_modal = True
        
    def create_header(self, parent):
        """상단 헤더 생성"""
        header_frame = ctk.CTkFrame(parent, fg_color="gray85")
        header_frame.pack(fill="x", pady=(0, 10))
        
        # 제목 (왼쪽에 붙여서)
        title_label = ctk.CTkLabel(
            header_frame,
            text="작업 설정",
            font=ctk.CTkFont(size=24, weight="bold")
        )
        title_label.pack(side="left", padx=20, pady=15)
        
    def create_left_panel(self, parent):
        """좌측 패널 (모델 관리) 생성"""
        left_frame = ctk.CTkFrame(parent, fg_color="gray85")
        left_frame.pack(side="left", fill="both", expand=True, padx=(0, 5))
        
        # 모델 선택 영역
        model_frame = ctk.CTkFrame(left_frame, fg_color="white")
        model_frame.pack(fill="both", expand=True, pady=10)
        
        # 모델 선택 제목
        model_title = ctk.CTkLabel(
            model_frame,
            text="모델 관리",
            font=ctk.CTkFont(size=18, weight="bold")
        )
        model_title.pack(pady=15)
        
        # 폴더 선택 버튼
        select_folder_btn = ctk.CTkButton(
            model_frame,
            text="📁 폴더(모델) 선택",
            width=200,
            height=50,
            font=ctk.CTkFont(size=16, weight="bold"),
            command=self.select_folder
        )
        select_folder_btn.pack(pady=20)
        
        # 선택된 모델 정보 표시
        self.model_info_frame = ctk.CTkFrame(model_frame, fg_color="gray95")
        self.model_info_frame.pack(fill="x", padx=20, pady=10)
        
        # 초기 모델 정보 설정 (모드에 따라 다르게)
        if self.mode == "create":
            initial_text = "모델 이름을 지정해주세요"
        else:
            initial_text = f"선택된 모델: {self.current_model_name}" if self.current_model_name else "선택된 모델: 없음"
            
        self.model_name_label = ctk.CTkLabel(
            self.model_info_frame,
            text=initial_text,
            font=ctk.CTkFont(size=14)
        )
        self.model_name_label.pack(pady=10)
        
        # 모델 이름 변경/생성 버튼 (모드에 따라 다르게)
        if self.mode == "create":
            button_text = "📝 새 모델 이름 지정"
            button_color = "green"
            hover_color = "darkgreen"
            command = self.create_new_model
        else:  # edit mode
            button_text = "✏️ 모델 이름 변경"
            button_color = "orange"
            hover_color = "darkorange"
            command = self.rename_model
            
        model_btn = ctk.CTkButton(
            model_frame,
            text=button_text,
            width=200,
            height=40,
            font=ctk.CTkFont(size=14),
            fg_color=button_color,
            hover_color=hover_color,
            command=command
        )
        model_btn.pack(pady=10)
        
        # 모델 정보 표시
        info_frame = ctk.CTkFrame(model_frame, fg_color="gray90")
        info_frame.pack(fill="x", padx=20, pady=10)
        
        # 초기 경로 정보 설정
        initial_path = f"경로: {self.current_model_path}" if self.current_model_path else "경로: -"
        self.model_path_label = ctk.CTkLabel(
            info_frame,
            text=initial_path,
            font=ctk.CTkFont(size=12),
            text_color="gray60"
        )
        self.model_path_label.pack(pady=5)
        
    def create_right_panel(self, parent):
        """우측 패널 (기능 관리) 생성"""
        right_frame = ctk.CTkFrame(parent, fg_color="gray85")
        right_frame.pack(side="right", fill="both", expand=True, padx=(5, 0))
        
        # 상단 기능 추가 버튼들
        self.create_function_buttons(right_frame)
        
        # 추가된 작업 목록 영역
        tasks_frame = ctk.CTkFrame(right_frame, fg_color="white")
        tasks_frame.pack(fill="both", expand=True, pady=10)
        
        # 작업 목록 제목
        tasks_title = ctk.CTkLabel(
            tasks_frame,
            text="추가된 작업 목록",
            font=ctk.CTkFont(size=18, weight="bold")
        )
        tasks_title.pack(pady=15)
        
        # 작업 목록 스크롤 프레임
        self.tasks_scroll_frame = ctk.CTkScrollableFrame(tasks_frame, height=400)
        self.tasks_scroll_frame.pack(fill="both", expand=True, padx=20, pady=10)
        
        # 추가된 작업들 저장용
        self.added_tasks = []
        
        # 각 작업별 데이터 저장 (이미지 경로, 설정값 등)
        self.task_data = {}
        
        # 초기 작업 목록 표시
        self.update_tasks_list()
        
    def create_function_buttons(self, parent):
        """상단 기능 추가 버튼들 생성"""
        buttons_frame = ctk.CTkFrame(parent, fg_color="white")
        buttons_frame.pack(fill="x", pady=10)
        
        # 기능 추가 제목
        add_title = ctk.CTkLabel(
            buttons_frame,
            text="기능 추가",
            font=ctk.CTkFont(size=16, weight="bold")
        )
        add_title.pack(pady=10)
        
        # 기능 버튼들
        functions = [
            ("정상이미지 취득", "📷", "normal_data"),
            ("테스트 이미지 취득", "🧪", "test_data"),
            ("위치 보정", "🎯", "position"),
            ("패턴 검사", "🔍", "pattern_inspection"),
            ("명암 검사", "💡", "brightness_inspection")
        ]
        
        # 버튼들을 가로로 배치
        button_container = ctk.CTkFrame(buttons_frame, fg_color="transparent")
        button_container.pack(fill="x", padx=20, pady=10)
        
        for name, icon, function_id in functions:
            btn = ctk.CTkButton(
                button_container,
                text=f"{icon} {name}",
                width=150,
                height=40,
                font=ctk.CTkFont(size=12),
                command=lambda fid=function_id, n=name, i=icon: self.add_function(fid, n, i)
            )
            btn.pack(side="left", padx=5)
            
    def add_function(self, function_id, name, icon):
        """기능 추가"""
        # 생성 모드이고 모델이 생성되지 않은 경우 경고
        if self.mode == "create" and not self.current_model_name:
            messagebox.showwarning("경고", "먼저 모델을 생성해주세요.\n1. 폴더 선택\n2. 새 모델 이름 지정\n3. 확인 버튼 클릭")
            return
        
        # 새 작업 추가 (중복 허용)
        new_task = {
            'id': function_id,
            'name': name,
            'icon': icon,
            'order': len(self.added_tasks) + 1
        }
        self.added_tasks.append(new_task)
        
        # 작업 목록 업데이트
        self.update_tasks_list()
        
    def update_tasks_list(self):
        """작업 목록 업데이트"""
        # 기존 위젯들 제거
        for widget in self.tasks_scroll_frame.winfo_children():
            widget.destroy()
            
        if not self.added_tasks:
            # 작업이 없을 때
            empty_label = ctk.CTkLabel(
                self.tasks_scroll_frame,
                text="추가된 작업이 없습니다.\n상단 버튼을 클릭하여 작업을 추가하세요.",
                font=ctk.CTkFont(size=14),
                text_color="gray60"
            )
            empty_label.pack(pady=50)
            return
            
        # 추가된 작업들 표시
        for i, task in enumerate(self.added_tasks, 1):
            # 작업 항목 프레임
            task_frame = ctk.CTkFrame(self.tasks_scroll_frame, fg_color="gray95")
            task_frame.pack(fill="x", pady=5)
            
            # 작업 번호와 아이콘
            header_frame = ctk.CTkFrame(task_frame, fg_color="transparent")
            header_frame.pack(fill="x", padx=10, pady=5)
            
            # 번호
            number_label = ctk.CTkLabel(
                header_frame,
                text=f"{i}.",
                font=ctk.CTkFont(size=14, weight="bold"),
                width=30
            )
            number_label.pack(side="left")
            
            # 아이콘
            icon_label = ctk.CTkLabel(
                header_frame,
                text=task['icon'],
                font=ctk.CTkFont(size=16),
                width=30
            )
            icon_label.pack(side="left", padx=(0, 10))
            
            # 작업 이름
            name_label = ctk.CTkLabel(
                header_frame,
                text=task['name'],
                font=ctk.CTkFont(size=14, weight="bold"),
                anchor="w"
            )
            name_label.pack(side="left", fill="x", expand=True)
            
            # 작업 버튼들
            button_frame = ctk.CTkFrame(task_frame, fg_color="transparent")
            button_frame.pack(fill="x", padx=10, pady=5)
            
            # 설정 버튼
            settings_btn = ctk.CTkButton(
                button_frame,
                text="⚙️ 설정",
                width=80,
                height=30,
                font=ctk.CTkFont(size=12),
                command=lambda fid=task['id']: self.open_function_settings(fid)
            )
            settings_btn.pack(side="left", padx=(0, 5))
            
            # 삭제 버튼
            delete_btn = ctk.CTkButton(
                button_frame,
                text="🗑️ 삭제",
                width=80,
                height=30,
                font=ctk.CTkFont(size=12),
                fg_color="red",
                hover_color="darkred",
                command=lambda task_id=task['id']: self.remove_task(task_id)
            )
            delete_btn.pack(side="left")
            
    def remove_task(self, task_id):
        """작업 제거"""
        # 작업 찾기
        task_to_remove = None
        for task in self.added_tasks:
            if task['id'] == task_id:
                task_to_remove = task
                break
                
        if not task_to_remove:
            return
            
        # 삭제 확인
        result = messagebox.askyesno(
            "작업 삭제 확인",
            f"'{task_to_remove['name']}' 작업을 삭제하시겠습니까?"
        )
        
        if result:
            try:
                # 실제 파일/폴더 삭제
                self.delete_task_files(task_id)
                
                # 작업 제거
                self.added_tasks.remove(task_to_remove)
                
                # 해당 작업의 데이터도 제거
                if task_id == "normal_data":
                    self.task_data.pop('normal_image', None)
                elif task_id == "test_data":
                    self.task_data.pop('test_images', None)
                elif task_id == "position":
                    self.task_data.pop('position_params', None)
                elif task_id == "pattern_inspection":
                    self.task_data.pop('pattern_inspection', None)
                elif task_id == "brightness_inspection":
                    self.task_data.pop('brightness_inspection', None)
                
                # 순서 재정렬
                for i, task in enumerate(self.added_tasks, 1):
                    task['order'] = i
                    
                # 목록 업데이트
                self.update_tasks_list()
                
                messagebox.showinfo("삭제 완료", f"'{task_to_remove['name']}' 설정이 삭제되었습니다.")
                
            except Exception as e:
                messagebox.showerror("삭제 오류", f"삭제 중 오류가 발생했습니다:\n{e}")
    
    def delete_task_files(self, task_id):
        """작업별 파일/폴더 삭제"""
        from folder_structure import get_function_folder
        import shutil
        
        if task_id == "normal_data":
            # 정상 이미지 폴더 삭제
            normal_dir = get_function_folder(self.current_model_path, "normal_data")
            if os.path.exists(normal_dir):
                shutil.rmtree(normal_dir)
                print(f"DEBUG: 정상 이미지 폴더 삭제 = {normal_dir}")
        
        elif task_id == "test_data":
            # 테스트 이미지 폴더 삭제
            test_dir = get_function_folder(self.current_model_path, "test_data")
            if os.path.exists(test_dir):
                shutil.rmtree(test_dir)
                print(f"DEBUG: 테스트 이미지 폴더 삭제 = {test_dir}")
        
        elif task_id == "position":
            # 위치 보정 폴더 삭제
            position_dir = get_function_folder(self.current_model_path, "position_correction")
            if os.path.exists(position_dir):
                shutil.rmtree(position_dir)
                print(f"DEBUG: 위치 보정 폴더 삭제 = {position_dir}")
        
        elif task_id == "pattern_inspection":
            # 패턴 검사 폴더 삭제
            pattern_dir = get_function_folder(self.current_model_path, "pattern_inspection")
            if os.path.exists(pattern_dir):
                shutil.rmtree(pattern_dir)
                print(f"DEBUG: 패턴 검사 폴더 삭제 = {pattern_dir}")
        elif task_id == "brightness_inspection":
            # 명암 검사 폴더 삭제
            brightness_dir = get_function_folder(self.current_model_path, "brightness_inspection")
            if os.path.exists(brightness_dir):
                shutil.rmtree(brightness_dir)
                print(f"DEBUG: 명암 검사 폴더 삭제 = {brightness_dir}")
            
    def create_bottom_buttons(self, parent):
        """하단 버튼들 생성"""
        button_frame = ctk.CTkFrame(parent, fg_color="gray85")
        button_frame.pack(fill="x", pady=10)
        
        # 취소 버튼
        cancel_btn = ctk.CTkButton(
            button_frame,
            text="취소",
            width=100,
            height=40,
            font=ctk.CTkFont(size=14, weight="bold"),
            command=self.cancel
        )
        cancel_btn.pack(side="right", padx=(10, 0))
        
        # 확인 버튼
        self.confirm_btn = ctk.CTkButton(
            button_frame,
            text="확인",
            width=100,
            height=40,
            font=ctk.CTkFont(size=14, weight="bold"),
            command=self.confirm
        )
        self.confirm_btn.pack(side="right")
        
    def select_folder(self):
        """폴더(모델) 선택"""
        folder_path = filedialog.askdirectory(
            title="모델 폴더를 선택하세요",
            initialdir=os.getcwd()
        )
        
        if folder_path:
            self.current_model_path = folder_path
            self.current_model_name = os.path.basename(folder_path)
            
            # 모델 정보 업데이트
            self.model_name_label.configure(text=f"선택된 모델: {self.current_model_name}")
            self.model_path_label.configure(text=f"경로: {folder_path}")
            
            messagebox.showinfo("모델 선택", f"모델 '{self.current_model_name}'이 선택되었습니다.")
            
    def create_new_model(self):
        """새 모델 이름 지정 (저장은 확인 버튼에서)"""
        if not self.current_model_path:
            messagebox.showwarning("경고", "먼저 폴더를 선택해주세요.")
            return
            
        # 다이얼로그를 맨 앞으로 가져오기
        self.lift()
        self.focus_force()
        
        new_name = simpledialog.askstring(
            "새 모델 이름 지정",
            "새로운 모델 이름을 입력하세요:",
            initialvalue="새_모델",
            parent=self
        )
        
        if new_name:
            # 정보 업데이트 (저장하지 않고 표시만)
            self.current_model_name = new_name
            # current_model_path는 변경하지 않고, 표시용 경로만 계산
            display_path = os.path.join(self.current_model_path, new_name)
            self.model_name_label.configure(text=f"생성할 모델: {self.current_model_name}")
            self.model_path_label.configure(text=f"생성 경로: {display_path}")
                
    def rename_model(self):
        """모델 이름 변경"""
        if not self.current_model_path:
            messagebox.showwarning("경고", "먼저 모델을 선택해주세요.")
            return
        
        # 다이얼로그를 맨 앞으로 가져오기
        self.lift()
        self.focus_force()
        
        new_name = simpledialog.askstring(
            "모델 이름 변경",
            f"새로운 모델 이름을 입력하세요:\n(현재: {self.current_model_name})",
            initialvalue=self.current_model_name,
            parent=self
        )
        
        if new_name and new_name != self.current_model_name:
            try:
                # 폴더 이름 변경
                parent_dir = os.path.dirname(self.current_model_path)
                new_path = os.path.join(parent_dir, new_name)
                os.rename(self.current_model_path, new_path)
                
                # 정보 업데이트
                self.current_model_path = new_path
                self.current_model_name = new_name
                self.model_name_label.configure(text=f"선택된 모델: {self.current_model_name}")
                self.model_path_label.configure(text=f"경로: {new_path}")
                
                messagebox.showinfo("성공", f"모델 이름이 '{new_name}'으로 변경되었습니다.")
                
            except Exception as e:
                messagebox.showerror("오류", f"모델 이름 변경 중 오류가 발생했습니다:\n{e}")
                
    def open_function_settings(self, function_id):
        """기능 설정 열기"""
        # 생성 모드이고 모델이 생성되지 않은 경우 경고
        if self.mode == "create" and not self.current_model_name:
            messagebox.showwarning("경고", "먼저 모델을 생성해주세요.\n1. 폴더 선택\n2. 새 모델 이름 지정\n3. 확인 버튼 클릭")
            return
        
        # 현재 모델 경로 확인 및 디버깅
        print(f"DEBUG: current_model_path = {self.current_model_path}")
        print(f"DEBUG: current_model_name = {self.current_model_name}")
        print(f"DEBUG: mode = {self.mode}")
        
        if function_id == "normal_data":
            # 정상이미지 취득 창 열기 (데이터 반환 모드)
            save_dir = self.current_model_path if hasattr(self, 'current_model_path') and self.current_model_path else None
            print(f"DEBUG: 정상 이미지 저장 경로 = {save_dir}")
            
            # 기존 이미지 경로 가져오기
            existing_image_path = self.task_data.get('normal_image')
            print(f"DEBUG: 기존 정상 이미지 경로 = {existing_image_path}")
            
            normal_window = NormalDataAcquisitionWindow(self, save_directory=save_dir, return_data=True, existing_image_path=existing_image_path)
            normal_window.lift()
            normal_window.focus_force()
            normal_window.grab_set()
            # 창이 닫힌 후 선택된 이미지 경로 가져오기
            self.wait_window(normal_window)
            
            # 작업 수정 창을 최상단으로 가져오기 (강제)
            self.after(100, lambda: self.lift())
            self.after(100, lambda: self.focus_force())
            self.after(100, lambda: self.attributes('-topmost', True))
            self.after(200, lambda: self.attributes('-topmost', False))
            
            if hasattr(normal_window, 'selected_image_path') and normal_window.selected_image_path:
                self.task_data['normal_image'] = normal_window.selected_image_path
                print(f"DEBUG: 선택된 정상 이미지 = {normal_window.selected_image_path}")
        elif function_id == "test_data":
            # 테스트 이미지 취득 창 열기 (데이터 반환 모드)
            save_dir = self.current_model_path if hasattr(self, 'current_model_path') and self.current_model_path else None
            print(f"DEBUG: 테스트 이미지 저장 경로 = {save_dir}")
            
            # 기존 이미지 경로 가져오기
            existing_image_paths = self.task_data.get('test_images', [])
            print(f"DEBUG: 기존 테스트 이미지 경로들 = {existing_image_paths}")
            
            test_window = ImageProcessingWindow(self, save_directory=save_dir, return_data=True, existing_image_paths=existing_image_paths)
            test_window.lift()
            test_window.focus_force()
            test_window.grab_set()
            # 창이 닫힌 후 선택된 이미지 경로 가져오기
            self.wait_window(test_window)
            
            # 작업 수정 창을 최상단으로 가져오기 (강제)
            self.after(100, lambda: self.lift())
            self.after(100, lambda: self.focus_force())
            self.after(100, lambda: self.attributes('-topmost', True))
            self.after(200, lambda: self.attributes('-topmost', False))
            
            if hasattr(test_window, 'selected_images') and test_window.selected_images:
                self.task_data['test_images'] = test_window.selected_images
                print(f"DEBUG: 선택된 테스트 이미지들 = {test_window.selected_images}")
        elif function_id == "position":
            # 위치 보정 창 열기
            save_dir = self.current_model_path if hasattr(self, 'current_model_path') and self.current_model_path else None
            print(f"DEBUG: 위치 보정 저장 경로 = {save_dir}")
            
            # 선택된 이미지 경로 전달
            normal_image = self.task_data.get('normal_image')
            test_images = self.task_data.get('test_images', [])
            test_image = test_images[0] if test_images else None
            
            position_window = PositionCorrectionWindow(
                self, 
                save_directory=save_dir,
                normal_image_path=normal_image,
                test_image_path=test_image
            )
            position_window.lift()
            position_window.focus_force()
            position_window.grab_set()
            # 창이 닫힌 후 설정값 가져오기
            self.wait_window(position_window)
            
            # 작업 수정 창을 최상단으로 가져오기 (강제)
            self.after(100, lambda: self.lift())
            self.after(100, lambda: self.focus_force())
            self.after(100, lambda: self.attributes('-topmost', True))
            self.after(200, lambda: self.attributes('-topmost', False))
            
            if hasattr(position_window, 'angle_start') and position_window.angle_start:
                self.task_data['position_params'] = {
                    'angle_start': position_window.angle_start,
                    'angle_end': position_window.angle_end,
                    'threshold': position_window.threshold_value
                }
                print(f"DEBUG: 위치 보정 설정 = {self.task_data['position_params']}")
        elif function_id == "pattern_inspection":
            # 패턴 검사 창 열기
            save_dir = self.current_model_path if hasattr(self, 'current_model_path') and self.current_model_path else None
            print(f"DEBUG: 패턴 검사 저장 경로 = {save_dir}")
            
            # 정상 이미지 경로 전달 (자동 로드)
            normal_image = self.task_data.get('normal_image')
            
            # 기존 ROI 목록 전달
            existing_roi_list = self.task_data.get('pattern_inspection', [])
            print(f"DEBUG: 기존 ROI 목록 = {len(existing_roi_list)}개")
            
            pattern_window = PatternInspectionWindow(
                self,
                save_directory=save_dir,
                normal_image_path=normal_image,
                existing_roi_list=existing_roi_list
            )
            pattern_window.lift()
            pattern_window.focus_force()
            pattern_window.grab_set()
            # 창이 닫힌 후 ROI 데이터 가져오기
            self.wait_window(pattern_window)
            
            # 작업 수정 창을 최상단으로 가져오기
            self.lift()
            self.focus_force()
            
            if hasattr(pattern_window, 'roi_list') and pattern_window.roi_list:
                self.task_data['pattern_inspection'] = pattern_window.roi_list
                print(f"DEBUG: 패턴 검사 ROI = {len(pattern_window.roi_list)}개")
        elif function_id == "brightness_inspection":
            # 명암 검사 창 열기
            save_dir = self.current_model_path if hasattr(self, 'current_model_path') and self.current_model_path else None
            print(f"DEBUG: 명암 검사 저장 경로 = {save_dir}")

            # 정상 이미지 경로 전달 (자동 로드)
            normal_image = self.task_data.get('normal_image')

            # 기존 ROI 목록 및 설정 전달
            existing_roi_list = self.task_data.get('brightness_inspection_rois', [])
            existing_settings = self.task_data.get('brightness_inspection_settings', {})
            try:
                brightness_window = BrightnessInspectionWindow(
                    self,
                    save_directory=save_dir,
                    normal_image_path=normal_image,
                    existing_roi_list=existing_roi_list,
                    existing_settings=existing_settings
                )
                brightness_window.lift()
                brightness_window.focus_force()
                brightness_window.grab_set()
                self.wait_window(brightness_window)
                # 최상단 복귀
                self.after(100, lambda: self.lift())
                self.after(100, lambda: self.focus_force())
                self.after(100, lambda: self.attributes('-topmost', True))
                self.after(200, lambda: self.attributes('-topmost', False))
                if hasattr(brightness_window, 'roi_list') and brightness_window.roi_list:
                    self.task_data['brightness_inspection_rois'] = brightness_window.roi_list
                    self.task_data['brightness_inspection_settings'] = brightness_window.settings
                    print(f"DEBUG: 명암 검사 ROI = {len(brightness_window.roi_list)}개, 설정 = {brightness_window.settings}")
            except Exception as e:
                messagebox.showerror("오류", f"명암 검사 창 실행 중 오류가 발생했습니다:\n{e}")
        
            
    def confirm(self):
        """확인 - 모든 데이터 저장"""
        # 생성 모드일 때 실제로 폴더 생성
        if self.mode == "create" and self.current_model_name:
            try:
                # 새 모델 폴더 생성
                new_model_path = os.path.join(self.current_model_path, self.current_model_name)
                os.makedirs(new_model_path, exist_ok=True)
                
                # 각 기능별 폴더 자동 생성
                create_function_folders(new_model_path)
                
                # 생성된 모델 경로로 업데이트 (이 후 작업을 위해)
                self.current_model_path = new_model_path
                
            except Exception as e:
                messagebox.showerror("오류", f"모델 생성 중 오류가 발생했습니다:\n{e}")
                return
        
        # 이제 모든 작업 데이터 저장 (추가된 작업만)
        try:
            # 추가된 작업 목록 확인
            task_ids = [task['id'] for task in self.added_tasks]
            
            # 정상 이미지 저장 (normal_data 작업이 있는 경우)
            if 'normal_data' in task_ids and 'normal_image' in self.task_data and self.task_data['normal_image']:
                self.save_normal_image()
            
            # 테스트 이미지 저장 (test_data 작업이 있는 경우)
            if 'test_data' in task_ids and 'test_images' in self.task_data and self.task_data['test_images']:
                self.save_test_images()
            
            # 위치 보정 설정 저장 (position 작업이 있고 설정도 있는 경우)
            if 'position' in task_ids and 'position_params' in self.task_data:
                self.save_position_settings()
            
            # 패턴 검사 저장 (pattern_inspection 작업이 있고 ROI가 있는 경우)
            if 'pattern_inspection' in task_ids and 'pattern_inspection' in self.task_data:
                if self.task_data['pattern_inspection']:  # ROI가 있는지 확인
                    self.save_pattern_inspection()
                
            # 명암 검사 저장 (brightness_inspection 작업이 있고 ROI가 있는 경우)
            if 'brightness_inspection' in task_ids and 'brightness_inspection_rois' in self.task_data:
                if self.task_data['brightness_inspection_rois']:  # ROI가 있는지 확인
                    self.save_brightness_inspection()
                
        except Exception as e:
            messagebox.showerror("오류", f"데이터 저장 중 오류가 발생했습니다:\n{e}")
            return
        
        # 창 닫기
        self.grab_release()
        self.destroy()
    
    def save_normal_image(self):
        """정상 이미지 저장"""
        from folder_structure import get_function_folder
        
        save_dir = get_function_folder(self.current_model_path, "normal_data")
        os.makedirs(save_dir, exist_ok=True)
        
        _, ext = os.path.splitext(self.task_data['normal_image'])
        filename = "normal_image"
        save_path = os.path.join(save_dir, f"{filename}{ext}")
        
        counter = 1
        while os.path.exists(save_path):
            save_path = os.path.join(save_dir, f"{filename}_{counter}{ext}")
            counter += 1
        
        # 이미지 복사
        import shutil
        shutil.copy2(self.task_data['normal_image'], save_path)
        print(f"DEBUG: 정상 이미지 저장 완료 = {save_path}")
    
    def load_existing_data(self):
        """수정 모드에서 기존 데이터 로드"""
        try:
            from folder_structure import get_function_folder
            
            # 정상 이미지 로드
            normal_dir = get_function_folder(self.current_model_path, "normal_data")
            if os.path.exists(normal_dir):
                normal_files = [f for f in os.listdir(normal_dir) 
                              if f.lower().endswith(('.jpg', '.jpeg', '.png', '.bmp', '.tiff'))]
                if normal_files:
                    normal_path = os.path.join(normal_dir, normal_files[0])
                    self.task_data['normal_image'] = normal_path
                    print(f"DEBUG: 기존 정상 이미지 로드 = {normal_path}")
            
            # 테스트 이미지 로드
            test_dir = get_function_folder(self.current_model_path, "test_data")
            if os.path.exists(test_dir):
                test_files = [f for f in os.listdir(test_dir) 
                            if f.lower().endswith(('.jpg', '.jpeg', '.png', '.bmp', '.tiff'))]
                if test_files:
                    test_paths = [os.path.join(test_dir, f) for f in test_files]
                    self.task_data['test_images'] = test_paths
                    print(f"DEBUG: 기존 테스트 이미지 로드 = {len(test_paths)}개")
            
            # 위치 보정 설정 로드
            position_dir = get_function_folder(self.current_model_path, "position_correction")
            position_file = os.path.join(position_dir, "settings.json")
            if os.path.exists(position_file):
                with open(position_file, 'r', encoding='utf-8') as f:
                    position_data = json.load(f)
                    self.task_data['position_params'] = position_data
                    print(f"DEBUG: 기존 위치 보정 설정 로드 = {position_data}")
            
            # 패턴 검사 ROI 로드
            pattern_dir = get_function_folder(self.current_model_path, "pattern_inspection")
            roi_file = os.path.join(pattern_dir, "roi_settings.json")
            if os.path.exists(roi_file):
                with open(roi_file, 'r', encoding='utf-8') as f:
                    roi_data = json.load(f)
                    self.task_data['pattern_inspection'] = roi_data
                    print(f"DEBUG: 기존 패턴 검사 ROI 로드 = {len(roi_data)}개")
            
            # 명암 검사 ROI 및 설정 로드
            brightness_dir = get_function_folder(self.current_model_path, "brightness_inspection")
            roi_file = os.path.join(brightness_dir, "roi_settings.json")
            settings_file = os.path.join(brightness_dir, "settings.json")
            if os.path.exists(roi_file):
                with open(roi_file, 'r', encoding='utf-8') as f:
                    roi_data = json.load(f)
                    self.task_data['brightness_inspection_rois'] = roi_data
                    print(f"DEBUG: 기존 명암 검사 ROI 로드 = {len(roi_data)}개")
            if os.path.exists(settings_file):
                with open(settings_file, 'r', encoding='utf-8') as f:
                    settings_data = json.load(f)
                    self.task_data['brightness_inspection_settings'] = settings_data
                    print(f"DEBUG: 기존 명암 검사 설정 로드 = {settings_data}")
            
            # UI 업데이트 (기존 데이터가 있으면 해당 기능을 추가된 작업으로 표시)
            self.update_ui_for_existing_data()
            
        except Exception as e:
            print(f"DEBUG: 기존 데이터 로드 오류 = {e}")
    
    def update_ui_for_existing_data(self):
        """기존 데이터가 있으면 UI에 표시"""
        # 정상 이미지가 있으면 추가된 작업으로 표시
        if 'normal_image' in self.task_data and self.task_data['normal_image']:
            self.add_existing_task("normal_data", "정상이미지 취득")
        
        # 테스트 이미지가 있으면 추가된 작업으로 표시
        if 'test_images' in self.task_data and self.task_data['test_images']:
            self.add_existing_task("test_data", "테스트 이미지 취득")
        
        # 위치 보정 설정이 있으면 추가된 작업으로 표시
        if 'position_params' in self.task_data and self.task_data['position_params']:
            self.add_existing_task("position", "위치 보정")
        
        # 패턴 검사 ROI가 있으면 추가된 작업으로 표시
        if 'pattern_inspection' in self.task_data and self.task_data['pattern_inspection']:
            self.add_existing_task("pattern_inspection", "패턴 검사")
        
        # 명암 검사 ROI가 있으면 추가된 작업으로 표시
        if 'brightness_inspection_rois' in self.task_data and self.task_data['brightness_inspection_rois']:
            self.add_existing_task("brightness_inspection", "명암 검사")
    
    def add_existing_task(self, function_id, function_name):
        """기존 작업을 추가된 작업 목록에 추가"""
        # 이미 추가된 작업인지 확인
        for task in self.added_tasks:
            if task['id'] == function_id:
                return
        
        # 새 작업 추가
        new_task = {
            'id': function_id,
            'name': function_name,
            'icon': self.get_function_icon(function_id)
        }
        self.added_tasks.append(new_task)
        
        # UI 업데이트
        self.update_tasks_list()
    
    def get_function_icon(self, function_id):
        """기능 ID에 따른 아이콘 반환"""
        icons = {
            "normal_data": "📷",
            "test_data": "🧪", 
            "position": "🎯",
            "pattern_inspection": "🔍",
            "brightness_inspection": "💡"
        }
        return icons.get(function_id, "❓")
    
    def save_test_images(self):
        """테스트 이미지 저장"""
        from folder_structure import get_function_folder
        
        save_dir = get_function_folder(self.current_model_path, "test_data")
        os.makedirs(save_dir, exist_ok=True)
        
        import shutil
        for i, image_path in enumerate(self.task_data['test_images']):
            _, ext = os.path.splitext(image_path)
            if len(self.task_data['test_images']) > 1:
                filename = f"test_image_{i+1}"
            else:
                filename = "test_image"
            
            save_path = os.path.join(save_dir, f"{filename}{ext}")
            
            # 파일이 이미 존재하면 건너뛰기
            if os.path.exists(save_path):
                continue
            
            shutil.copy2(image_path, save_path)
            print(f"DEBUG: 테스트 이미지 저장 완료 = {save_path}")
    
    def save_position_settings(self):
        """위치 보정 설정 저장"""
        from folder_structure import get_function_folder
        
        config_dir = get_function_folder(self.current_model_path, "position_correction")
        os.makedirs(config_dir, exist_ok=True)
        
        config = self.task_data['position_params']
        config_path = os.path.join(config_dir, "settings.json")
        
        with open(config_path, 'w', encoding='utf-8') as f:
            json.dump(config, f, indent=2, ensure_ascii=False)
        
        print(f"DEBUG: 위치 보정 설정 저장 완료 = {config_path}")
    
    def save_pattern_inspection(self):
        """패턴 검사 설정 저장"""
        from folder_structure import get_function_folder
        
        config_dir = get_function_folder(self.current_model_path, "pattern_inspection")
        os.makedirs(config_dir, exist_ok=True)
        
        roi_data = self.task_data['pattern_inspection']
        config_path = os.path.join(config_dir, "roi_settings.json")
        
        with open(config_path, 'w', encoding='utf-8') as f:
            json.dump(roi_data, f, indent=2, ensure_ascii=False)
        
        print(f"DEBUG: 패턴 검사 ROI 설정 저장 완료 = {config_path}")
    
    def save_brightness_inspection(self):
        """명암 검사 설정 저장"""
        from folder_structure import get_function_folder
        
        config_dir = get_function_folder(self.current_model_path, "brightness_inspection")
        os.makedirs(config_dir, exist_ok=True)
        
        # ROI 설정 저장
        roi_data = self.task_data['brightness_inspection_rois']
        roi_path = os.path.join(config_dir, "roi_settings.json")
        with open(roi_path, 'w', encoding='utf-8') as f:
            json.dump(roi_data, f, indent=2, ensure_ascii=False)
        print(f"DEBUG: 명암 검사 ROI 설정 저장 완료 = {roi_path}")
        
        # 명암 검사 설정 저장
        settings_data = self.task_data.get('brightness_inspection_settings', {})
        settings_path = os.path.join(config_dir, "settings.json")
        with open(settings_path, 'w', encoding='utf-8') as f:
            json.dump(settings_data, f, indent=2, ensure_ascii=False)
        print(f"DEBUG: 명암 검사 설정 저장 완료 = {settings_path}")
        
    def cancel(self):
        """취소"""
        self.grab_release()
        self.destroy()

if __name__ == "__main__":
    root = ctk.CTk()
    root.withdraw()
    settings_window = WorkSettingsWindow(root)
    root.mainloop()
