import customtkinter as ctk
from tkinter import messagebox, filedialog, simpledialog
import os
import tkinter as tk
from datetime import datetime

# 테마 설정
ctk.set_appearance_mode("light")
ctk.set_default_color_theme("blue")

class JobEditWindow(ctk.CTkToplevel):
    def __init__(self, parent, callback=None):
        super().__init__(parent)
        
        # 윈도우 설정
        self.title("작업 수정")
        self.geometry("800x600")
        self.resizable(False, False)
        
        # 부모 윈도우 참조
        self.parent = parent
        self.callback = callback
        
        # 선택된 폴더 경로와 모델
        self.selected_folder_path = ""
        self.selected_model_name = ""
        self.model_buttons = {}
        
        self.create_widgets()
        
    def create_widgets(self):
        # 메인 프레임
        main_frame = ctk.CTkFrame(self)
        main_frame.pack(fill="both", expand=True, padx=20, pady=20)
        
        # 상단 제목과 폴더 선택 버튼을 한 줄에
        title_frame = ctk.CTkFrame(main_frame)
        title_frame.pack(fill="x", pady=20)
        
        # 제목 (왼쪽)
        title_label = ctk.CTkLabel(
            title_frame,
            text="수정할 모델(작업) 선택",
            font=ctk.CTkFont(size=24, weight="bold")
        )
        title_label.pack(side="left", padx=10, pady=10)
        
        # 폴더 선택 버튼 (오른쪽)
        select_folder_btn = ctk.CTkButton(
            title_frame,
            text="📁 폴더 선택",
            width=150,
            height=35,
            font=ctk.CTkFont(size=12, weight="bold"),
            command=self.select_folder
        )
        select_folder_btn.pack(side="right", pady=10)
        
        # 메인 컨텐츠 영역
        content_frame = ctk.CTkFrame(main_frame, border_width=2, border_color="gray")
        content_frame.pack(fill="both", expand=True, pady=20)
        
        # 왼쪽과 오른쪽 패널을 위한 프레임
        panels_frame = ctk.CTkFrame(content_frame)
        panels_frame.pack(fill="both", expand=True, padx=20, pady=20)
        
        # 모델 목록 패널
        self.create_model_panel(panels_frame)
        
        # 하단 버튼들 제거
        
    def create_model_panel(self, parent):
        """모델 목록 패널 생성"""
        # 메인 패널
        main_panel = ctk.CTkFrame(parent)
        main_panel.pack(fill="both", expand=True)
        
        # 모델 목록 제목과 버튼들을 한 줄에
        model_header_frame = ctk.CTkFrame(main_panel, fg_color="transparent")
        model_header_frame.pack(fill="x", pady=10)
        
        # 모델 목록 제목 (왼쪽)
        model_title = ctk.CTkLabel(
            model_header_frame,
            text="모델 목록",
            font=ctk.CTkFont(size=16, weight="bold")
        )
        model_title.pack(side="left", pady=5)
        
        # 모델 삭제 버튼 (오른쪽)
        delete_model_btn = ctk.CTkButton(
            model_header_frame,
            text="삭제",
            width=60,
            height=30,
            font=ctk.CTkFont(size=12),
            fg_color="red",
            hover_color="darkred",
            command=self.delete_model
        )
        delete_model_btn.pack(side="right", padx=(5, 0), pady=5)
        
        # 모델 수정 버튼 (오른쪽)
        edit_model_btn = ctk.CTkButton(
            model_header_frame,
            text="수정",
            width=60,
            height=30,
            font=ctk.CTkFont(size=12),
            fg_color="orange",
            hover_color="darkorange",
            command=self.edit_model
        )
        edit_model_btn.pack(side="right", padx=(5, 0), pady=5)
        
        # 모델 생성 버튼 (오른쪽)
        create_model_btn = ctk.CTkButton(
            model_header_frame,
            text="생성",
            width=60,
            height=30,
            font=ctk.CTkFont(size=12),
            command=self.create_model
        )
        create_model_btn.pack(side="right", padx=(5, 0), pady=5)
        
        # 모델 목록 스크롤 프레임 (훨씬 더 크게)
        self.model_scroll_frame = ctk.CTkScrollableFrame(main_panel, height=600)
        self.model_scroll_frame.pack(fill="both", expand=True, padx=20, pady=10)
        
        
    def select_folder(self):
        """폴더 선택 다이얼로그"""
        folder_path = filedialog.askdirectory(
            title="모델 폴더를 선택하세요",
            initialdir=os.getcwd()
        )
        
        if folder_path:
            self.selected_folder_path = folder_path
            self.load_subfolders(folder_path)
            
    def load_subfolders(self, folder_path):
        """선택된 폴더의 하위 폴더들을 로드하여 버튼으로 표시"""
        # 기존 버튼들 제거
        for widget in self.model_scroll_frame.winfo_children():
            widget.destroy()
        self.model_buttons.clear()
        
        try:
            # 폴더 내의 하위 폴더들 가져오기
            subfolders = [f for f in os.listdir(folder_path) 
                         if os.path.isdir(os.path.join(folder_path, f))]
            
            if not subfolders:
                # 하위 폴더가 없으면 빈 슬롯들 표시
                for i in range(10):
                    empty_btn = ctk.CTkButton(
                        self.model_scroll_frame,
                        text="-",
                        width=300,
                        height=40,
                        font=ctk.CTkFont(size=14),
                        fg_color="gray90"
                    )
                    empty_btn.pack(pady=2, fill="x")
                return
            
            # 하위 폴더들을 버튼으로 생성
            for i, subfolder in enumerate(subfolders):
                btn = ctk.CTkButton(
                    self.model_scroll_frame,
                    text=subfolder,
                    width=300,
                    height=40,
                    font=ctk.CTkFont(size=14),
                    command=lambda folder=subfolder: self.select_model(folder)
                )
                btn.pack(pady=3, fill="x")
                self.model_buttons[subfolder] = btn
                
                # 더블 클릭 이벤트 바인딩
                btn.bind("<Double-Button-1>", lambda event, folder=subfolder: self.double_click_select(folder))
            
            # 빈 슬롯들 추가 (최대 10개까지)
            remaining_slots = max(0, 10 - len(subfolders))
            for i in range(remaining_slots):
                empty_btn = ctk.CTkButton(
                    self.model_scroll_frame,
                    text="-",
                    width=300,
                    height=40,
                    font=ctk.CTkFont(size=14),
                    fg_color="gray90"
                )
                empty_btn.pack(pady=2, fill="x")
                
        except Exception as e:
            messagebox.showerror("오류", f"폴더를 읽는 중 오류가 발생했습니다: {e}")
    
    def find_json_files(self, folder_path):
        """폴더에서 JSON 파일들을 찾기"""
        json_files = []
        try:
            for file in os.listdir(folder_path):
                if file.lower().endswith('.json'):
                    json_files.append(file)
        except Exception as e:
            print(f"JSON 파일 검색 중 오류: {e}")
        return json_files
    
    def apply_json_files(self, folder_path, json_files):
        """JSON 파일들을 적용"""
        try:
            for json_file in json_files:
                json_path = os.path.join(folder_path, json_file)
                print(f"JSON 파일 적용: {json_path}")
                # 여기에 실제 JSON 파일 적용 로직을 구현
                # 예: 설정 파일 로드, 데이터베이스 업데이트 등
        except Exception as e:
            print(f"JSON 파일 적용 중 오류: {e}")
            
    def select_model(self, model_name):
        """모델 선택"""
        # 이전 선택 해제
        for btn in self.model_buttons.values():
            btn.configure(fg_color=ctk.ThemeManager.theme["CTkButton"]["fg_color"])
        
        # 새 모델 선택
        self.selected_model_name = model_name
        self.model_buttons[model_name].configure(fg_color=("gray75", "gray25"))
        
    def double_click_select(self, model_name):
        """더블 클릭으로 모델 선택하고 JSON 파일 적용"""
        self.selected_model_name = model_name
        model_folder_path = os.path.join(self.selected_folder_path, model_name)
        
        # JSON 파일 찾기
        json_files = self.find_json_files(model_folder_path)
        
        if json_files:
            # JSON 파일 적용
            self.apply_json_files(model_folder_path, json_files)
            
            # 콜백 함수 호출 (메인 화면에 모델 정보 전달)
            if self.callback:
                self.callback(model_name, model_folder_path, json_files)
            
            messagebox.showinfo("모델 적용", f"모델 '{model_name}'이 적용되었습니다.\n적용된 JSON 파일: {len(json_files)}개")
        else:
            messagebox.showwarning("JSON 파일 없음", f"'{model_name}' 폴더에 JSON 파일이 없습니다.")
            return
        
        # 모달 상태 해제하고 창 닫기
        self.grab_release()
        self.destroy()
        
    
    def create_model(self):
        """새 모델 생성 - 작업 설정 창 열기"""
        if not self.selected_folder_path:
            messagebox.showwarning("경고", "먼저 폴더를 선택해주세요.")
            return
        
        # 작업 설정 창 열기
        from work_settings import WorkSettingsWindow
        
        # 선택한 폴더 경로를 전달하여 작업 설정 창 생성
        work_settings_window = WorkSettingsWindow(
            self.parent, 
            callback=None, 
            selected_folder_path=self.selected_folder_path
        )
        
        # 작업 설정 창을 맨 앞으로 가져오고 포커스 설정
        work_settings_window.lift()
        work_settings_window.focus_force()
        work_settings_window.grab_set()  # 모달 창으로 설정
        
        # 현재 창을 뒤로 보내기
        self.lower()
        
        # 작업 설정 창을 다시 한번 맨 앞으로
        work_settings_window.lift()
        work_settings_window.focus_force()
    
    def edit_model(self):
        """모델 수정 - 작업 설정 창 열기"""
        if not self.selected_folder_path:
            messagebox.showwarning("경고", "먼저 폴더를 선택해주세요.")
            return
        
        if not self.selected_model_name:
            messagebox.showwarning("경고", "수정할 모델을 선택해주세요.")
            return
        
        # 작업 설정 창 열기 (수정 모드)
        from work_settings import WorkSettingsWindow
        
        # 선택한 모델의 전체 경로를 전달하여 작업 설정 창 생성
        model_full_path = os.path.join(self.selected_folder_path, self.selected_model_name)
        work_settings_window = WorkSettingsWindow(
            self.parent, 
            callback=None, 
            selected_folder_path=model_full_path,
            mode="edit"  # 수정 모드로 설정
        )
        
        # 작업 설정 창을 맨 앞으로 가져오고 포커스 설정
        work_settings_window.lift()
        work_settings_window.focus_force()
        work_settings_window.grab_set()  # 모달 창으로 설정
        
        # 현재 창을 뒤로 보내기
        self.lower()
        
        # 작업 설정 창을 다시 한번 맨 앞으로
        work_settings_window.lift()
        work_settings_window.focus_force()
    
    def delete_model(self):
        """선택된 모델 삭제"""
        if not self.selected_folder_path:
            messagebox.showwarning("경고", "먼저 폴더를 선택해주세요.")
            return
        
        if not self.selected_model_name:
            messagebox.showwarning("경고", "삭제할 모델을 선택해주세요.")
            return
        
        # 삭제 확인 다이얼로그
        result = messagebox.askyesno(
            "모델 삭제 확인", 
            f"모델 '{self.selected_model_name}'을 삭제하시겠습니까?\n\n이 작업은 되돌릴 수 없습니다."
        )
        
        if result:
            try:
                model_path = os.path.join(self.selected_folder_path, self.selected_model_name)
                
                # 안전한 폴더 삭제
                self.safe_delete_folder(model_path)
                
                messagebox.showinfo("성공", f"모델 '{self.selected_model_name}'이 삭제되었습니다.")
                
                # 선택 초기화 및 목록 새로고침
                self.selected_model_name = ""
                self.load_subfolders(self.selected_folder_path)
                
            except Exception as e:
                messagebox.showerror("오류", f"모델 삭제 중 오류가 발생했습니다:\n{e}")
    
    def safe_delete_folder(self, folder_path):
        """안전한 폴더 삭제"""
        import shutil
        import stat
        
        def remove_readonly(func, path, exc):
            """읽기 전용 파일의 속성을 변경하고 다시 삭제 시도"""
            if os.path.exists(path):
                os.chmod(path, stat.S_IWRITE)
                func(path)
        
        try:
            # 읽기 전용 속성 제거 후 삭제
            for root, dirs, files in os.walk(folder_path):
                for file in files:
                    file_path = os.path.join(root, file)
                    try:
                        os.chmod(file_path, stat.S_IWRITE)
                    except:
                        pass
                for dir in dirs:
                    dir_path = os.path.join(root, dir)
                    try:
                        os.chmod(dir_path, stat.S_IWRITE)
                    except:
                        pass
            
            # 폴더 삭제
            shutil.rmtree(folder_path, onerror=remove_readonly)
            
        except PermissionError as e:
            raise Exception(f"권한이 없습니다. 관리자 권한으로 실행하거나 파일이 사용 중인지 확인하세요.\n상세 오류: {e}")
        except Exception as e:
            raise Exception(f"폴더 삭제 실패: {e}")

if __name__ == "__main__":
    # 테스트용 실행
    root = ctk.CTk()
    root.withdraw()  # 메인 윈도우 숨기기
    job_window = JobEditWindow(root)
    root.mainloop()
