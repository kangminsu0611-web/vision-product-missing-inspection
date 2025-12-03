import customtkinter as ctk
from tkinter import messagebox, filedialog
from datetime import datetime
import tkinter as tk
from model_change import ModelChangeWindow
from model_modify import JobEditWindow
from inspection_engine import InspectionEngine
from brightness_inspection import ProductionDetailWindow
import os
import cv2
import time
import threading

# 테마 설정
ctk.set_appearance_mode("light")
ctk.set_default_color_theme("blue")

class IndustrialInspectionSystem(ctk.CTk):
    def __init__(self):
        super().__init__()
        
        # 윈도우 설정
        self.title("산업용 검사 시스템 - 메인 화면")
        self.geometry("1400x800")
        self.minsize(1200, 700)
        
        # 변수 초기화
        self.current_mode = "수동"
        # 초기에는 결과를 표시하지 않음 (검사 전)
        self.inspection_results = ["", "", "", ""]
        self.current_model = ""
        self.current_folder_path = ""
        self.current_json_files = []
        self.inspection_engine = None  # 검사 엔진
        self.loaded_images = []  # 현재 로드된 이미지 경로들
        self.detail_window = None  # 자세히 보기 창 참조
        
        # 새로운 변수: 이미지 영역을 담을 프레임과 현재 표시 중인 이미지 개수
        self.image_container_frame = None  # 4개의 이미지를 담는 그리드 컨테이너
        self.image_frames = [] # 개별 이미지 프레임 (흰색 배경)
        self.current_image_count = 0

        # 하루 집계 지표 (자동 모드용)
        from datetime import datetime as _dt
        self.today_date = _dt.now().date()
        self.total_count = 0
        self.ok_count = 0
        self.ng_count = 0
        
        # ROI별 NG 카운터 (딕셔너리: roi_name -> count)
        self.roi_ng_counts = {}
        self.hourly_counts = self._create_empty_hourly_counts()
        
        # 자동 모드 관련 변수
        self.auto_mode_running = False
        self.watch_folder = None
        self.processed_files = set()  # 처리된 파일 추적
        self.watch_thread = None  # 자동 모드 폴더 감시 스레드 참조
        
        self.create_widgets()
        
    def create_widgets(self):
        # 메인 프레임
        self.main_frame = ctk.CTkFrame(self)
        self.main_frame.pack(fill="both", expand=True, padx=10, pady=10)
        
        # 상단 제어 영역
        self.create_control_area()
        
        # 중앙 컨텐츠 영역 (이미지 영역과 사이드바를 포함)
        self.content_frame = ctk.CTkFrame(self.main_frame)
        self.content_frame.pack(fill="both", expand=True, pady=10)
        
        # 중앙 이미지 영역
        self.create_image_area()
        
        # 오른쪽 사이드바
        self.create_sidebar()
        
        # content_frame 그리드 설정
        self.content_frame.grid_rowconfigure(0, weight=1)
        self.content_frame.grid_columnconfigure(0, weight=1)
        self.content_frame.grid_columnconfigure(1, weight=0)
        
    def create_control_area(self):
        # 제어 영역 프레임
        self.control_frame = ctk.CTkFrame(self.main_frame)
        self.control_frame.pack(fill="x", padx=10, pady=5)
        
        # 제어 버튼들 (왼쪽 정렬)
        self.button_frame = ctk.CTkFrame(self.control_frame)
        self.button_frame.pack(side="left", pady=5)
        
        # 버튼들 생성
        self.buttons = {}
        button_configs = [
            ("자동", "auto", self.toggle_auto),
            ("수동", "manual", self.toggle_manual),
            ("검사 실행", "execute", self.execute_inspection),
            ("모델 변경", "model_change", self.change_model),
            ("작업 수정", "job_edit", self.edit_job),
            ("사진 촬영", "photo_capture", self.capture_photo)
        ]
        
        for i, (text, key, command) in enumerate(button_configs):
            btn = ctk.CTkButton(
                self.button_frame,
                text=text,
                command=command,
                width=100,
                height=40,
                font=ctk.CTkFont(size=12)
            )
            btn.grid(row=0, column=i, padx=5, pady=5)
            self.buttons[key] = btn
        
        # 수동 모드 버튼을 활성화 상태로 설정
        self.buttons["manual"].configure(fg_color=("gray75", "gray25"))
        
        # 시간 표시 (오른쪽 정렬)
        self.date_time_label = ctk.CTkLabel(
            self.control_frame,
            text="",
            font=ctk.CTkFont(size=24, weight="bold")
        )
        self.date_time_label.pack(side="right", pady=5)
        
        # 시간 업데이트 시작
        self.update_time()
        
    def create_image_area(self):
        # 이미지 영역 프레임
        self.image_frame = ctk.CTkFrame(self.content_frame) # 하얀색 배경으로 영역이 안 보이게
        self.image_frame.grid(row=0, column=0, sticky="nsew", padx=(10, 5), pady=10)
        
        # 이미지 영역 제목
        self.image_title = ctk.CTkLabel(
            self.image_frame,
            text="검사 결과 이미지",
            font=ctk.CTkFont(size=18, weight="bold")
        )
        self.image_title.pack(pady=10) # pack으로 변경
        
       # 이미지 컨테이너 프레임 (여기에 1개 또는 4개의 이미지가 들어감)
        self.image_container_frame = ctk.CTkFrame(self.image_frame, fg_color="transparent")
        self.image_container_frame.pack(fill="both", expand=True, padx=10, pady=10)
        
        # 이미지 컨테이너 프레임의 그리드 설정 (4분할을 위해)
        self.image_container_frame.grid_rowconfigure(0, weight=1) 
        self.image_container_frame.grid_rowconfigure(1, weight=1) 
        self.image_container_frame.grid_columnconfigure(0, weight=1)
        self.image_container_frame.grid_columnconfigure(1, weight=1)
        
        # 이미지 플레이스홀더들 (4개)
        self.image_placeholders = []
        self.status_labels = []
        self.image_frames = []

        for i in range(4):
            row = i // 2
            col = i % 2
            
            # 이미지 플레이스홀더 프레임 (배경을 흰색으로 설정)
            img_frame = ctk.CTkFrame(self.image_container_frame, fg_color="white")
            # 초기에 4분할 그리드에 배치
            img_frame.grid(row=row, column=col, padx=10, pady=10, sticky="nsew")
            self.image_frames.append(img_frame)
            
            # 이미지와 상태를 나란히 배치하기 위한 프레임
            content_frame = ctk.CTkFrame(img_frame, fg_color="white")
            content_frame.pack(fill="both", expand=True, padx=10, pady=10)
            
            # 왼쪽: 이미지 영역
            image_area = ctk.CTkFrame(content_frame, fg_color="white")
            image_area.pack(side="left", fill="both", expand=True, padx=(0, 10))
            
            # 이미지 플레이스홀더
            placeholder = ctk.CTkLabel(
                image_area,
                text="이미지",
                width=0,
                height=0,
                font=ctk.CTkFont(size=16),
                fg_color="transparent"
            )
            placeholder.pack(padx=10, pady=10, expand=True) # expand=True 추가
            self.image_placeholders.append(placeholder)
            
            # 오른쪽: 상태 정보 영역 (네모 영역)
            status_area = ctk.CTkFrame(content_frame, fg_color="white", width=120) # width 줄임
            status_area.pack(side="right", fill="y", expand=False, padx=(10, 0))
            status_area.pack_propagate(False) # 크기 고정
            
            # OK/NG 상태 (가운데 정렬)
            status_color = "black" 
            status_label = ctk.CTkLabel(
                status_area,
                text=self.inspection_results[i],
                font=ctk.CTkFont(size=40, weight="bold"),
                text_color=status_color,
                fg_color="white"
            )
            status_label.pack(expand=True)
            
            self.status_labels.append(status_label)

    def update_image_layout(self, image_count):
        """
        로드된 이미지 개수에 따라 이미지 컨테이너 레이아웃을 업데이트합니다.
        1개일 때: 중앙 영역을 모두 차지
        4개일 때: 4분할 레이아웃
        """
        if image_count == 1:
            # 첫 번째 이미지 프레임만 크게 표시
            self.image_frames[0].grid(row=0, column=0, columnspan=2, rowspan=2, padx=10, pady=10, sticky="nsew")
            
            # 나머지 프레임 숨기기
            for i in range(1, 4):
                self.image_frames[i].grid_remove()
                
            # 상태 표시 영역 숨기기 (1개 모드에서는 이미지만 크게 보일 수 있도록)
            # 여기서는 이미지와 상태가 같은 프레임 안에 있으므로, 
            # 상태 라벨 텍스트를 숨기고, 이미지 크기를 키우는 데 집중합니다.
            # 하지만, 원본 코드 구조상 이미지와 상태 영역이 분리되어 있으므로 
            # 단순히 텍스트를 지우고 이미지를 키우는 것으로 충분합니다.
            
        elif image_count > 1:
            # 4분할 레이아웃으로 되돌리기 (최대 4개)
            for i in range(4):
                row = i // 2
                col = i % 2
                # 1개 모드에서 설정했던 columnspan/rowspan(=2)을 원복해야 겹치지 않음
                self.image_frames[i].grid(row=row, column=col, columnspan=1, rowspan=1, padx=10, pady=10, sticky="nsew")
        
        self.current_image_count = image_count
        
        # 그리드 설정
        self.image_frame.grid_rowconfigure(0, weight=0)  # 제목 행
        self.image_frame.grid_rowconfigure(1, weight=1)  # 첫 번째 이미지 행
        self.image_frame.grid_rowconfigure(2, weight=1)  # 두 번째 이미지 행
        self.image_frame.grid_columnconfigure(0, weight=1)
        self.image_frame.grid_columnconfigure(1, weight=1)
        
    def create_sidebar(self):
        # 사이드바 프레임
        self.sidebar_frame = ctk.CTkFrame(self.content_frame)
        self.sidebar_frame.grid(row=0, column=1, sticky="nsew", padx=(5, 10), pady=10)
        self.sidebar_frame.configure(width=300)
        
        # 모델 정보
        self.model_label = ctk.CTkLabel(
            self.sidebar_frame,
            text=f"모델 : {self.current_model}",
            font=ctk.CTkFont(size=16, weight="bold")
        )
        self.model_label.pack(pady=10)
        
        # 오늘 생산 지표 섹션
        kpi_section = ctk.CTkFrame(self.sidebar_frame)
        kpi_section.pack(fill="x", padx=10, pady=(10, 5))
        
        # 제목과 초기화 버튼을 한 줄에 배치
        kpi_header = ctk.CTkFrame(kpi_section, fg_color="transparent")
        kpi_header.pack(fill="x", pady=(8, 4))
        ctk.CTkLabel(
            kpi_header,
            text="오늘 생산 지표",
            font=ctk.CTkFont(size=14, weight="bold")
        ).pack(side="left", anchor="w")
        
        # 초기화 버튼
        reset_btn = ctk.CTkButton(
            kpi_header,
            text="초기화",
            width=60,
            height=25,
            font=ctk.CTkFont(size=11),
            fg_color="orange",
            hover_color="darkorange",
            command=self.reset_daily_stats
        )
        reset_btn.pack(side="right")
        
        # 목표 수량 입력 프레임
        target_frame = ctk.CTkFrame(kpi_section, fg_color="transparent")
        target_frame.pack(fill="x", pady=(0, 4))
        ctk.CTkLabel(
            target_frame,
            text="목표 수량:",
            font=ctk.CTkFont(size=13)
        ).pack(side="left", padx=(0, 5))
        self.kpi_target_entry = ctk.CTkEntry(
            target_frame,
            width=80,
            font=ctk.CTkFont(size=13)
        )
        self.kpi_target_entry.pack(side="left")
        self.kpi_target_entry.insert(0, "0")
        self.kpi_target_entry.bind("<KeyRelease>", lambda e: self._update_progress())
        
        # 생산 수량 (기존 총수량을 생산 수량으로 변경)
        self.kpi_total_label = ctk.CTkLabel(kpi_section, text="생산 수량: 0", font=ctk.CTkFont(size=13))
        self.kpi_total_label.pack(anchor="w")
        
        # 진행량 표시
        self.kpi_progress_label = ctk.CTkLabel(kpi_section, text="진행량: 0%", font=ctk.CTkFont(size=13))
        self.kpi_progress_label.pack(anchor="w", pady=(0, 4))
        
        # KPI 라벨들 저장
        self.kpi_ok_label = ctk.CTkLabel(kpi_section, text="OK: 0", font=ctk.CTkFont(size=13))
        self.kpi_ng_label = ctk.CTkLabel(kpi_section, text="NG: 0", font=ctk.CTkFont(size=13))
        self.kpi_rate_label = ctk.CTkLabel(kpi_section, text="합격률: 0.0%", font=ctk.CTkFont(size=13))
        self.kpi_ok_label.pack(anchor="w")
        self.kpi_ng_label.pack(anchor="w")
        self.kpi_rate_label.pack(anchor="w", pady=(0, 4))

        # ROI별 NG 통계 섹션
        roi_stats_section = ctk.CTkFrame(self.sidebar_frame)
        roi_stats_section.pack(fill="both", expand=True, padx=10, pady=(10, 5))
        ctk.CTkLabel(
            roi_stats_section,
            text="ROI별 NG 통계",
            font=ctk.CTkFont(size=14, weight="bold")
        ).pack(anchor="w", pady=(8, 4))
        
        # 스크롤 가능한 ROI 통계 리스트
        self.roi_stats_scroll_frame = ctk.CTkScrollableFrame(roi_stats_section)
        self.roi_stats_scroll_frame.pack(fill="both", expand=True)
        
        # 초기 "이력 없음" 표시
        empty_label = ctk.CTkLabel(
            self.roi_stats_scroll_frame,
            text="NG 발생 이력 없음",
            font=ctk.CTkFont(size=12),
            text_color="gray60"
        )
        empty_label.pack(pady=5)
        
        # ROI별 임계값 설정 섹션
        roi_threshold_section = ctk.CTkFrame(self.sidebar_frame)
        roi_threshold_section.pack(fill="both", expand=True, padx=10, pady=(10, 5))
        ctk.CTkLabel(
            roi_threshold_section,
            text="ROI별 임계값 설정",
            font=ctk.CTkFont(size=14, weight="bold")
        ).pack(anchor="w", pady=(8, 4))
        
        # 스크롤 가능한 ROI 임계값 리스트
        self.roi_threshold_scroll_frame = ctk.CTkScrollableFrame(roi_threshold_section)
        self.roi_threshold_scroll_frame.pack(fill="both", expand=True)
        
        # 초기 "ROI 설정 없음" 표시
        threshold_empty_label = ctk.CTkLabel(
            self.roi_threshold_scroll_frame,
            text="ROI 설정 없음",
            font=ctk.CTkFont(size=12),
            text_color="gray60"
        )
        threshold_empty_label.pack(pady=5)
        
        # 하단 버튼들 (사이드바 제일 밑으로)
        self.details_btn = ctk.CTkButton(
            self.sidebar_frame,
            text="자세히 보기",
            width=120,
            height=40,
            command=self.show_details
        )
        self.details_btn.pack(side="bottom", pady=20)
        
    # 버튼 이벤트 핸들러들
    def toggle_auto(self):
        """자동 모드 전환"""
        # 모델 선택 확인
        if not self.current_folder_path:
            messagebox.showwarning(
                "경고", 
                "모델을 먼저 선택하세요.\n수동 모드에서 모델을 선택해주세요."
            )
            return
        
        # 폴더 선택
        folder = filedialog.askdirectory(
            title="감시할 폴더를 선택하세요"
        )
        
        if not folder:
            return
        
        self.current_mode = "자동"
        self.watch_folder = folder
        self.update_mode_buttons()
        
        # 자동 모드 시작
        self.start_auto_mode()
        
        messagebox.showinfo("자동 모드", f"자동 모드가 시작되었습니다.\n감시 폴더: {folder}")
    
    def toggle_manual(self):
        """수동 모드 전환"""
        # 자동 모드 중지
        if self.auto_mode_running:
            self.stop_auto_mode()
        
        self.current_mode = "수동"
        self.update_mode_buttons()
        messagebox.showinfo("모드 변경", "수동 모드로 변경되었습니다.")
        
    def update_mode_buttons(self):
        # 모든 버튼을 기본 색상으로 설정
        for btn in self.buttons.values():
            btn.configure(fg_color=ctk.ThemeManager.theme["CTkButton"]["fg_color"])
        
        # 현재 모드 버튼만 활성화 색상으로 설정
        if self.current_mode == "자동":
            self.buttons["auto"].configure(fg_color=("gray75", "gray25"))
        else:
            self.buttons["manual"].configure(fg_color=("gray75", "gray25"))
    
    def execute_inspection(self):
        if self.current_mode == "수동":
            # 모델이 선택되었는지 확인
            if not self.current_folder_path:
                messagebox.showwarning("경고", "먼저 모델을 선택해주세요.")
                return
            
            # 이미지가 로드되었는지 확인
            if not self.loaded_images:
                messagebox.showwarning("경고", "먼저 검사 이미지를 로드해주세요.")
                return
            
            # 검사 엔진 초기화
            self.inspection_engine = InspectionEngine(self.current_folder_path)
            if not self.inspection_engine.load_model_settings():
                messagebox.showerror("오류", "모델 설정을 로드할 수 없습니다.")
                return
            
            # 각 이미지 검사 실행
            self.run_inspections()
            
            messagebox.showinfo("완료", f"{len(self.loaded_images)}개의 검사가 완료되었습니다.")
        else:
            messagebox.showwarning("모드 경고", "수동 모드를 선택해야만 조작이 가능합니다.")
    
    def run_inspections(self):
        """실제 검사 실행"""
        for i, image_path in enumerate(self.loaded_images):
            try:
                # 검사 실행
                result = self.inspection_engine.run_inspection(image_path)
                if result is None:
                    continue
                
                # 결과 이미지 메인 화면에 표시
                self.display_result_image(i, result['result_image'], result['final_result'])
                
                # 검사 결과 저장
                self.inspection_results[i] = result['final_result']
                
                # ROI별 NG 통계 업데이트
                self._update_roi_ng_statistics(result)
                
            except Exception as e:
                print(f"검사 오류 (이미지 {i+1}): {e}")
                continue
    
    def display_result_image(self, index, result_image, final_result):
        """결과 이미지를 메인 화면에 표시"""
        try:
            from PIL import Image, ImageTk
            import numpy as np
            
            # OpenCV 이미지를 PIL 이미지로 변환
            img_rgb = cv2.cvtColor(result_image, cv2.COLOR_BGR2RGB)
            img_pil = Image.fromarray(img_rgb)
            
            # 크기 조정 (현재 레이아웃에 따라 최대 크기 설정)
            if self.current_image_count == 1:
                # 1개 모드: 넉넉한 기본값으로 크게 표시
                max_width, max_height = 1200, 700
            else:
                # 2개 이상: 4분할 기준 고정 크기
                max_width, max_height = 800, 350
            
            # 비율을 유지하면서 크기 조정
            original_width, original_height = img_pil.size
            ratio = min(max_width / original_width, max_height / original_height)
            new_width = int(original_width * ratio)
            new_height = int(original_height * ratio)

            # 이미지 크기 조정 (비율 유지)
            resized_image = img_pil.resize((new_width, new_height), Image.Resampling.LANCZOS)
            
            # PhotoImage로 변환
            photo = ImageTk.PhotoImage(resized_image)
            
            # 메인 화면에 표시
            if index < len(self.image_placeholders):
                self.image_placeholders[index].configure(image=photo, text="")
                self.image_placeholders[index].image = photo
            
            # 상태 레이블 업데이트
            if index < len(self.status_labels):
                color = "green" if final_result == "OK" else "red"
                self.status_labels[index].configure(text=final_result, text_color=color)
        except Exception as e:
            print(f"이미지 표시 오류: {e}")
    
    def simulate_inspection(self):
        # 검사 결과 시뮬레이션 (랜덤하게 OK/NG 변경)
        import random
        for i, label in enumerate(self.status_labels):
            result = random.choice(["OK", "NG"])
            color = "green" if result == "OK" else "red"
            label.configure(text=result, text_color=color)
            self.inspection_results[i] = result
    
    def change_model(self):
        if self.current_mode == "수동":
            self.open_model_change_window()
        else:
            messagebox.showwarning("모드 경고", "수동 모드를 선택해야만 조작이 가능합니다.")
    
    def open_model_change_window(self):
        """모델 변경 창 열기"""
        model_window = ModelChangeWindow(self, self.update_model_info)
        # 창을 맨 앞으로 가져오고 포커스 설정
        model_window.lift()
        model_window.focus_force()
        model_window.grab_set()  # 모달 창으로 설정
        
    def update_model_info(self, model_name, folder_path, json_files=None):
        """모델 정보 업데이트"""
        self.current_model = model_name
        self.current_folder_path = folder_path
        self.current_json_files = json_files or []
        
        # 모델 정보 표시 업데이트 (폴더 이름만)
        model_text = f"모델 : {model_name}"
        self.model_label.configure(text=model_text)
        
        # ROI 임계값 설정 업데이트
        self.update_roi_threshold_display()
        
        print(f"모델 변경됨: {model_name} - {folder_path}")
        if json_files:
            print(f"적용된 JSON 파일들: {json_files}")
    
    def edit_job(self):
        if self.current_mode == "수동":
            self.open_job_edit_window()
        else:
            messagebox.showwarning("모드 경고", "수동 모드를 선택해야만 조작이 가능합니다.")
    
    def open_job_edit_window(self):
        """작업 수정 창 열기"""
        job_window = JobEditWindow(self, self.update_model_info)
        # 창을 맨 앞으로 가져오고 포커스 설정
        job_window.lift()
        job_window.focus_force()
        job_window.grab_set()  # 모달 창으로 설정
        
        # 강제로 최상단 표시
        job_window.attributes('-topmost', True)
        job_window.update()
        job_window.attributes('-topmost', False)
    
    def capture_photo(self):
        if self.current_mode == "수동":
            self.open_image_selection()
        else:
            messagebox.showwarning("모드 경고", "수동 모드를 선택해야만 조작이 가능합니다.")
    
    def open_image_selection(self):
        """이미지 선택 다이얼로그 열기"""
        from tkinter import filedialog
        import os
        
        # 이미지 파일 필터
        filetypes = [
            ("이미지 파일", "*.jpg *.jpeg *.png *.bmp *.gif *.tiff"),
            ("JPEG 파일", "*.jpg *.jpeg"),
            ("PNG 파일", "*.png"),
            ("모든 파일", "*.*")
        ]
        
        # 여러 파일 선택 다이얼로그
        file_paths = filedialog.askopenfilenames(
            title="이미지 파일들을 선택하세요 (최대 4개)",
            filetypes=filetypes,
            initialdir=os.getcwd()
        )
        
        if file_paths:
            self.load_selected_images(file_paths)
        else:
            messagebox.showinfo("취소", "이미지 선택이 취소되었습니다.")
    
    def load_selected_images(self, image_paths):
        """선택된 여러 이미지를 로드하고 표시"""
        try:
            from PIL import Image, ImageTk
            import os
            
            # 기존 이미지들 초기화
            self.clear_all_images()
            
            # 최대 4개까지만 처리
            max_images = min(len(image_paths), 4)
            loaded_count = 0
            self.loaded_images = []  # 로드된 이미지 경로 저장
            
            # 레이아웃 업데이트: 1개면 1모드, 2개 이상이면 4분할 고정
            self.update_image_layout(1 if max_images == 1 else 4)

            for i, image_path in enumerate(image_paths[:max_images]):
                try:
                    # 이미지 경로 저장
                    self.loaded_images.append(image_path)
                    
                    # 이미지 로드 (EXIF orientation 처리)
                    from korean_path_utils import pil_load_with_exif
                    image = pil_load_with_exif(image_path)
                    if image is None:
                        print(f"이미지 로드 실패: {image_path}")
                        continue
                    
                    # 원본 이미지 크기
                    original_width, original_height = image.size
                    
                    # 표시할 최대 크기 (현재 레이아웃에 따라 설정)
                    if max_images == 1:
                        # 1개 모드: 이미지 영역 전체를 사용
                        max_width, max_height = 1200, 700
                    else:
                        # 4개 모드: 각 슬롯의 대략적인 크기를 기준으로 설정
                        max_width, max_height = 800, 350
                    
                    # 비율을 유지하면서 크기 조정
                    if max_width > 0 and max_height > 0:
                        ratio = min(max_width / original_width, max_height / original_height)
                    else:
                        ratio = 1 # 윈도우 크기가 아직 계산되지 않았다면 원본 크기 사용 (이후 다시 계산됨)
                    
                    # 1개/다중 공통: 계산된 비율 그대로 사용
                    new_width = int(original_width * ratio)
                    new_height = int(original_height * ratio)
                    
                    # 이미지 크기 조정 (비율 유지)
                    resized_image = image.resize((new_width, new_height), Image.Resampling.LANCZOS)
                    
                    # PhotoImage로 변환
                    photo = ImageTk.PhotoImage(resized_image)
                    
                    # 해당 슬롯에 이미지 표시
                    if i < len(self.image_placeholders):
                        self.image_placeholders[i].configure(image=photo, text="")
                        # 이미지 객체를 참조 유지하기 위해 저장
                        self.image_placeholders[i].image = photo
                        loaded_count += 1
                    
                    print(f"이미지 {i+1} 로드됨: {image_path}")
                    print(f"원본 크기: {original_width}x{original_height} → 표시 크기: {new_width}x{new_height}")
                    
                except Exception as e:
                    print(f"이미지 {i+1} 로드 실패: {image_path} - {e}")
                    continue
            
            # 결과 메시지
            if loaded_count > 0:
                messagebox.showinfo("이미지 로드 완료", f"{loaded_count}개의 이미지가 성공적으로 로드되었습니다.")
            else:
                messagebox.showerror("오류", "이미지를 로드할 수 없습니다.")
                
        except Exception as e:
            messagebox.showerror("오류", f"이미지 로드 중 오류가 발생했습니다:\n{e}")
            print(f"이미지 로드 오류: {e}")
    
    def clear_all_images(self):
        """모든 이미지 슬롯을 초기화하고 레이아웃을 4개 모드로 되돌림"""
        for placeholder in self.image_placeholders:
            placeholder.configure(image="", text="이미지")
            # 이미지 객체 참조 해제
            if hasattr(placeholder, 'image'):
                placeholder.image = None
        
        # 레이아웃을 4개 모드로 되돌림
        self.update_image_layout(4)
        print("모든 이미지 슬롯이 초기화되었습니다.")
    
    def load_selected_image(self, image_path):
        """선택된 이미지를 로드하고 표시"""
        try:
            from PIL import Image, ImageTk
            import os
            from korean_path_utils import pil_load_with_exif
            
            # 이미지 로드 (EXIF orientation 처리)
            image = pil_load_with_exif(image_path)
            if image is None:
                messagebox.showerror("오류", "이미지를 로드할 수 없습니다.")
                return
            
            # 원본 이미지 크기
            original_width, original_height = image.size
            
            # 표시할 최대 크기 (이미지 플레이스홀더 크기에 맞춤)
            max_width, max_height = 800, 350
            
            # 비율을 유지하면서 크기 조정
            ratio = min(max_width / original_width, max_height / original_height)
            new_width = int(original_width * ratio)
            new_height = int(original_height * ratio)
            
            # 이미지 크기 조정 (비율 유지)
            resized_image = image.resize((new_width, new_height), Image.Resampling.LANCZOS)
            
            # PhotoImage로 변환
            photo = ImageTk.PhotoImage(resized_image)
            
            # 첫 번째 이미지 플레이스홀더에 이미지 표시
            if self.image_placeholders:
                self.image_placeholders[0].configure(image=photo, text="")
                # 이미지 객체를 참조 유지하기 위해 저장
                self.image_placeholders[0].image = photo
            
            # 파일명 표시
            filename = os.path.basename(image_path)
            messagebox.showinfo("이미지 로드 완료", f"이미지가 성공적으로 로드되었습니다.\n파일: {filename}\n원본 크기: {original_width}x{original_height}\n표시 크기: {new_width}x{new_height}")
            
            print(f"이미지 로드됨: {image_path}")
            print(f"원본 크기: {original_width}x{original_height} → 표시 크기: {new_width}x{new_height}")
            
        except Exception as e:
            messagebox.showerror("오류", f"이미지 로드 중 오류가 발생했습니다:\n{e}")
            print(f"이미지 로드 오류: {e}")
    
    
    def show_details(self):
        try:
            if self.detail_window and self.detail_window.winfo_exists():
                self.detail_window.lift()
                self.detail_window.focus_force()
                return
        except Exception:
            self.detail_window = None

        initial_model = self.current_model if self.current_model else None
        initial_model_path = self.current_folder_path if self.current_folder_path else None

        self.detail_window = ProductionDetailWindow(
            self,
            None,
            initial_model=initial_model,
            initial_model_path=initial_model_path
        )
        self.detail_window.bind("<Destroy>", self._on_detail_window_destroy)
        self.detail_window.lift()
        self.detail_window.focus_force()

    def _on_detail_window_destroy(self, event):
        if event.widget == self.detail_window:
            self.detail_window = None
    
    def update_time(self):
        """시간을 실시간으로 업데이트"""
        current_time = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
        self.date_time_label.configure(text=current_time)
        # 1초마다 업데이트
        self.after(1000, self.update_time)
    
    def start_auto_mode(self):
        """자동 모드 시작"""
        if self.auto_mode_running:
            return
        
        self.auto_mode_running = True
        
        # 날짜 변경 시 초기화 또는 저장된 통계 로드
        self._reset_daily_counters_if_needed()
        self._load_daily_stats_if_exists()
        self._update_kpi_labels()
        self._update_roi_statistics_display()

        # 자동 모드는 단일 이미지 스트림이므로 1개 레이아웃 적용
        if hasattr(self, 'update_image_layout'):
            self.update_image_layout(1)
        
        # 검사 엔진 초기화
        self.inspection_engine = InspectionEngine(self.current_folder_path)
        if not self.inspection_engine.load_model_settings():
            messagebox.showerror("오류", "모델 설정을 로드할 수 없습니다.")
            self.auto_mode_running = False
            return
        
        # 별도 스레드에서 폴더 감시 시작
        self.watch_thread = threading.Thread(target=self.watch_folder_loop, daemon=True)
        self.watch_thread.start()
    
    def stop_auto_mode(self):
        """자동 모드 중지"""
        self.auto_mode_running = False
        self.processed_files.clear()
        # 감시 폴더 해제
        self.watch_folder = None
        # 백그라운드 스레드 종료 대기 (짧게)
        try:
            if self.watch_thread and self.watch_thread.is_alive():
                self.watch_thread.join(timeout=1.0)
        except Exception:
            pass
        finally:
            self.watch_thread = None
    
    def watch_folder_loop(self):
        """폴더 감시 루프"""
        while self.auto_mode_running:
            try:
                # 폴더의 이미지 파일 검색
                if self.auto_mode_running and self.watch_folder and os.path.exists(self.watch_folder):
                    for filename in os.listdir(self.watch_folder):
                        file_path = os.path.join(self.watch_folder, filename)
                        
                        # 이미 처리된 파일은 건너뛰기
                        if file_path in self.processed_files:
                            continue
                        
                        # 이미지 파일인지 확인
                        if filename.lower().endswith(('.jpg', '.jpeg', '.png', '.bmp', '.tiff')):
                            # UI 업데이트는 메인 스레드에서
                            if self.auto_mode_running:
                                self.after(0, lambda path=file_path: self.process_auto_image(path))
                            
                            # 처리된 파일로 표시
                            self.processed_files.add(file_path)
                            
                            # 1장 처리 후 2초 대기
                            for _ in range(20):
                                if not self.auto_mode_running:
                                    break
                                time.sleep(0.1)
                
                # 1초마다 폴더 스캔
                for _ in range(10):
                    if not self.auto_mode_running:
                        break
                    time.sleep(0.1)
                
            except Exception as e:
                print(f"폴더 감시 오류: {e}")
                time.sleep(1)
    
    def process_auto_image(self, image_path):
        """자동 모드에서 이미지 처리"""
        try:
            # 자동 모드: 항상 1개 레이아웃 유지 (큰 화면)
            if hasattr(self, 'update_image_layout'):
                self.update_image_layout(1)
                self.current_image_count = 1
            # 검사 실행
            result = self.inspection_engine.run_inspection(image_path)
            if result is None:
                return
            
            # 결과를 첫 번째 슬롯에 표시
            self.display_result_image(0, result['result_image'], result['final_result'])
            
            # 검사 결과 저장
            self.inspection_results[0] = result['final_result']
            
            # 하루 집계 업데이트
            self._reset_daily_counters_if_needed()
            self.total_count += 1
            from datetime import datetime as _dt
            now = _dt.now()
            hour_key = now.strftime('%H')
            counts = self.hourly_counts.setdefault(hour_key, {"total": 0, "ok": 0, "ng": 0})
            counts["total"] += 1
            if result['final_result'] == 'OK':
                self.ok_count += 1
                counts["ok"] += 1
            else:
                self.ng_count += 1
                counts["ng"] += 1
            self._update_kpi_labels()
            
            # ROI별 NG 통계 업데이트
            self._update_roi_ng_statistics(result)
            
            # 통계 저장 (한 번만)
            self._persist_daily_stats()
            
            print(f"자동 검사 완료: {os.path.basename(image_path)} - {result['final_result']}")
            
        except Exception as e:
            print(f"자동 검사 오류: {e}")

    # ===== KPI helpers =====
    def _create_empty_hourly_counts(self):
        return {str(h).zfill(2): {"total": 0, "ok": 0, "ng": 0} for h in range(24)}

    def _safe_int(self, value, default=0):
        try:
            return int(value)
        except (TypeError, ValueError):
            try:
                return int(float(value))
            except (TypeError, ValueError):
                return default

    def _serialize_hourly_counts(self):
        serialized = {}
        for hour, counts in self.hourly_counts.items():
            hour_key = str(hour).zfill(2)
            total = self._safe_int(counts.get("total", 0))
            ok = self._safe_int(counts.get("ok", 0))
            ng = self._safe_int(counts.get("ng", 0))
            if total == 0:
                total = ok + ng
            serialized[hour_key] = {
                "total": total,
                "ok": ok,
                "ng": ng
            }
        return serialized

    def _apply_hourly_counts(self, hourly_dict):
        template = self._create_empty_hourly_counts()
        if isinstance(hourly_dict, dict):
            for hour, counts in hourly_dict.items():
                hour_key = str(hour).zfill(2)
                total = self._safe_int(counts.get("total", 0))
                ok = self._safe_int(counts.get("ok", 0))
                ng = self._safe_int(counts.get("ng", 0))
                if total == 0:
                    total = ok + ng
                template[hour_key] = {"total": total, "ok": ok, "ng": ng}
        self.hourly_counts = template

    def _reset_daily_counters_if_needed(self):
        from datetime import datetime as _dt
        now_date = _dt.now().date()
        if now_date != self.today_date:
            self.today_date = now_date
            self.total_count = 0
            self.ok_count = 0
            self.ng_count = 0
            self.hourly_counts = self._create_empty_hourly_counts()
            # ROI별 NG 카운터 초기화
            self.roi_ng_counts.clear()
            self._update_kpi_labels()
            self._update_roi_statistics_display()

    def _update_kpi_labels(self):
        try:
            total = self.total_count
            ok = self.ok_count
            ng = self.ng_count
            rate = (ok / total * 100.0) if total > 0 else 0.0
            # 라벨이 아직 생성 안 된 초기 단계 대비
            if hasattr(self, 'kpi_total_label'):
                self.kpi_total_label.configure(text=f"생산 수량: {total}")
                self.kpi_ok_label.configure(text=f"OK: {ok}")
                self.kpi_ng_label.configure(text=f"NG: {ng}")
                self.kpi_rate_label.configure(text=f"합격률: {rate:.1f}%")
            # 진행량 업데이트
            self._update_progress()
        except Exception:
            pass
    
    def _update_progress(self):
        """진행량을 계산하여 업데이트"""
        try:
            # 목표 수량 가져오기
            if not hasattr(self, 'kpi_target_entry'):
                return
            target_str = self.kpi_target_entry.get().strip()
            try:
                target = int(target_str) if target_str else 0
            except ValueError:
                target = 0
            
            # 생산 수량 (total_count)
            production = self.total_count
            
            # 진행량 계산: (생산 수량 / 목표 수량) * 100
            if target > 0:
                progress = (production / target) * 100
                # 100%를 넘어도 초과해서 표시
            else:
                progress = 0.0
            
            # 진행량 라벨 업데이트
            if hasattr(self, 'kpi_progress_label'):
                self.kpi_progress_label.configure(text=f"진행량: {progress:.1f}%")
        except Exception:
            pass

    def _persist_daily_stats(self):
        """오늘자 일(day) 폴더에 통계를 저장한다: <model>/result/YYYY/MM/DD/stats.json"""
        try:
            if not self.current_folder_path:
                return
            from datetime import datetime as _dt
            now = _dt.now()
            year = now.strftime('%Y')
            month = now.strftime('%m')
            day = now.strftime('%d')
            day_dir = os.path.join(self.current_folder_path, 'result', year, month, day)
            os.makedirs(day_dir, exist_ok=True)
            stats_path = os.path.join(day_dir, 'stats.json')
            data = {
                'date': f"{year}-{month}-{day}",
                'model_path': self.current_folder_path,
                'total': int(self.total_count),
                'ok': int(self.ok_count),
                'ng': int(self.ng_count),
                'pass_rate': (float(self.ok_count) / float(self.total_count) * 100.0) if self.total_count > 0 else 0.0,
                'roi_ng_counts': self.roi_ng_counts.copy(),
                'hourly_counts': self._serialize_hourly_counts(),
                'updated_at': now.strftime('%Y-%m-%d %H:%M:%S')
            }
            import json
            with open(stats_path, 'w', encoding='utf-8') as f:
                json.dump(data, f, ensure_ascii=False, indent=2)
        except Exception as e:
            print(f"일일 통계 저장 오류: {e}")
    
    def reset_daily_stats(self):
        """생산 지표 초기화 - 현재 통계를 새 JSON 파일로 저장 후 초기화"""
        try:
            # 현재 통계가 있으면 새 파일로 저장
            if self.total_count > 0 or self.ok_count > 0 or self.ng_count > 0:
                if not self.current_folder_path:
                    messagebox.showwarning("경고", "모델이 선택되지 않았습니다.")
                    return
                
                # 현재 통계를 새 파일로 저장 (타임스탬프 포함)
                from datetime import datetime as _dt
                now = _dt.now()
                year = now.strftime('%Y')
                month = now.strftime('%m')
                day = now.strftime('%d')
                day_dir = os.path.join(self.current_folder_path, 'result', year, month, day)
                os.makedirs(day_dir, exist_ok=True)
                
                # 타임스탬프를 포함한 파일명 생성
                timestamp = now.strftime('%Y%m%d_%H%M%S')
                stats_path = os.path.join(day_dir, f'stats_{timestamp}.json')
                
                data = {
                    'date': f"{year}-{month}-{day}",
                    'model_path': self.current_folder_path,
                    'total': int(self.total_count),
                    'ok': int(self.ok_count),
                    'ng': int(self.ng_count),
                    'pass_rate': (float(self.ok_count) / float(self.total_count) * 100.0) if self.total_count > 0 else 0.0,
                    'roi_ng_counts': self.roi_ng_counts.copy(),
                    'hourly_counts': self._serialize_hourly_counts(),
                    'saved_at': now.strftime('%Y-%m-%d %H:%M:%S'),
                    'session_end': True
                }
                
                import json
                with open(stats_path, 'w', encoding='utf-8') as f:
                    json.dump(data, f, ensure_ascii=False, indent=2)
                
                print(f"통계 저장 완료: {stats_path}")
            
            # 통계 초기화
            self.total_count = 0
            self.ok_count = 0
            self.ng_count = 0
            self.roi_ng_counts.clear()
            self.hourly_counts = self._create_empty_hourly_counts()
            
            # 화면 업데이트
            self._update_kpi_labels()
            self._update_roi_statistics_display()
            
            messagebox.showinfo("초기화 완료", "생산 지표가 초기화되었습니다.\n이전 통계는 별도 파일로 저장되었습니다.")
            
        except Exception as e:
            messagebox.showerror("오류", f"초기화 중 오류가 발생했습니다:\n{e}")
            print(f"초기화 오류: {e}")
    
    def _update_roi_ng_statistics(self, result_data):
        """ROI별 NG 카운트 갱신 및 사이드바 업데이트"""
        try:
            if not result_data or 'roi_results' not in result_data:
                return
            
            roi_results = result_data['roi_results']
            # ROI별 NG 카운트 증가
            for roi_result in roi_results:
                roi_name = roi_result['roi'].get('name', 'Unknown')
                if roi_result['result'] == 'NG':
                    self.roi_ng_counts[roi_name] = self.roi_ng_counts.get(roi_name, 0) + 1
            
            # 사이드바 업데이트
            self._update_roi_statistics_display()
        except Exception as e:
            print(f"ROI 통계 업데이트 오류: {e}")

    def _update_roi_statistics_display(self):
        """사이드바 ROI NG 통계 표시 업데이트"""
        try:
            if not hasattr(self, 'roi_stats_scroll_frame'):
                return
            
            # 기존 위젯 제거
            for widget in self.roi_stats_scroll_frame.winfo_children():
                widget.destroy()
            
            if not self.roi_ng_counts:
                empty_label = ctk.CTkLabel(
                    self.roi_stats_scroll_frame,
                    text="NG 발생 이력 없음",
                    font=ctk.CTkFont(size=12),
                    text_color="gray60"
                )
                empty_label.pack(pady=5)
                return
            
            # NG 발생 많은 순으로 정렬
            sorted_rois = sorted(self.roi_ng_counts.items(), key=lambda x: x[1], reverse=True)
            
            for roi_name, ng_count in sorted_rois:
                roi_item = ctk.CTkFrame(self.roi_stats_scroll_frame, fg_color="gray95")
                roi_item.pack(fill="x", pady=2)
                
                ctk.CTkLabel(
                    roi_item,
                    text=roi_name,
                    font=ctk.CTkFont(size=12, weight="bold"),
                    anchor="w"
                ).pack(side="left", padx=8, pady=4)
                
                ctk.CTkLabel(
                    roi_item,
                    text=f"NG: {ng_count}",
                    font=ctk.CTkFont(size=12),
                    text_color="red",
                    anchor="e"
                ).pack(side="right", padx=8, pady=4)
        except Exception as e:
            print(f"ROI 통계 표시 업데이트 오류: {e}")
    
    def update_roi_threshold_display(self):
        """ROI별 임계값 설정 표시 업데이트"""
        try:
            if not hasattr(self, 'roi_threshold_scroll_frame'):
                return
            
            # 기존 위젯 제거
            for widget in self.roi_threshold_scroll_frame.winfo_children():
                widget.destroy()
            
            if not self.current_folder_path:
                empty_label = ctk.CTkLabel(
                    self.roi_threshold_scroll_frame,
                    text="ROI 설정 없음",
                    font=ctk.CTkFont(size=12),
                    text_color="gray60"
                )
                empty_label.pack(pady=5)
                return
            
            # ROI 설정 파일 로드 (패턴 검사 + 명암 검사)
            from folder_structure import get_function_folder
            import json
            
            all_roi_settings = []
            
            # 패턴 검사 ROI 로드
            pattern_path = get_function_folder(self.current_folder_path, "pattern_inspection")
            pattern_roi_file = os.path.join(pattern_path, "roi_settings.json")
            if os.path.exists(pattern_roi_file):
                with open(pattern_roi_file, 'r', encoding='utf-8') as f:
                    pattern_rois = json.load(f)
                    for roi in pattern_rois:
                        roi['type'] = '패턴'  # 타입 구분
                        all_roi_settings.append(roi)
            
            # 명암 검사 ROI 로드
            brightness_path = get_function_folder(self.current_folder_path, "brightness_inspection")
            brightness_roi_file = os.path.join(brightness_path, "roi_settings.json")
            if os.path.exists(brightness_roi_file):
                with open(brightness_roi_file, 'r', encoding='utf-8') as f:
                    brightness_rois = json.load(f)
                    for roi in brightness_rois:
                        roi['type'] = '명암'  # 타입 구분
                        all_roi_settings.append(roi)
            
            if not all_roi_settings:
                empty_label = ctk.CTkLabel(
                    self.roi_threshold_scroll_frame,
                    text="ROI 설정 없음",
                    font=ctk.CTkFont(size=12),
                    text_color="gray60"
                )
                empty_label.pack(pady=5)
                return
            
            # 각 ROI별 임계값 표시
            for roi in all_roi_settings:
                # 체크된 ROI만 표시하거나 모든 ROI 표시 (요구사항에 따라 선택)
                roi_item = ctk.CTkFrame(self.roi_threshold_scroll_frame, fg_color="gray95")
                roi_item.pack(fill="x", pady=2)
                
                # ROI 타입과 이름
                roi_type = roi.get('type', 'Unknown')
                roi_name = roi.get('name', 'Unknown')
                roi_name_text = f"[{roi_type}] {roi_name}"
                
                roi_name_label = ctk.CTkLabel(
                    roi_item,
                    text=roi_name_text,
                    font=ctk.CTkFont(size=12, weight="bold"),
                    anchor="w"
                )
                roi_name_label.pack(side="left", padx=8, pady=4)
                
                # OK 범위 표시 (패턴 검사 vs 명암 검사 구분)
                if roi_type == '명암':
                    # 명암 검사: RGB 범위 사용
                    rgb_min = roi.get('rgb_min', 0)
                    rgb_max = roi.get('rgb_max', 60)
                    range_text = f"RGB: {rgb_min:.0f} ~ {rgb_max:.0f}"
                else:
                    # 패턴 검사: OK 범위 또는 임계값 사용
                    ok_min = roi.get('ok_min', None)
                    ok_max = roi.get('ok_max', None)
                    threshold = roi.get('threshold', None)
                    
                    if ok_min is not None or ok_max is not None:
                        # OK 범위가 설정된 경우
                        lower = ok_min if ok_min is not None else (threshold if threshold is not None else 0.0)
                        upper = ok_max if ok_max is not None else 1.0
                        range_text = f"OK: {lower:.2f} ~ {upper:.2f}"
                    elif threshold is not None:
                        # 임계값만 설정된 경우
                        range_text = f"임계값: {threshold:.2f}"
                    else:
                        # 기본값
                        range_text = "임계값: 0.80"
                
                # OK 범위, RGB 범위, 임계값 모두 초록색
                label_color = "green" if ("OK:" in range_text or "RGB:" in range_text or "임계값:" in range_text) else "gray70"
                
                range_label = ctk.CTkLabel(
                    roi_item,
                    text=range_text,
                    font=ctk.CTkFont(size=11),
                    text_color=label_color,
                    anchor="e"
                )
                range_label.pack(side="right", padx=8, pady=4)
                
        except Exception as e:
            print(f"ROI 임계값 표시 업데이트 오류: {e}")
    
    def _load_daily_stats_if_exists(self):
        """저장된 통계가 있으면 로드"""
        try:
            if not self.current_folder_path:
                return
            
            from datetime import datetime as _dt
            now = _dt.now()
            year = now.strftime('%Y')
            month = now.strftime('%m')
            day = now.strftime('%d')
            stats_path = os.path.join(self.current_folder_path, 'result', year, month, day, 'stats.json')
            
            if os.path.exists(stats_path):
                import json
                with open(stats_path, 'r', encoding='utf-8') as f:
                    data = json.load(f)
                
                # 통계 로드
                self.total_count = self._safe_int(data.get('total', 0))
                self.ok_count = self._safe_int(data.get('ok', 0))
                self.ng_count = self._safe_int(data.get('ng', 0))
                self.roi_ng_counts = data.get('roi_ng_counts', {})
                self._apply_hourly_counts(data.get('hourly_counts'))
                print(f"저장된 통계 로드: {stats_path}")
        except Exception as e:
            print(f"통계 로드 오류: {e}")

if __name__ == "__main__":
    app = IndustrialInspectionSystem()
    app.mainloop()