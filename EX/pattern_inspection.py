import customtkinter as ctk
from tkinter import filedialog, messagebox, simpledialog
from PIL import Image, ImageTk
import os
import json
import cv2
import numpy as np
from folder_structure import get_function_folder
from korean_path_utils import cv2_imread_unicode, pil_load_with_exif

# 테마 설정
ctk.set_appearance_mode("light")
ctk.set_default_color_theme("blue")

class PatternInspectionWindow(ctk.CTkToplevel):
    def __init__(self, parent, callback=None, save_directory=None, normal_image_path=None, existing_roi_list=None):
        super().__init__(parent)
        
        # 윈도우 설정
        self.title("패턴 검사")
        self.geometry("1200x800")
        self.resizable(False, False)
        
        # 배경색 통일
        self.configure(fg_color="gray85")
        
        # 부모 윈도우 참조
        self.parent = parent
        self.callback = callback
        self.save_directory = save_directory
        
        # 이미지 관련 변수
        self.normal_image_path = normal_image_path
        self.roi_list = existing_roi_list if existing_roi_list else []  # 기존 ROI 목록으로 초기화
        self.current_roi = None  # 현재 선택된 ROI
        
        # 이미지 원본 (PIL)
        self.original_image = None
        self.display_image = None  # 표시용 이미지
        
        # 마우스 이벤트 관련
        self.drawing = False
        self.start_x = 0
        self.start_y = 0
        self.current_shape = "rectangle"  # rectangle, circle, polygon
        
        # ROI 추가 모드
        self.roi_adding_mode = False
        
        # Canvas를 위한 변수
        self.canvas_image_ref = None  # PhotoImage 참조 유지
        
        self.create_widgets()
        
        # 정상 이미지 자동 로드
        if self.normal_image_path and os.path.exists(self.normal_image_path):
            self.load_normal_image()
        
        # 기존 ROI가 있으면 미리보기 업데이트
        if self.roi_list:
            self.update_roi_preview()
    
    def create_widgets(self):
        # 메인 프레임
        main_frame = ctk.CTkFrame(self, fg_color="gray85")
        main_frame.pack(fill="both", expand=True, padx=10, pady=(10, 5))
        
        # 상단 이미지 영역
        image_frame = ctk.CTkFrame(main_frame, fg_color="gray85")
        image_frame.pack(fill="both", expand=True, pady=(0, 5))
        
        # 왼쪽: 정상 이미지 표시
        self.create_left_image_panel(image_frame)
        
        # 오른쪽: ROI 미리보기 및 설정
        self.create_right_control_panel(image_frame)
        
        # ROI 추가 모드 활성화 버튼
        self.create_roi_mode_button(main_frame)
        
        # 하단: 조절 및 실행 버튼
        self.create_bottom_controls(main_frame)
        
        # 하단 버튼
        self.create_bottom_buttons(main_frame)
    
    def create_left_image_panel(self, parent):
        """왼쪽 이미지 패널"""
        left_frame = ctk.CTkFrame(parent, fg_color="gray85")
        left_frame.pack(side="left", fill="both", expand=True, padx=(0, 5))
        
        # 정상 이미지 제목
        title_label = ctk.CTkLabel(
            left_frame,
            text="정상 이미지",
            font=ctk.CTkFont(size=16, weight="bold")
        )
        title_label.pack(pady=5)
        
        # Canvas를 사용하여 이미지 표시 (드래그 박스 그리기 위해)
        import tkinter as tk
        canvas_frame = ctk.CTkFrame(left_frame, fg_color="gray90")
        canvas_frame.pack(pady=5)
        
        self.image_canvas = tk.Canvas(
            canvas_frame,
            width=600,
            height=500,
            bg="gray90",
            highlightthickness=0
        )
        self.image_canvas.pack()
        
        # 마우스 이벤트 바인딩
        self.image_canvas.bind("<Button-1>", self.on_mouse_press)
        self.image_canvas.bind("<B1-Motion>", self.on_mouse_drag)
        self.image_canvas.bind("<ButtonRelease-1>", self.on_mouse_release)
        
        # 이미지 불러오기 버튼 (옵션)
        load_btn = ctk.CTkButton(
            left_frame,
            text="📁 이미지 불러오기",
            width=200,
            height=35,
            font=ctk.CTkFont(size=12),
            command=self.load_normal_image_from_file
        )
        load_btn.pack(pady=5)
    
    def create_right_control_panel(self, parent):
        """오른쪽 컨트롤 패널"""
        right_frame = ctk.CTkFrame(parent, fg_color="gray85")
        right_frame.pack(side="right", fill="both", expand=True, padx=(5, 0))
        
        # ROI 미리보기 영역
        preview_label = ctk.CTkLabel(
            right_frame,
            text="이미지에서 지정한 영역",
            font=ctk.CTkFont(size=14, weight="bold")
        )
        preview_label.pack(pady=(5, 2))
        
        self.roi_preview_label = ctk.CTkLabel(
            right_frame,
            text="영역",
            width=250,
            height=200,
            font=ctk.CTkFont(size=14),
            fg_color="gray90"
        )
        self.roi_preview_label.pack(pady=5)
        
        # 설정 영역 숨김 (ROI별로 개별 설정)
        info_label = ctk.CTkLabel(
            right_frame,
            text="ROI 목록에서 각 ROI를 선택하여\n개별 설정을 할 수 있습니다.",
            font=ctk.CTkFont(size=12),
            text_color="gray60",
            justify="center"
        )
        info_label.pack(pady=20)
    
    def create_roi_mode_button(self, parent):
        """ROI 추가 모드 버튼"""
        mode_frame = ctk.CTkFrame(parent, fg_color="gray85")
        mode_frame.pack(fill="x", pady=5)
        
        self.roi_mode_btn = ctk.CTkButton(
            mode_frame,
            text="➕ ROI 추가 모드",
            width=150,
            height=35,
            font=ctk.CTkFont(size=12),
            fg_color="gray60",
            hover_color="gray50",
            command=self.toggle_roi_mode
        )
        self.roi_mode_btn.pack(side="right", padx=20, pady=5)
    
    def create_bottom_controls(self, parent):
        """하단 조절 영역"""
        bottom_frame = ctk.CTkFrame(parent, fg_color="gray85")
        bottom_frame.pack(fill="x", pady=5)
        
        # 왼쪽: 밝기 조절, 임계값
        left_controls = ctk.CTkFrame(bottom_frame, fg_color="gray85")
        left_controls.pack(side="left", padx=20)
        
        # 밝기 조절
        brightness_frame = ctk.CTkFrame(left_controls, fg_color="gray85")
        brightness_frame.pack(anchor="w", pady=5)
        
        brightness_radio = ctk.CTkRadioButton(
            brightness_frame,
            text="밝기 조절",
            value="brightness"
        )
        brightness_radio.pack(anchor="w")
        
        brightness_slider = ctk.CTkSlider(
            brightness_frame,
            from_=0,
            to=100,
            width=150
        )
        brightness_slider.pack(side="left", padx=(10, 2))
        
        brightness_entry = ctk.CTkEntry(
            brightness_frame,
            width=80,
            height=25,
            placeholder_text="입력값"
        )
        brightness_entry.pack(side="left", padx=2)
        
        # 임계값
        threshold_frame = ctk.CTkFrame(left_controls, fg_color="gray85")
        threshold_frame.pack(anchor="w", pady=5)
        
        threshold_radio = ctk.CTkRadioButton(
            threshold_frame,
            text="임계값",
            value="threshold"
        )
        threshold_radio.pack(anchor="w")
        
        self.threshold_entry = ctk.CTkEntry(
            threshold_frame,
            width=100,
            height=25
        )
        self.threshold_entry.pack(side="left", padx=10)
        
        # 오른쪽: 테스트 실행, ROI 목록
        right_controls = ctk.CTkFrame(bottom_frame, fg_color="gray85")
        right_controls.pack(side="right", padx=20)
        
        test_btn = ctk.CTkButton(
            right_controls,
            text="테스트 실행",
            width=100,
            height=40,
            font=ctk.CTkFont(size=14),
            command=self.run_test
        )
        test_btn.pack(side="left", padx=5)
        
        roi_list_btn = ctk.CTkButton(
            right_controls,
            text="ROI 목록",
            width=100,
            height=40,
            font=ctk.CTkFont(size=14),
            fg_color="green",
            hover_color="darkgreen",
            command=self.show_roi_list
        )
        roi_list_btn.pack(side="left", padx=5)
        
        # 저장 버튼 (ROI 목록 옆에 추가)
        save_btn = ctk.CTkButton(
            right_controls,
            text="저장",
            width=100,
            height=40,
            font=ctk.CTkFont(size=14),
            fg_color="orange",
            hover_color="darkorange",
            command=self.save_settings
        )
        save_btn.pack(side="left", padx=5)
    
    def create_bottom_buttons(self, parent):
        """하단 버튼들 (비워둠 - 버튼들은 create_bottom_controls에 추가됨)"""
        pass
    
    def load_normal_image(self):
        """정상 이미지 로드 및 표시"""
        if not self.normal_image_path or not os.path.exists(self.normal_image_path):
            return
        
        try:
            # EXIF orientation 처리하여 이미지 로드
            self.original_image = pil_load_with_exif(self.normal_image_path)
            if self.original_image is None:
                messagebox.showerror("오류", "이미지를 로드할 수 없습니다.")
                return
            
            # 이미지 크기 조정
            display_size = (600, 500)
            image = self.original_image.copy()
            image.thumbnail(display_size, Image.Resampling.LANCZOS)
            
            # 표시용 이미지 저장
            self.display_image = image
            
            # PhotoImage로 변환
            photo = ImageTk.PhotoImage(image)
            
            # Canvas에 이미지 표시
            self.image_canvas.create_image(0, 0, anchor="nw", image=photo)
            self.image_canvas.image = photo  # 참조 유지
            
            # 기존 이미지 지우고 새로 그림
            self.image_canvas.delete("roi_box")  # 드래그 박스 제거
            
            # 기존 ROI들이 있으면 표시
            self.draw_existing_rois()
            
        except Exception as e:
            messagebox.showerror("오류", f"이미지 로드 중 오류: {e}")
    
    def draw_existing_rois(self):
        """기존 ROI들을 Canvas에 표시"""
        if not self.original_image or not self.display_image or not self.roi_list:
            return
        
        try:
            # 원본 이미지와 표시 이미지의 크기 비율 계산
            original_width, original_height = self.original_image.size
            display_width, display_height = self.display_image.size
            
            scale_x = display_width / original_width
            scale_y = display_height / original_height
            
            # 각 ROI를 Canvas에 그리기
            for roi in self.roi_list:
                x = int(roi['x'] * scale_x)
                y = int(roi['y'] * scale_y)
                w = int(roi['width'] * scale_x)
                h = int(roi['height'] * scale_y)
                
                # ROI 박스 그리기 (파란색)
                self.image_canvas.create_rectangle(
                    x, y, x + w, y + h,
                    outline="blue", width=2, tags="roi_persistent"
                )
                
                # ROI 이름 표시
                self.image_canvas.create_text(
                    x, y - 10,
                    text=roi.get('name', 'ROI'),
                    fill="blue",
                    anchor="w",
                    tags="roi_persistent"
                )
        except Exception as e:
            print(f"ROI 그리기 오류: {e}")
    
    def load_normal_image_from_file(self):
        """파일에서 정상 이미지 불러오기"""
        filetypes = [
            ("이미지 파일", "*.jpg *.jpeg *.png *.bmp *.gif *.tiff"),
            ("모든 파일", "*.*")
        ]
        
        file_path = filedialog.askopenfilename(
            title="정상 이미지를 선택하세요",
            filetypes=filetypes
        )
        
        if file_path:
            self.normal_image_path = file_path
            self.load_normal_image()
    
    def on_mouse_press(self, event):
        """마우스 눌림"""
        if not self.roi_adding_mode:
            return
        
        self.drawing = True
        self.start_x = event.x
        self.start_y = event.y
    
    def on_mouse_drag(self, event):
        """마우스 드래그"""
        if not self.drawing:
            return
        
        # 드래그 박스 업데이트
        self.image_canvas.delete("roi_box")
        self.image_canvas.create_rectangle(
            self.start_x, self.start_y, event.x, event.y,
            outline="red", width=2, tags="roi_box"
        )
    
    def on_mouse_release(self, event):
        """마우스 놓음"""
        if not self.drawing:
            return
        
        end_x = event.x
        end_y = event.y
        
        # 드래그 박스 제거
        self.image_canvas.delete("roi_box")
        
        # ROI 영역 계산
        x1 = min(self.start_x, end_x)
        y1 = min(self.start_y, end_y)
        x2 = max(self.start_x, end_x)
        y2 = max(self.start_y, end_y)
        
        width = x2 - x1
        height = y2 - y1
        
        if width > 10 and height > 10:  # 최소 크기 제한
            # ROI 추가
            self.add_roi(x1, y1, width, height)
            # ROI 추가 모드 비활성화
            self.toggle_roi_mode()
        
        self.drawing = False
    
    def toggle_roi_mode(self):
        """ROI 추가 모드 토글"""
        self.roi_adding_mode = not self.roi_adding_mode
        
        if self.roi_adding_mode:
            self.roi_mode_btn.configure(
                text="❌ ROI 추가 모드 (취소)",
                fg_color="red",
                hover_color="darkred"
            )
            self.image_canvas.configure(cursor="crosshair")
        else:
            self.roi_mode_btn.configure(
                text="➕ ROI 추가 모드",
                fg_color="gray60",
                hover_color="gray50"
            )
            self.image_canvas.configure(cursor="arrow")
    
    def add_roi(self, x, y, width, height):
        """ROI 추가"""
        # 다이얼로그를 맨 앞으로 가져오기
        self.lift()
        self.focus_force()
        
        # ROI 이름 입력
        name = simpledialog.askstring(
            "ROI 이름",
            "ROI 이름을 입력하세요:",
            initialvalue=f"ROI_{len(self.roi_list)+1}",
            parent=self
        )
        
        if not name:
            return
        
        # Canvas 좌표를 원본 이미지 좌표로 변환
        if self.original_image and self.display_image:
            original_width, original_height = self.original_image.size
            display_width, display_height = self.display_image.size
            
            scale_x = original_width / display_width
            scale_y = original_height / display_height
            
            x_original = int(x * scale_x)
            y_original = int(y * scale_y)
            width_original = int(width * scale_x)
            height_original = int(height * scale_y)
        else:
            x_original = x
            y_original = y
            width_original = width
            height_original = height
        
        # ROI 추가 (원본 이미지 좌표로 저장)
        roi_data = {
            'id': len(self.roi_list),
            'name': name,
            'x': x_original,
            'y': y_original,
            'width': width_original,
            'height': height_original,
            'threshold': 0.8,  # 하위호환용
            'ok_min': 0.8,
            'ok_max': 1.0,
            'selected': False
        }
        
        self.roi_list.append(roi_data)
        
        # Canvas에 새 ROI 그리기
        self.draw_new_roi(roi_data)
        
        # 미리보기 업데이트
        self.update_roi_preview()
    
    def draw_new_roi(self, roi):
        """새로 추가된 ROI를 Canvas에 그림"""
        if not self.original_image or not self.display_image:
            return
        
        try:
            # 원본 이미지와 표시 이미지의 크기 비율 계산
            original_width, original_height = self.original_image.size
            display_width, display_height = self.display_image.size
            
            scale_x = display_width / original_width
            scale_y = display_height / original_height
            
            x = int(roi['x'] * scale_x)
            y = int(roi['y'] * scale_y)
            w = int(roi['width'] * scale_x)
            h = int(roi['height'] * scale_y)
            
            # ROI 박스 그리기 (파란색)
            self.image_canvas.create_rectangle(
                x, y, x + w, y + h,
                outline="blue", width=2, tags="roi_persistent"
            )
            
            # ROI 이름 표시
            self.image_canvas.create_text(
                x, y - 10,
                text=roi.get('name', 'ROI'),
                fill="blue",
                anchor="w",
                tags="roi_persistent"
            )
        except Exception as e:
            print(f"새 ROI 그리기 오류: {e}")
    
    def update_roi_preview(self):
        """ROI 미리보기 업데이트"""
        if not self.original_image:
            return
        
        # 선택된 ROI 찾기
        selected_roi = None
        for roi in reversed(self.roi_list):  # 마지막부터 검색
            if roi.get('selected', False):
                selected_roi = roi
                break
        
        # 선택된 것이 없으면 마지막 추가된 ROI 표시
        if not selected_roi and self.roi_list:
            selected_roi = self.roi_list[-1]
        
        if selected_roi:
            # ROI 영역 추출 (이미 원본 이미지 좌표로 저장되어 있음)
            roi_image = self.original_image.crop((
                selected_roi['x'],
                selected_roi['y'],
                selected_roi['x'] + selected_roi['width'],
                selected_roi['y'] + selected_roi['height']
            ))
            
            # 크기 조정
            preview_size = (250, 200)
            roi_image.thumbnail(preview_size, Image.Resampling.LANCZOS)
            
            # 표시
            photo = ImageTk.PhotoImage(roi_image)
            self.roi_preview_label.configure(image=photo, text="")
            self.roi_preview_label.image = photo
        else:
            # 아무것도 없으면 빈 레이블
            self.roi_preview_label.configure(image="", text="영역 지정 후 미리보기 표시")
    
    def show_roi_list(self):
        """ROI 목록 창 표시"""
        roi_list_window = ROIListWindow(self, self.roi_list)
        roi_list_window.lift()
        roi_list_window.focus_force()
        self.wait_window(roi_list_window)
        
        # 선택된 ROI 미리보기 업데이트
        self.update_roi_preview()
    
    def redraw_all_rois(self):
        """모든 ROI를 Canvas에 다시 그리기"""
        # 기존 ROI 지우기
        self.image_canvas.delete("roi_persistent")
        
        # 모든 ROI 다시 그리기
        if self.roi_list:
            self.draw_existing_rois()
    
    def run_test(self):
        """테스트 실행"""
        if not self.roi_list:
            messagebox.showwarning("경고", "ROI를 먼저 추가해주세요.")
            return
        
        # 선택된 ROI만 필터링 (선택 안되면 모든 ROI 사용)
        selected_rois = [roi for roi in self.roi_list if roi.get('selected', False)]
        if not selected_rois:
            selected_rois = self.roi_list  # 선택된 것이 없으면 모든 ROI 사용
        
        # 테스트 이미지 불러오기
        test_images = self.load_test_images()
        if not test_images:
            messagebox.showwarning("경고", "테스트 이미지를 찾을 수 없습니다.")
            return
        
        # 검사 실행
        results = []
        for test_image_path in test_images:
            result_image = self.perform_inspection(test_image_path, selected_rois)
            if result_image is not None:
                results.append({
                    'image_path': test_image_path,
                    'result_image': result_image,
                    'filename': os.path.basename(test_image_path)
                })
        
        if not results:
            messagebox.showwarning("경고", "검사를 실행할 수 없습니다.")
            return
        
        # 결과 창 표시
        TestResultWindow(self, results)
    
    def load_test_images(self):
        """테스트 이미지 로드"""
        # 1. save_directory에서 test_data 폴더 찾기
        if self.save_directory:
            test_data_folder = get_function_folder(self.save_directory, "test_data")
            if os.path.exists(test_data_folder):
                test_images = []
                for file in os.listdir(test_data_folder):
                    if file.lower().endswith(('.jpg', '.jpeg', '.png', '.bmp', '.tiff')):
                        test_images.append(os.path.join(test_data_folder, file))
                if test_images:
                    return test_images
        
        # 2. 파일 선택 다이얼로그
        filetypes = [
            ("이미지 파일", "*.jpg *.jpeg *.png *.bmp *.gif *.tiff"),
            ("모든 파일", "*.*")
        ]
        
        files = filedialog.askopenfilenames(
            title="테스트 이미지를 선택하세요",
            filetypes=filetypes
        )
        
        return list(files) if files else []
    
    def perform_inspection(self, test_image_path, rois):
        """검사 수행"""
        try:
            # 테스트 이미지 로드 (한국어 경로 지원)
            test_image = cv2_imread_unicode(test_image_path, cv2.IMREAD_GRAYSCALE)
            if test_image is None:
                return None
            
            # 정상 이미지 로드 (템플릿 추출용)
            if not self.normal_image_path or not os.path.exists(self.normal_image_path):
                return None
            
            normal_image = cv2_imread_unicode(self.normal_image_path, cv2.IMREAD_GRAYSCALE)
            if normal_image is None:
                return None
            
            # 검사 결과 이미지 생성
            result_image = test_image.copy()
            result_image = cv2.cvtColor(result_image, cv2.COLOR_GRAY2BGR)
            
            # 이미지 크기에 따른 동적 폰트 크기 및 박스 두께 계산
            img_height, img_width = test_image.shape[:2]
            img_diagonal = np.sqrt(img_width**2 + img_height**2)
            
            # 해상도에 비례한 폰트 크기 계산 (기본 0.5, 최대 3.0)
            base_font_scale = 0.5
            font_scale = base_font_scale * (img_diagonal / 2000.0)  # 2000px 기준
            font_scale = max(0.8, min(3.0, font_scale))  # 최소 0.8, 최대 3.0
            
            # 박스 두께도 동적으로 조정
            box_thickness = max(2, int(2 * (img_diagonal / 2000.0)))
            box_thickness = min(10, box_thickness)  # 최대 10
            
            # 텍스트 두께도 조정
            text_thickness = max(1, int(1 * (img_diagonal / 2000.0)))
            text_thickness = min(5, text_thickness)  # 최대 5
            
            # 각 ROI 검사
            all_ok = True
            for roi in rois:
                x = roi['x']
                y = roi['y']
                w = roi['width']
                h = roi['height']
                # 임계값(범위 지원 + 하위호환)
                ok_min = roi.get('ok_min', None)
                ok_max = roi.get('ok_max', None)
                threshold = roi.get('threshold', None)
                
                # ROI 영역 추출
                if y + h <= normal_image.shape[0] and x + w <= normal_image.shape[1]:
                    template = normal_image[y:y+h, x:x+w]
                else:
                    continue
                
                if y + h <= test_image.shape[0] and x + w <= test_image.shape[1]:
                    roi_region = test_image[y:y+h, x:x+w]
                else:
                    continue
                
                # 크기 맞추기
                if template.shape != roi_region.shape:
                    roi_region = cv2.resize(roi_region, (template.shape[1], template.shape[0]))
                
                # 유사도 계산
                score = self.calculate_similarity(template, roi_region)
                
                # 판정
                if ok_min is not None or ok_max is not None:
                    lower = ok_min if ok_min is not None else (threshold if threshold is not None else 0.0)
                    upper = ok_max if ok_max is not None else 1.0
                    result = 'OK' if (score >= lower and score <= upper) else 'NG'
                else:
                    th = threshold if threshold is not None else 0.8
                    result = 'OK' if score >= th else 'NG'
                if result == 'NG':
                    all_ok = False
                
                # 박스 그리기
                color = (0, 255, 0) if result == 'OK' else (0, 0, 255)
                cv2.rectangle(result_image, (x, y), (x + w, y + h), color, box_thickness)
                
                # 결과 텍스트
                text = f"{roi['name']}: {result} ({score:.2f})"
                text_y = y - 10 if y > 20 else y + 30
                
                # 텍스트 배경 박스 추가 (가독성 향상)
                (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, text_thickness)
                cv2.rectangle(result_image, 
                             (x - 2, text_y - text_height - 2), 
                             (x + text_width + 2, text_y + baseline + 2), 
                             (0, 0, 0), -1)  # 검은색 배경
                
                cv2.putText(result_image, text, (x, text_y),
                           cv2.FONT_HERSHEY_SIMPLEX, font_scale, color, text_thickness)
            
            # 최종 결과 표시 (더 크게)
            final_font_scale = font_scale * 2.0
            final_font_scale = min(5.0, final_font_scale)  # 최대 5.0
            final_thickness = max(2, int(text_thickness * 1.5))
            final_result = 'OK' if all_ok else 'NG'
            final_color = (0, 255, 0) if all_ok else (0, 0, 255)
            cv2.putText(result_image, f"Final: {final_result}", (10, 30),
                       cv2.FONT_HERSHEY_SIMPLEX, final_font_scale, final_color, final_thickness)
            
            return result_image
            
        except Exception as e:
            print(f"검사 오류: {e}")
            return None
    
    def calculate_similarity(self, template, test_roi):
        """유사도 계산"""
        try:
            # 크기 정규화
            if template.shape[0] > test_roi.shape[0] or template.shape[1] > test_roi.shape[1]:
                scale = min(test_roi.shape[0] / template.shape[0], test_roi.shape[1] / template.shape[1])
                new_w = max(1, int(template.shape[1] * scale))
                new_h = max(1, int(template.shape[0] * scale))
                template = cv2.resize(template, (new_w, new_h))
            
            # 여러 매칭 방법 시도
            methods = [cv2.TM_CCOEFF_NORMED, cv2.TM_CCORR_NORMED, cv2.TM_SQDIFF_NORMED]
            scores = []
            
            for method in methods:
                res = cv2.matchTemplate(test_roi, template, method)
                if method == cv2.TM_SQDIFF_NORMED:
                    score = 1.0 - float(cv2.minMaxLoc(res)[0])
                else:
                    score = float(cv2.minMaxLoc(res)[1])
                scores.append(max(0.0, score))
            
            # 평균 점수 반환
            return float(np.mean(scores))
            
        except Exception:
            return 0.0
    
    def save_settings(self):
        """ROI 및 임계값 설정 저장"""
        if not self.roi_list:
            messagebox.showwarning("경고", "ROI를 추가해주세요.")
            return
        
        # save_directory가 없으면 저장 불가
        if not self.save_directory:
            messagebox.showwarning("경고", "저장할 경로를 찾을 수 없습니다.")
            return
        
        try:
            # pattern_inspection 폴더 찾기
            config_dir = get_function_folder(self.save_directory, "pattern_inspection")
            os.makedirs(config_dir, exist_ok=True)
            
            # ROI 설정 저장
            config_path = os.path.join(config_dir, "roi_settings.json")
            
            # ROI 데이터를 JSON 형식으로 저장
            with open(config_path, 'w', encoding='utf-8') as f:
                json.dump(self.roi_list, f, indent=2, ensure_ascii=False)
            
            messagebox.showinfo("저장 완료", f"ROI 설정이 저장되었습니다.\n{config_path}")
            
            # 저장 후 창 닫기
            self.grab_release()
            self.destroy()
            
        except Exception as e:
            messagebox.showerror("오류", f"저장 중 오류가 발생했습니다:\n{e}")
    
    def confirm(self):
        """확인 - ROI 데이터 저장"""
        if not self.roi_list:
            messagebox.showwarning("경고", "ROI를 추가해주세요.")
            return
        
        self.grab_release()
        self.destroy()
    
    def cancel(self):
        """취소"""
        self.grab_release()
        self.destroy()


