import customtkinter as ctk
from tkinter import filedialog, messagebox
from PIL import Image, ImageTk
import os
from folder_structure import get_function_folder
from korean_path_utils import pil_load_with_exif

# 테마 설정
ctk.set_appearance_mode("light")
ctk.set_default_color_theme("blue")

class ImageProcessingWindow(ctk.CTkToplevel):
    def __init__(self, parent, callback=None, save_directory=None, return_data=False, existing_image_paths=None):
        super().__init__(parent)
        
        # 윈도우 설정
        self.title("이미지 처리")
        self.geometry("1000x700")
        self.resizable(False, False)
        
        # 배경색 통일
        self.configure(fg_color="gray85")
        
        # 부모 윈도우 참조
        self.parent = parent
        self.callback = callback
        
        # 저장 디렉토리 설정 (없으면 None)
        self.save_directory = save_directory
        
        # 데이터 반환 모드 (저장하지 않고 데이터만 전달)
        self.return_data = return_data
        
        # 이미지 관련 변수
        self.current_images = existing_image_paths if existing_image_paths else []  # 기존 이미지 경로들로 초기화
        self.current_image_index = 0
        self.current_image = None
        self.selected_images = []  # 최종 선택된 이미지 경로들
        
        self.create_widgets()
        
        # 기존 이미지가 있으면 자동으로 로드
        if self.current_images:
            self.display_current_image()
            self.update_image_list()
        
    def create_widgets(self):
        # 메인 프레임
        main_frame = ctk.CTkFrame(self, fg_color="gray85")
        main_frame.pack(fill="both", expand=True, padx=10, pady=10)
        
        # 상단 헤더
        self.create_header(main_frame)
        
        # 메인 콘텐츠 영역
        content_frame = ctk.CTkFrame(main_frame, fg_color="gray85")
        content_frame.pack(fill="both", expand=True, pady=10)
        
        # 왼쪽 패널 (이미지 표시)
        self.create_left_panel(content_frame)
        
        # 오른쪽 패널 (컨트롤)
        self.create_right_panel(content_frame)
        
        # 하단 버튼들
        self.create_bottom_buttons(main_frame)
        
    def create_header(self, parent):
        """상단 헤더 생성"""
        header_frame = ctk.CTkFrame(parent, fg_color="gray85")
        header_frame.pack(fill="x", pady=(0, 10))
        
        # 제목
        title_label = ctk.CTkLabel(
            header_frame,
            text="테스트 영상 취득",
            font=ctk.CTkFont(size=20, weight="bold")
        )
        title_label.pack(pady=10)
        
    def create_left_panel(self, parent):
        """왼쪽 패널 (이미지 표시) 생성"""
        left_frame = ctk.CTkFrame(parent, fg_color="gray85")
        left_frame.pack(side="left", fill="both", expand=True, padx=(0, 5))
        
        # 이미지 표시 영역
        image_frame = ctk.CTkFrame(left_frame, fg_color="gray85")
        image_frame.pack(fill="both", expand=True, pady=10)
        
        # 메인 이미지 표시
        self.main_image_label = ctk.CTkLabel(
            image_frame,
            text="이미지",
            width=400,
            height=300,
            font=ctk.CTkFont(size=16),
            fg_color="gray80"
        )
        self.main_image_label.pack(pady=20)
        
        # 이미지 정보
        info_frame = ctk.CTkFrame(left_frame, fg_color="gray85")
        info_frame.pack(fill="x", pady=5)
        
        self.resolution_label = ctk.CTkLabel(
            info_frame,
            text="해상도 : -",
            font=ctk.CTkFont(size=12)
        )
        self.resolution_label.pack(pady=2)
        
        self.filename_label = ctk.CTkLabel(
            info_frame,
            text="파일명 : -",
            font=ctk.CTkFont(size=12)
        )
        self.filename_label.pack(pady=2)
        
        # 이미지 네비게이션 (가로로 짧게, 왼쪽에 붙여서)
        nav_frame = ctk.CTkFrame(left_frame, fg_color="gray85")
        nav_frame.pack(fill="x", pady=5)
        
        prev_btn = ctk.CTkButton(
            nav_frame,
            text="←",
            width=20,
            height=25,
            font=ctk.CTkFont(size=12),
            command=self.prev_image
        )
        prev_btn.pack(side="left", padx=5)
        
        next_btn = ctk.CTkButton(
            nav_frame,
            text="→",
            width=20,
            height=25,
            font=ctk.CTkFont(size=12),
            command=self.next_image
        )
        next_btn.pack(side="left", padx=(5, 0))
        
    def create_right_panel(self, parent):
        """오른쪽 패널 (컨트롤) 생성"""
        right_frame = ctk.CTkFrame(parent, fg_color="gray85")
        right_frame.pack(side="right", fill="both", expand=True, padx=(5, 0))
        
        # 상단 액션 버튼들 (심플하게)
        action_frame = ctk.CTkFrame(right_frame, fg_color="gray85")
        action_frame.pack(fill="x", pady=(10, 5))
        
        # 촬영 버튼 (파란색, 활성화)
        capture_btn = ctk.CTkButton(
            action_frame,
            text="📷 촬영",
            width=100,
            height=40,
            font=ctk.CTkFont(size=14),
            command=self.capture_image
        )
        capture_btn.pack(side="left", padx=(0, 10))
        
        # 불러오기 버튼 (회색)
        load_btn = ctk.CTkButton(
            action_frame,
            text="📁 불러오기",
            width=100,
            height=40,
            font=ctk.CTkFont(size=14),
            fg_color="gray60",
            hover_color="gray50",
            command=self.load_images
        )
        load_btn.pack(side="left", padx=(10, 0))
        
        # 이미지 리스트 영역
        list_frame = ctk.CTkFrame(right_frame, fg_color="white")
        list_frame.pack(fill="both", expand=True, pady=10)
        
        list_title = ctk.CTkLabel(
            list_frame,
            text="이미지 리스트",
            font=ctk.CTkFont(size=14, weight="bold")
        )
        list_title.pack(pady=10)
        
        self.image_list_frame = ctk.CTkScrollableFrame(list_frame, height=200, fg_color="white")
        self.image_list_frame.pack(fill="both", expand=True, padx=10, pady=10)
        
        # 이미지 조정 옵션들
        options_frame = ctk.CTkFrame(right_frame, fg_color="gray85")
        options_frame.pack(fill="x", pady=10)
        
        options_title = ctk.CTkLabel(
            options_frame,
            text="이미지 조정",
            font=ctk.CTkFont(size=14, weight="bold")
        )
        options_title.pack(pady=5)
        
        # 라디오 버튼들을 세로로 정렬
        radio_frame = ctk.CTkFrame(options_frame, fg_color="gray85")
        radio_frame.pack(fill="x", padx=10, pady=5)
        
        self.color_option = ctk.CTkRadioButton(
            radio_frame,
            text="컬러",
            value="color"
        )
        self.color_option.pack(pady=2, anchor="w")
        
        self.bw_option = ctk.CTkRadioButton(
            radio_frame,
            text="흑백",
            value="bw"
        )
        self.bw_option.pack(pady=2, anchor="w")
        
        self.crop_option = ctk.CTkRadioButton(
            radio_frame,
            text="이미지 자르기",
            value="crop"
        )
        self.crop_option.pack(pady=2, anchor="w")
        
        self.correction_option = ctk.CTkRadioButton(
            radio_frame,
            text="각도 보정 등 이미지 보정",
            value="correction"
        )
        self.correction_option.pack(pady=2, anchor="w")
        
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
        confirm_btn = ctk.CTkButton(
            button_frame,
            text="확인",
            width=100,
            height=40,
            font=ctk.CTkFont(size=14, weight="bold"),
            command=self.confirm
        )
        confirm_btn.pack(side="right")
        
        
    def load_images(self):
        """이미지 불러오기"""
        filetypes = [
            ("이미지 파일", "*.jpg *.jpeg *.png *.bmp *.gif *.tiff"),
            ("모든 파일", "*.*")
        ]
        
        file_paths = filedialog.askopenfilenames(
            title="이미지 파일들을 선택하세요",
            filetypes=filetypes
        )
        
        if file_paths:
            self.current_images = list(file_paths)
            self.current_image_index = 0
            self.display_current_image()
            self.update_image_list()
            messagebox.showinfo("이미지 로드", f"{len(file_paths)}개의 이미지가 로드되었습니다.")
            
    def display_current_image(self):
        """현재 이미지 표시"""
        if not self.current_images:
            return
            
        try:
            image_path = self.current_images[self.current_image_index]
            # EXIF orientation 처리하여 이미지 로드
            image = pil_load_with_exif(image_path)
            if image is None:
                messagebox.showerror("오류", "이미지를 로드할 수 없습니다.")
                return
            
            # 이미지 크기 조정
            display_size = (500, 400)
            image.thumbnail(display_size, Image.Resampling.LANCZOS)
            
            # PhotoImage로 변환
            photo = ImageTk.PhotoImage(image)
            
            # 메인 이미지에 표시
            self.main_image_label.configure(image=photo, text="")
            self.main_image_label.image = photo
            
            # 이미지 정보 업데이트
            original_image = pil_load_with_exif(image_path)
            if original_image:
                self.resolution_label.configure(text=f"해상도 : {original_image.width} x {original_image.height}")
            self.filename_label.configure(text=f"파일명 : {os.path.basename(image_path)}")
            
        except Exception as e:
            messagebox.showerror("오류", f"이미지 로드 중 오류가 발생했습니다:\n{e}")
            
    def update_image_list(self):
        """이미지 리스트 업데이트"""
        # 기존 리스트 제거
        for widget in self.image_list_frame.winfo_children():
            widget.destroy()
            
        if not self.current_images:
            return
            
        # 이미지 리스트 표시
        for i, image_path in enumerate(self.current_images):
            filename = os.path.basename(image_path)
            btn = ctk.CTkButton(
                self.image_list_frame,
                text=filename,
                width=200,
                height=30,
                font=ctk.CTkFont(size=10),
                command=lambda idx=i: self.select_image(idx)
            )
            btn.pack(pady=2, fill="x")
            
    def select_image(self, index):
        """이미지 리스트에서 이미지 선택"""
        self.current_image_index = index
        self.display_current_image()
        
    def prev_image(self):
        """이전 이미지"""
        if self.current_images and self.current_image_index > 0:
            self.current_image_index -= 1
            self.display_current_image()
            
    def next_image(self):
        """다음 이미지"""
        if self.current_images and self.current_image_index < len(self.current_images) - 1:
            self.current_image_index += 1
            self.display_current_image()
            
    def capture_image(self):
        """이미지 촬영 (기능 비워둠)"""
        messagebox.showinfo("촬영", "촬영 기능은 나중에 구현됩니다.")
        
    def save_images(self, file_paths, save_dir, base_name):
        """여러 이미지 저장"""
        saved_count = 0
        for i, file_path in enumerate(file_paths):
            try:
                # EXIF orientation 처리하여 이미지 로드
                image = pil_load_with_exif(file_path)
                if image is None:
                    continue
                # 파일명 생성 (순번 추가)
                _, ext = os.path.splitext(file_path)
                if len(file_paths) > 1:
                    save_filename = f"{base_name}_{i+1}{ext}"
                else:
                    save_filename = f"{base_name}{ext}"
                
                save_path = os.path.join(save_dir, save_filename)
                
                # 파일이 이미 존재하면 건너뛰기
                if os.path.exists(save_path):
                    continue
                    
                image.save(save_path)
                saved_count += 1
            except Exception as e:
                print(f"이미지 저장 실패: {file_path} - {e}")
                continue
        
        return saved_count
        
    def confirm(self):
        """확인 - 선택된 이미지 경로 반환"""
        if not self.current_images:
            messagebox.showwarning("경고", "이미지를 선택해주세요.")
            return
        
        # 선택된 이미지 경로들 저장
        self.selected_images = self.current_images
        
        # 작업 설정 창으로 돌아가기
        self.grab_release()
        self.destroy()
        
    def cancel(self):
        """취소"""
        self.grab_release()
        self.destroy()

if __name__ == "__main__":
    root = ctk.CTk()
    root.withdraw()
    image_window = ImageProcessingWindow(root)
    root.mainloop()
