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

class PositionCorrectionWindow(ctk.CTkToplevel):
    def __init__(self, parent, callback=None, save_directory=None, normal_image_path=None, test_image_path=None):
        super().__init__(parent)
        
        # 윈도우 설정
        self.title("위치 보정")
        self.geometry("1200x800")
        self.resizable(False, False)
        
        # 배경색 통일
        self.configure(fg_color="gray85")
        
        # 부모 윈도우 참조
        self.parent = parent
        self.callback = callback
        
        # 저장 디렉토리 설정 (없으면 None)
        self.save_directory = save_directory
        
        # 이미지 관련 변수 (매개변수로 받은 경로)
        self.normal_image_path = normal_image_path
        self.test_image_path = test_image_path
        self.corrected_test_image = None  # 보정된 테스트 이미지
        
        # 파라미터 임시 저장 변수
        self.angle_start = None
        self.angle_end = None
        self.threshold_value = None
        self.is_corrected = False
        
        self.create_widgets()
        
        # 이미지 경로가 전달된 경우 바로 표시
        if self.normal_image_path and os.path.exists(self.normal_image_path):
            self.display_image(self.normal_image_path, self.normal_image_label)
        if self.test_image_path and os.path.exists(self.test_image_path):
            self.display_image(self.test_image_path, self.test_image_label)
        
    def create_widgets(self):
        # 메인 프레임
        main_frame = ctk.CTkFrame(self, fg_color="gray85")
        main_frame.pack(fill="both", expand=True, padx=10, pady=(10, 5))
        
        # 이미지 표시 영역
        self.create_image_area(main_frame)
        
        # 컨트롤 영역
        self.create_control_area(main_frame)
        
        # 하단 버튼들
        self.create_bottom_buttons(main_frame)
        
    def create_image_area(self, parent):
        """이미지 표시 영역 생성"""
        image_frame = ctk.CTkFrame(parent, fg_color="gray85")
        image_frame.pack(fill="both", expand=True, pady=(0, 5))
        
        # 이미지 패널들을 가로로 배치
        left_panel = ctk.CTkFrame(image_frame, fg_color="gray85")
        left_panel.pack(side="left", fill="both", expand=True, padx=(0, 5))
        
        right_panel = ctk.CTkFrame(image_frame, fg_color="gray85")
        right_panel.pack(side="right", fill="both", expand=True, padx=(5, 0))
        
        # 왼쪽 - 정상 이미지
        self.create_image_panel(left_panel, "정상 이미지", "normal")
        
        # 오른쪽 - 테스트 이미지
        self.create_image_panel(right_panel, "테스트 이미지", "test")
        
    def create_image_panel(self, parent, title, image_type):
        """이미지 패널 생성 (정상 또는 테스트)"""
        # 제목
        title_label = ctk.CTkLabel(
            parent,
            text=title,
            font=ctk.CTkFont(size=16, weight="bold")
        )
        title_label.pack(pady=5)
        
        # 이미지 표시 영역
        image_label = ctk.CTkLabel(
            parent,
            text="이미지",
            width=500,
            height=350,
            font=ctk.CTkFont(size=16),
            fg_color="gray90"
        )
        image_label.pack(padx=20, pady=10)
        
        # 불러오기 버튼
        load_btn = ctk.CTkButton(
            parent,
            text="📁 이미지 불러오기",
            width=180,
            height=35,
            font=ctk.CTkFont(size=12),
            command=lambda img_type=image_type: self.load_image(img_type)
        )
        load_btn.pack(pady=10)
        
        # 이미지 레이블 저장 (나중에 업데이트하기 위해)
        if image_type == "normal":
            self.normal_image_label = image_label
        else:
            self.test_image_label = image_label
            
    def create_control_area(self, parent):
        """컨트롤 영역 생성"""
        control_frame = ctk.CTkFrame(parent, fg_color="gray85")
        control_frame.pack(fill="x", pady=5)
        
        # 라디오 버튼과 입력 필드들을 포함하는 프레임
        radio_frame = ctk.CTkFrame(control_frame, fg_color="gray85")
        radio_frame.pack(side="left", padx=20, pady=10)
        
        # 각도 지정 제목
        angle_title = ctk.CTkLabel(
            radio_frame,
            text="각도 지정",
            font=ctk.CTkFont(size=12, weight="bold")
        )
        angle_title.pack(anchor="w", pady=5)
        
        # Start, End 값 입력 프레임
        angle_input_frame = ctk.CTkFrame(radio_frame, fg_color="gray85")
        angle_input_frame.pack(anchor="w", padx=30, pady=5)
        
        start_btn = ctk.CTkButton(
            angle_input_frame,
            text="Start 값",
            width=80,
            height=25,
            font=ctk.CTkFont(size=11),
            command=lambda: self.set_value("start")
        )
        start_btn.pack(side="left", padx=2)
        
        self.start_label = ctk.CTkLabel(
            angle_input_frame,
            text="값 표시",
            font=ctk.CTkFont(size=10),
            text_color="gray60"
        )
        self.start_label.pack(side="left", padx=(5, 0))
        
        end_btn = ctk.CTkButton(
            angle_input_frame,
            text="End 값",
            width=80,
            height=25,
            font=ctk.CTkFont(size=11),
            command=lambda: self.set_value("end")
        )
        end_btn.pack(side="left", padx=(10, 2))
        
        self.end_label = ctk.CTkLabel(
            angle_input_frame,
            text="값 표시",
            font=ctk.CTkFont(size=10),
            text_color="gray60"
        )
        self.end_label.pack(side="left", padx=(5, 0))
        
        # 임계값 제목
        threshold_title = ctk.CTkLabel(
            radio_frame,
            text="임계값",
            font=ctk.CTkFont(size=12, weight="bold")
        )
        threshold_title.pack(anchor="w", pady=5)
        
        # 임계값 입력 프레임
        threshold_frame = ctk.CTkFrame(radio_frame, fg_color="gray85")
        threshold_frame.pack(anchor="w", padx=30, pady=5)
        
        self.threshold_entry = ctk.CTkEntry(
            threshold_frame,
            width=100,
            height=25,
            placeholder_text="-"
        )
        self.threshold_entry.pack(side="left")
        self.threshold_entry.bind("<KeyRelease>", lambda e: self.save_temporary_parameters())
        
        # 테스트 실행 버튼
        test_btn = ctk.CTkButton(
            control_frame,
            text="테스트 실행",
            width=100,
            height=40,
            font=ctk.CTkFont(size=14),
            command=self.run_test
        )
        test_btn.pack(side="left", padx=20)
        
    def create_bottom_buttons(self, parent):
        """하단 버튼들 생성"""
        button_frame = ctk.CTkFrame(parent, fg_color="gray85")
        button_frame.pack(fill="x", pady=5)
        
        # 취소 버튼
        cancel_btn = ctk.CTkButton(
            button_frame,
            text="취소",
            width=100,
            height=40,
            font=ctk.CTkFont(size=14, weight="bold"),
            command=self.cancel
        )
        cancel_btn.pack(side="right", padx=(10, 20))
        
        # 확인 버튼
        confirm_btn = ctk.CTkButton(
            button_frame,
            text="확인",
            width=100,
            height=40,
            font=ctk.CTkFont(size=14, weight="bold"),
            command=self.confirm
        )
        confirm_btn.pack(side="right")
        
    def load_image(self, image_type):
        """이미지 불러오기"""
        filetypes = [
            ("이미지 파일", "*.jpg *.jpeg *.png *.bmp *.gif *.tiff"),
            ("모든 파일", "*.*")
        ]
        
        file_path = filedialog.askopenfilename(
            title=f"{'정상' if image_type == 'normal' else '테스트'} 이미지를 선택하세요",
            filetypes=filetypes
        )
        
        if file_path:
            if image_type == "normal":
                self.normal_image_path = file_path
                self.display_image(file_path, self.normal_image_label)
            else:
                self.test_image_path = file_path
                self.display_image(file_path, self.test_image_label)
    
    def auto_load_recent_image(self, image_type, silent=False):
        """최근에 저장된 이미지 자동 불러오기"""
        # 이미 경로가 설정되어 있으면 스킵
        if image_type == "normal" and self.normal_image_path:
            return True
        if image_type == "test" and self.test_image_path:
            return True
        
        try:
            # 저장 디렉토리가 지정되어 있으면 해당 하위 폴더에서 검색
            if self.save_directory and os.path.exists(self.save_directory):
                if image_type == "normal":
                    search_dir = get_function_folder(self.save_directory, "normal_data")
                else:
                    search_dir = get_function_folder(self.save_directory, "test_data")
                
                # 폴더가 없으면 스킵
                if not os.path.exists(search_dir):
                    return False
            else:
                search_dir = os.getcwd()
            
            image_files = []
            
            # 이미지 확장자 목록
            extensions = ['.jpg', '.jpeg', '.png', '.bmp', '.gif', '.tiff']
            
            for root, dirs, files in os.walk(search_dir):
                for file in files:
                    if any(file.lower().endswith(ext) for ext in extensions):
                        file_path = os.path.join(root, file)
                        image_files.append((file_path, os.path.getmtime(file_path)))
            
            if not image_files:
                if not silent:
                    messagebox.showinfo("정보", "저장된 이미지를 찾을 수 없습니다.")
                return False
            
            # 가장 최근에 수정된 파일 선택
                
            image_files.sort(key=lambda x: x[1], reverse=True)
            recent_image_path = image_files[0][0]
            
            if image_type == "normal":
                self.normal_image_path = recent_image_path
                self.display_image(recent_image_path, self.normal_image_label)
                print(f"DEBUG: 정상 이미지 경로 = {self.normal_image_path}")
            else:
                self.test_image_path = recent_image_path
                self.display_image(recent_image_path, self.test_image_label)
                print(f"DEBUG: 테스트 이미지 경로 = {self.test_image_path}")
                
            if not silent:
                messagebox.showinfo("로드 완료", f"이미지가 로드되었습니다:\n{os.path.basename(recent_image_path)}")
            
            return True
            
        except Exception as e:
            if not silent:
                messagebox.showerror("오류", f"이미지 자동 로드 중 오류가 발생했습니다:\n{e}")
            return False
    
    def auto_load_on_init(self):
        """창 열릴 때 자동으로 이미지 불러오기 (사용 안 함, 이미 생성자에서 처리)"""
        pass
                
    def display_image(self, image_path, label):
        """이미지 표시"""
        try:
            # EXIF orientation 처리하여 이미지 로드
            image = pil_load_with_exif(image_path)
            if image is None:
                messagebox.showerror("오류", "이미지를 로드할 수 없습니다.")
                return
            
            # 이미지 크기 조정
            display_size = (480, 340)
            image.thumbnail(display_size, Image.Resampling.LANCZOS)
            
            # PhotoImage로 변환
            photo = ImageTk.PhotoImage(image)
            
            # 이미지 표시
            label.configure(image=photo, text="")
            label.image = photo
            
        except Exception as e:
            messagebox.showerror("오류", f"이미지 로드 중 오류가 발생했습니다:\n{e}")
            
            
    def set_value(self, value_type):
        """Start/End 값 설정"""
        if value_type == "start":
            prompt = "Start 값을 입력하세요:"
            current_label = self.start_label
        else:
            prompt = "End 값을 입력하세요:"
            current_label = self.end_label
        
        # 다이얼로그를 맨 앞으로 가져오기
        self.lift()
        self.focus_force()
        
        value = simpledialog.askstring("값 입력", prompt, parent=self)
        
        if value:
            try:
                angle = float(value)
                if value_type == "start":
                    self.start_label.configure(text=f"{angle}°")
                    self.angle_start = angle
                else:
                    self.end_label.configure(text=f"{angle}°")
                    self.angle_end = angle
                    
                # 파라미터 임시 저장
                self.save_temporary_parameters()
            except ValueError:
                messagebox.showerror("오류", "숫자만 입력해주세요.")
    
    def save_temporary_parameters(self):
        """파라미터 임시 저장"""
        # 임계값도 저장
        threshold = self.threshold_entry.get()
        if threshold and threshold != "-":
            try:
                self.threshold_value = float(threshold)
            except ValueError:
                self.threshold_value = None
                
    def run_test(self):
        """테스트 실행"""
        if not self.normal_image_path or not self.test_image_path:
            return
        
        if self.angle_start is None or self.angle_end is None or self.threshold_value is None:
            return
        
        # 이미지 회전 측정 및 보정
        try:
            # 디버깅 출력
            print(f"DEBUG: normal_image_path = {self.normal_image_path}")
            print(f"DEBUG: test_image_path = {self.test_image_path}")
            print(f"DEBUG: 파일 존재? normal = {os.path.exists(self.normal_image_path)}, test = {os.path.exists(self.test_image_path)}")
            
            # 이미지 로드 (한국어 경로 지원)
            normal_img = cv2_imread_unicode(self.normal_image_path, cv2.IMREAD_GRAYSCALE)
            test_img = cv2_imread_unicode(self.test_image_path, cv2.IMREAD_GRAYSCALE)
            
            print(f"DEBUG: normal_img shape = {normal_img.shape if normal_img is not None else None}")
            print(f"DEBUG: test_img shape = {test_img.shape if test_img is not None else None}")
            
            if normal_img is None or test_img is None:
                messagebox.showerror("오류", "이미지를 불러올 수 없습니다.")
                return
            
            # 회전 차이 측정
            rotation_angle = self.measure_rotation(normal_img, test_img)
            
            # 허용 범위 체크
            if self.angle_start <= rotation_angle <= self.angle_end:
                # 보정 불필요, 원본 사용
                self.corrected_test_image = test_img
                self.is_corrected = False
            else:
                # 회전 보정 적용
                self.corrected_test_image = self.apply_rotation_correction(test_img, rotation_angle)
                self.is_corrected = True
            
            # 보정된 이미지 표시
            self.display_corrected_image()
            
        except Exception as e:
            messagebox.showerror("오류", f"테스트 실행 중 오류가 발생했습니다:\n{e}")
    
    def measure_rotation(self, template_img, test_img):
        """두 이미지 간 회전 차이 측정"""
        # ORB 특징점 검출
        orb = cv2.ORB_create()
        kp1, des1 = orb.detectAndCompute(template_img, None)
        kp2, des2 = orb.detectAndCompute(test_img, None)
        
        if des1 is None or des2 is None:
            return 0.0
        
        # 매칭
        bf = cv2.BFMatcher(cv2.NORM_HAMMING, crossCheck=False)
        matches = bf.knnMatch(des1, des2, k=2)
        
        # 좋은 매칭만 선택
        good_matches = []
        for match_pair in matches:
            if len(match_pair) == 2:
                m, n = match_pair
                if m.distance < 0.7 * n.distance:
                    good_matches.append(m)
        
        if len(good_matches) < 4:
            return 0.0
        
        # 특징점 좌표 추출
        pts1 = np.float32([kp1[m.queryIdx].pt for m in good_matches])
        pts2 = np.float32([kp2[m.trainIdx].pt for m in good_matches])
        
        # 호모그래피 계산
        M, _ = cv2.findHomography(pts1, pts2, cv2.RANSAC, 5.0)
        
        if M is None:
            return 0.0
        
        # 회전 각도 추출
        angle = np.arctan2(M[1, 0], M[0, 0]) * 180 / np.pi
        return angle
    
    def apply_rotation_correction(self, img, angle):
        """회전 보정 적용"""
        # 중심 기준으로 회전
        (h, w) = img.shape
        center = (w // 2, h // 2)
        M = cv2.getRotationMatrix2D(center, angle, 1.0)
        rotated = cv2.warpAffine(img, M, (w, h))
        return rotated
    
    def display_corrected_image(self):
        """보정된 이미지 표시"""
        if self.corrected_test_image is None:
            return
        
        # OpenCV 이미지를 PIL 이미지로 변환
        img_rgb = cv2.cvtColor(self.corrected_test_image, cv2.COLOR_GRAY2RGB)
        img_pil = Image.fromarray(img_rgb)
        
        # 크기 조정
        display_size = (480, 340)
        img_pil.thumbnail(display_size, Image.Resampling.LANCZOS)
        
        # 표시
        photo = ImageTk.PhotoImage(img_pil)
        self.test_image_label.configure(image=photo, text="")
        self.test_image_label.image = photo
            
    def confirm(self):
        """확인 - 설정 저장 (임시 저장)"""
        if self.angle_start is None or self.angle_end is None or self.threshold_value is None:
            messagebox.showwarning("경고", "모든 파라미터를 설정해주세요.")
            return
        
        # 설정을 임시로 저장 (나중에 최종 확인 시 저장)
        # 창만 닫기
        self.grab_release()
        self.destroy()
        
    def cancel(self):
        """취소"""
        self.grab_release()
        self.destroy()

if __name__ == "__main__":
    root = ctk.CTk()
    root.withdraw()
    position_window = PositionCorrectionWindow(root)
    root.mainloop()