class ROIListWindow(ctk.CTkToplevel):
    def __init__(self, parent, roi_list):
        super().__init__(parent)
        
        self.title("ROI 목록")
        self.geometry("400x500")
        self.resizable(False, False)
        
        self.roi_list = roi_list
        self.parent = parent  # 부모 창 참조
        
        # 최상단에 표시
        self.lift()
        self.focus_force()
        self.grab_set()
        
        self.create_widgets()
    
    def create_widgets(self):
        main_frame = ctk.CTkFrame(self)
        main_frame.pack(fill="both", expand=True, padx=10, pady=10)
        
        # 제목
        title = ctk.CTkLabel(
            main_frame,
            text="ROI 목록",
            font=ctk.CTkFont(size=18, weight="bold")
        )
        title.pack(pady=10)
        
        # ROI 목록 스크롤
        self.roi_scroll_frame = ctk.CTkScrollableFrame(main_frame, height=350)
        self.roi_scroll_frame.pack(fill="both", expand=True, pady=10)
        
        # ROI 목록 표시
        self.update_roi_list()
        
        # ROI 추가 버튼
        add_btn = ctk.CTkButton(
            main_frame,
            text="+ ROI 추가",
            width=150,
            height=35,
            font=ctk.CTkFont(size=12),
            command=self.add_new_roi
        )
        add_btn.pack(pady=10)
        
        # 닫기 버튼
        close_btn = ctk.CTkButton(
            main_frame,
            text="닫기",
            width=100,
            height=35,
            font=ctk.CTkFont(size=12),
            command=self.destroy
        )
        close_btn.pack(pady=5)
    
    def update_roi_list(self):
        """ROI 목록 업데이트"""
        # 기존 위젯 제거
        for widget in self.roi_scroll_frame.winfo_children():
            widget.destroy()
        
        if not self.roi_list:
            empty_label = ctk.CTkLabel(
                self.roi_scroll_frame,
                text="ROI가 없습니다.",
                text_color="gray60"
            )
            empty_label.pack(pady=50)
            return
        
        # ROI 항목 표시
        for i, roi in enumerate(self.roi_list, 1):
            roi_item = ctk.CTkFrame(self.roi_scroll_frame, fg_color="gray90")
            roi_item.pack(fill="x", pady=5)
            
            # 체크박스와 이름
            name_frame = ctk.CTkFrame(roi_item, fg_color="transparent")
            name_frame.pack(fill="x", padx=10, pady=5)
            
            checkbox = ctk.CTkCheckBox(
                name_frame,
                text=f"{i}. {roi['name']}"
            )
            # ROI의 selected 상태를 체크박스 초기값으로 설정
            # selected 속성이 없으면 기본값 False (체크 안하면 제외)
            initial_selected = roi.get('selected', False)
            checkbox.select() if initial_selected else checkbox.deselect()
            checkbox.pack(side="left")
            checkbox.configure(command=lambda r=roi, c=checkbox: self.toggle_roi_selection(r, c))
            
            # OK 범위 입력 (최소/최대)
            range_frame = ctk.CTkFrame(roi_item, fg_color="transparent")
            range_frame.pack(fill="x", padx=10, pady=5)

            range_label = ctk.CTkLabel(
                range_frame,
                text="OK 범위:",
                font=ctk.CTkFont(size=12)
            )
            range_label.pack(side="left")

            ok_min_entry = ctk.CTkEntry(range_frame, width=70, height=25)
            ok_min_entry.insert(0, str(roi.get('ok_min', roi.get('threshold', 0.8))))
            ok_min_entry.pack(side="left", padx=4)
            ok_min_entry.bind("<KeyRelease>", lambda e, r=roi, entry=ok_min_entry: self.update_ok_min(r, entry.get()))

            sep_label = ctk.CTkLabel(range_frame, text="~")
            sep_label.pack(side="left")

            ok_max_entry = ctk.CTkEntry(range_frame, width=70, height=25)
            ok_max_entry.insert(0, str(roi.get('ok_max', 1.0)))
            ok_max_entry.pack(side="left", padx=4)
            ok_max_entry.bind("<KeyRelease>", lambda e, r=roi, entry=ok_max_entry: self.update_ok_max(r, entry.get()))

            # (선택) 단일 임계값 입력 - 하위호환용
            threshold_frame = ctk.CTkFrame(roi_item, fg_color="transparent")
            threshold_frame.pack(fill="x", padx=10, pady=(0,5))
            
            threshold_label = ctk.CTkLabel(
                threshold_frame,
                text="단일 임계값(하위호환):",
                font=ctk.CTkFont(size=12)
            )
            threshold_label.pack(side="left")
            
            threshold_entry = ctk.CTkEntry(
                threshold_frame,
                width=80,
                height=25
            )
            threshold_entry.insert(0, str(roi.get('threshold', 0.8)))
            threshold_entry.pack(side="left", padx=5)
            threshold_entry.bind("<KeyRelease>", lambda e, r=roi, entry=threshold_entry: self.update_threshold(r, entry.get()))
            
            # 삭제 버튼
            delete_btn = ctk.CTkButton(
                threshold_frame,
                text="삭제",
                width=60,
                height=25,
                fg_color="red",
                hover_color="darkred",
                command=lambda r=roi: self.delete_roi(r)
            )
            delete_btn.pack(side="right")
    
    def toggle_roi_selection(self, roi, checkbox):
        """ROI 선택 토글"""
        roi['selected'] = checkbox.get()
        
        # 부모 창의 미리보기 업데이트
        if hasattr(self, 'parent') and hasattr(self.parent, 'update_roi_preview'):
            self.parent.update_roi_preview()
    
    def update_threshold(self, roi, value):
        """임계값 업데이트"""
        try:
            roi['threshold'] = float(value)
        except ValueError:
            pass
    
    def update_ok_min(self, roi, value):
        """OK 범위 하한 업데이트"""
        try:
            roi['ok_min'] = float(value)
        except ValueError:
            pass
    
    def update_ok_max(self, roi, value):
        """OK 범위 상한 업데이트"""
        try:
            roi['ok_max'] = float(value)
        except ValueError:
            pass
    
    def delete_roi(self, roi):
        """ROI 삭제"""
        result = messagebox.askyesno("삭제 확인", f"'{roi['name']}'을 삭제하시겠습니까?")
        if result:
            self.roi_list.remove(roi)
            self.update_roi_list()
            # 부모 창의 Canvas에서도 ROI 다시 그리기
            if hasattr(self, 'parent') and hasattr(self.parent, 'redraw_all_rois'):
                self.parent.redraw_all_rois()
    
    def add_new_roi(self):
        """새 ROI 추가 (메인 창으로 돌아가서 드래그하도록)"""
        messagebox.showinfo("안내", "메인 화면에서 이미지 영역을 드래그하여 ROI를 추가하세요.")
        self.destroy()


class TestResultWindow(ctk.CTkToplevel):
    """테스트 결과 표시 창"""
    def __init__(self, parent, results):
        super().__init__(parent)
        
        # 윈도우 설정
        self.title("테스트 결과")
        self.geometry("900x700")
        self.resizable(False, False)
        self.configure(fg_color="gray85")
        
        self.parent = parent
        self.results = results  # 검사 결과 리스트
        self.current_index = 0  # 현재 이미지 인덱스
        
        # 최상단에 표시
        self.lift()
        self.focus_force()
        self.grab_set()
        
        self.create_widgets()
        self.show_current_result()
    
    def create_widgets(self):
        """위젯 생성"""
        # 메인 프레임
        main_frame = ctk.CTkFrame(self, fg_color="gray85")
        main_frame.pack(fill="both", expand=True, padx=10, pady=10)
        
        # 제목
        title_label = ctk.CTkLabel(
            main_frame,
            text="테스트 검사 결과",
            font=ctk.CTkFont(size=20, weight="bold")
        )
        title_label.pack(pady=10)
        
        # 이미지 표시 영역
        image_frame = ctk.CTkFrame(main_frame, fg_color="white")
        image_frame.pack(fill="both", expand=True, pady=10, padx=10)
        
        self.result_image_label = ctk.CTkLabel(
            image_frame,
            text="이미지 로딩 중...",
            width=800,
            height=500
        )
        self.result_image_label.pack(expand=True, padx=10, pady=10)
        
        # 정보 표시
        self.info_label = ctk.CTkLabel(
            main_frame,
            text="",
            font=ctk.CTkFont(size=14),
            text_color="gray60"
        )
        self.info_label.pack(pady=5)
        
        # 네비게이션 버튼
        nav_frame = ctk.CTkFrame(main_frame, fg_color="gray85")
        nav_frame.pack(fill="x", pady=10, padx=10)
        
        # 이전 버튼
        prev_btn = ctk.CTkButton(
            nav_frame,
            text="← 이전",
            width=120,
            height=40,
            font=ctk.CTkFont(size=14),
            command=self.show_previous
        )
        prev_btn.pack(side="left", padx=10)
        
        # 현재 인덱스 표시
        self.index_label = ctk.CTkLabel(
            nav_frame,
            text="",
            font=ctk.CTkFont(size=14, weight="bold")
        )
        self.index_label.pack(side="left", expand=True)
        
        # 다음 버튼
        next_btn = ctk.CTkButton(
            nav_frame,
            text="다음 →",
            width=120,
            height=40,
            font=ctk.CTkFont(size=14),
            command=self.show_next
        )
        next_btn.pack(side="right", padx=10)
        
        # 닫기 버튼
        close_btn = ctk.CTkButton(
            main_frame,
            text="닫기",
            width=100,
            height=35,
            font=ctk.CTkFont(size=14),
            command=self.destroy
        )
        close_btn.pack(pady=10)
    
    def show_current_result(self):
        """현재 결과 표시"""
        if not self.results or self.current_index < 0 or self.current_index >= len(self.results):
            return
        
        result = self.results[self.current_index]
        
        # 이미지 표시
        try:
            result_image = result['result_image']
            
            # OpenCV 이미지를 PIL로 변환
            result_rgb = cv2.cvtColor(result_image, cv2.COLOR_BGR2RGB)
            pil_image = Image.fromarray(result_rgb)
            
            # 크기 조정
            max_width, max_height = 800, 500
            pil_image.thumbnail((max_width, max_height), Image.Resampling.LANCZOS)
            
            # PhotoImage로 변환
            photo = ImageTk.PhotoImage(pil_image)
            
            # 표시
            self.result_image_label.configure(image=photo, text="")
            self.result_image_label.image = photo
            
        except Exception as e:
            print(f"이미지 표시 오류: {e}")
            self.result_image_label.configure(text="이미지 로드 실패")
        
        # 정보 업데이트
        self.info_label.configure(text=f"파일명: {result['filename']}")
        
        # 인덱스 업데이트
        self.index_label.configure(
            text=f"{self.current_index + 1} / {len(self.results)}"
        )
    
    def show_previous(self):
        """이전 결과 표시"""
        if self.current_index > 0:
            self.current_index -= 1
            self.show_current_result()
    
    def show_next(self):
        """다음 결과 표시"""
        if self.current_index < len(self.results) - 1:
            self.current_index += 1
            self.show_current_result()

if __name__ == "__main__":
    root = ctk.CTk()
    root.withdraw()
    pattern_window = PatternInspectionWindow(root)
    root.mainloop()

