import customtkinter as ctk
import tkinter as tk
from tkinter import filedialog, messagebox, simpledialog
from PIL import Image, ImageTk
import os
import json
import cv2
import numpy as np
from folder_structure import get_function_folder
from korean_path_utils import cv2_imread_unicode, pil_load_with_exif
from production_detail_window import ProductionDetailWindow

ctk.set_appearance_mode("light")
ctk.set_default_color_theme("blue")

class BrightnessInspectionWindow(ctk.CTkToplevel):
	def __init__(self, parent, callback=None, save_directory=None, normal_image_path=None, existing_roi_list=None, existing_settings=None):
		super().__init__(parent)
		
		self.title("명암 검사")
		self.geometry("1400x900")
		self.resizable(False, False)
		self.configure(fg_color="gray85")
		
		self.parent = parent
		self.callback = callback
		self.save_directory = save_directory
		self.normal_image_path = normal_image_path
		self.roi_list = existing_roi_list if existing_roi_list else []
		self.settings = existing_settings if existing_settings else {}
		self.current_roi = None
		
		self.original_image = None
		self.display_image = None
		self.canvas_image_ref = None
		
		self.drawing = False
		self.start_x = 0
		self.start_y = 0
		self.roi_adding_mode = False
		
		self.create_widgets()
		
		if self.normal_image_path and os.path.exists(self.normal_image_path):
			self.load_normal_image()
		
		if self.roi_list:
			self.update_roi_preview()
	
	def create_widgets(self):
		main_frame = ctk.CTkFrame(self, fg_color="gray85")
		main_frame.pack(fill="both", expand=True, padx=10, pady=(10, 5))
		
		image_frame = ctk.CTkFrame(main_frame, fg_color="gray85")
		image_frame.pack(fill="both", expand=True, pady=(0, 5))
		
		self.create_left_image_panel(image_frame)
		self.create_right_control_panel(image_frame)
		
		self.create_roi_mode_button(main_frame)
		self.create_bottom_controls(main_frame)
		self.create_bottom_buttons(main_frame)
	
	def create_left_image_panel(self, parent):
		left_frame = ctk.CTkFrame(parent, fg_color="gray85")
		left_frame.pack(side="left", fill="both", expand=True, padx=(0, 5))
		
		title_label = ctk.CTkLabel(left_frame, text="정상 이미지", font=ctk.CTkFont(size=16, weight="bold"))
		title_label.pack(pady=5)
		
		import tkinter as tk
		canvas_frame = ctk.CTkFrame(left_frame, fg_color="gray90")
		canvas_frame.pack(pady=5)
		
		self.image_canvas = tk.Canvas(canvas_frame, width=800, height=600, bg="gray90", highlightthickness=0)
		self.image_canvas.pack()
		self.image_canvas.bind("<Button-1>", self.on_canvas_click)
		self.image_canvas.bind("<B1-Motion>", self.on_canvas_drag)
		self.image_canvas.bind("<ButtonRelease-1>", self.on_canvas_release)
		
		load_btn = ctk.CTkButton(left_frame, text="📁 이미지 불러오기", width=200, height=35, font=ctk.CTkFont(size=12), command=self.select_normal_image)
		load_btn.pack(pady=5)
	
	def create_right_control_panel(self, parent):
		right_frame = ctk.CTkFrame(parent, fg_color="gray85")
		right_frame.pack(side="right", fill="both", expand=True, padx=(5, 0))
		
		preview_label = ctk.CTkLabel(right_frame, text="이미지에서 지정한 영역", font=ctk.CTkFont(size=14, weight="bold"))
		preview_label.pack(pady=(5, 2))
		
		self.roi_preview_label = ctk.CTkLabel(right_frame, text="영역", width=250, height=200, font=ctk.CTkFont(size=14), fg_color="gray90")
		self.roi_preview_label.pack(pady=5)
		
		info_label = ctk.CTkLabel(right_frame, text="ROI 목록에서 각 ROI를 선택하여\n개별 설정을 할 수 있습니다.", font=ctk.CTkFont(size=12), text_color="gray60", justify="center")
		info_label.pack(pady=20)
	
	def create_roi_mode_button(self, parent):
		mode_frame = ctk.CTkFrame(parent, fg_color="gray85")
		mode_frame.pack(fill="x", pady=5)
		
		self.roi_mode_btn = ctk.CTkButton(mode_frame, text="➕ ROI 추가 모드", width=150, height=35, font=ctk.CTkFont(size=12), fg_color="gray60", hover_color="gray50", command=self.toggle_roi_mode)
		self.roi_mode_btn.pack(side="right", padx=20, pady=5)
	
	def create_bottom_controls(self, parent):
		bottom_frame = ctk.CTkFrame(parent, fg_color="gray85")
		bottom_frame.pack(fill="x", pady=5)
		
		left_controls = ctk.CTkFrame(bottom_frame, fg_color="gray85")
		left_controls.pack(side="left", padx=20)
		ctk.CTkButton(left_controls, text="자세히 보기", width=120, height=40, font=ctk.CTkFont(size=14), command=self.open_detail_window).pack(side="left", padx=5)
		
		right_controls = ctk.CTkFrame(bottom_frame, fg_color="gray85")
		right_controls.pack(side="right", padx=20)
		
		ctk.CTkButton(right_controls, text="테스트 실행", width=100, height=40, font=ctk.CTkFont(size=14), command=self.run_test).pack(side="left", padx=5)
		ctk.CTkButton(right_controls, text="ROI 목록", width=100, height=40, font=ctk.CTkFont(size=14), command=self.show_roi_list).pack(side="left", padx=5)
		ctk.CTkButton(right_controls, text="저장", width=100, height=40, font=ctk.CTkFont(size=14), fg_color="orange", hover_color="darkorange", command=self.save_settings).pack(side="left", padx=5)
	
	def create_bottom_buttons(self, parent):
		pass  # 버튼은 이미 create_bottom_controls에서 처리
	
	def open_detail_window(self):
		models_root = self.save_directory
		if not models_root or not os.path.isdir(models_root):
			models_root = filedialog.askdirectory(title="모델 통계 폴더를 선택하세요")
			if not models_root:
				return
		try:
			if hasattr(self, "detail_window") and self.detail_window and self.detail_window.winfo_exists():
				self.detail_window.focus_force()
				return
			self.detail_window = ProductionDetailWindow(self, models_root)
			self.detail_window.lift()
			self.detail_window.focus_force()
		except Exception as exc:
			messagebox.showerror("오류", f"자세히 보기 창을 여는 중 문제가 발생했습니다.\n{exc}")
			self.detail_window = None
	
	def toggle_roi_mode(self):
		self.roi_adding_mode = not self.roi_adding_mode
		if self.roi_adding_mode:
			self.roi_mode_btn.configure(text="❌ ROI 추가 모드 종료", fg_color="red", hover_color="darkred")
		else:
			self.roi_mode_btn.configure(text="➕ ROI 추가 모드", fg_color="gray60", hover_color="gray50")
	
	def select_normal_image(self):
		filetypes = [("이미지 파일", "*.jpg *.jpeg *.png *.bmp *.tiff"), ("모든 파일", "*.*")]
		path = filedialog.askopenfilename(title="정상 이미지를 선택하세요", filetypes=filetypes)
		if path:
			self.normal_image_path = path
			self.load_normal_image()
	
	def load_normal_image(self):
		try:
			# EXIF orientation 처리하여 이미지 로드
			img = pil_load_with_exif(self.normal_image_path)
			if img is None:
				messagebox.showerror("오류", "이미지를 로드할 수 없습니다.")
				return
			self.original_image = img
			view = img.copy()
			view.thumbnail((800, 600), Image.Resampling.LANCZOS)
			self.display_image = view
			photo = ImageTk.PhotoImage(view)
			self.image_canvas.delete("all")
			self.image_canvas.create_image(0, 0, anchor="nw", image=photo)
			self.image_canvas.image = photo
			self.redraw_all_rois()
		except Exception as e:
			messagebox.showerror("오류", f"이미지 로드 실패: {e}")
	
	def on_canvas_click(self, event):
		if not self.roi_adding_mode:
			return
		self.drawing = True
		self.start_x, self.start_y = event.x, event.y
		self.image_canvas.delete("roi_preview")
	
	def on_canvas_drag(self, event):
		if not self.drawing or not self.roi_adding_mode:
			return
		self.image_canvas.delete("roi_preview")
		self.image_canvas.create_rectangle(self.start_x, self.start_y, event.x, event.y, outline="red", width=2, tags="roi_preview")
	
	def on_canvas_release(self, event):
		if not self.drawing or not self.roi_adding_mode:
			return
		self.drawing = False
		x1, y1 = self.start_x, self.start_y
		x2, y2 = event.x, event.y
		if abs(x2 - x1) < 10 or abs(y2 - y1) < 10:
			self.image_canvas.delete("roi_preview")
			return
		
		x, y = min(x1, x2), min(y1, y2)
		w, h = abs(x2 - x1), abs(y2 - y1)
		xo, yo, wo, ho = self.image_to_original(x, y, w, h)
		
		name = simpledialog.askstring("ROI 이름", "ROI 이름을 입력하세요:", initialvalue=f"BROI_{len(self.roi_list)+1}", parent=self)
		if not name:
			self.image_canvas.delete("roi_preview")
			return
		
		new_roi = {
			'id': len(self.roi_list),
			'name': name,
			'x': xo,
			'y': yo,
			'width': wo,
			'height': ho,
			'rgb_min': 0,
			'rgb_max': 60,
			'selected': len(self.roi_list) == 0  # 첫 ROI는 자동 선택
		}
		self.roi_list.append(new_roi)
		self.image_canvas.delete("roi_preview")
		self.redraw_all_rois()
		self.update_roi_preview()
	
	def image_to_original(self, x, y, w, h):
		if not self.original_image or not self.display_image:
			return x, y, w, h
		ow, oh = self.original_image.size
		dw, dh = self.display_image.size
		sx = ow / dw
		sy = oh / dh
		return int(x * sx), int(y * sy), int(w * sx), int(h * sy)
	
	def redraw_all_rois(self):
		self.image_canvas.delete("roi_persistent")
		if not self.original_image or not self.display_image:
			return
		ow, oh = self.original_image.size
		dw, dh = self.display_image.size
		sx = dw / ow
		sy = dh / oh
		for roi in self.roi_list:
			x = int(roi['x'] * sx)
			y = int(roi['y'] * sy)
			w = int(roi['width'] * sx)
			h = int(roi['height'] * sy)
			self.image_canvas.create_rectangle(x, y, x+w, y+h, outline="blue", width=2, tags="roi_persistent")
			self.image_canvas.create_text(x, max(0, y-10), text=roi['name'], fill="blue", anchor="w", tags="roi_persistent")
	
	def update_roi_preview(self):
		selected = next((r for r in self.roi_list if r.get('selected', False)), self.roi_list[0] if self.roi_list else None)
		if selected and self.original_image:
			x, y, w, h = selected['x'], selected['y'], selected['width'], selected['height']
			roi_image = self.original_image.crop((x, y, x+w, y+h))
			roi_image.thumbnail((250, 200), Image.Resampling.LANCZOS)
			photo = ImageTk.PhotoImage(roi_image)
			self.roi_preview_label.configure(image=photo, text="")
			self.roi_preview_label.image = photo
		else:
			self.roi_preview_label.configure(image="", text="영역")
	
	def show_roi_list(self):
		roi_list_window = BrightnessROIListWindow(self, self.roi_list)
		roi_list_window.lift()
		roi_list_window.focus_force()
		self.wait_window(roi_list_window)
		self.update_roi_preview()
	
	def run_test(self):
		if not self.roi_list:
			messagebox.showwarning("경고", "ROI를 먼저 추가해주세요.")
			return
		
		selected_rois = [r for r in self.roi_list if r.get('selected', False)]
		if not selected_rois:
			selected_rois = self.roi_list
		
		test_images = self.load_test_images()
		if not test_images:
			messagebox.showwarning("경고", "테스트 이미지를 찾을 수 없습니다.")
			return
		
		results = []
		for img_path in test_images:
			result_image = self.perform_inspection(img_path, selected_rois)
			if result_image is not None:
				results.append({'image_path': img_path, 'result_image': result_image, 'filename': os.path.basename(img_path)})
		
		if not results:
			messagebox.showwarning("경고", "검사를 실행할 수 없습니다.")
			return
		
		BrightnessTestResultWindow(self, results)
	
	def load_test_images(self):
		if self.save_directory:
			test_data_folder = get_function_folder(self.save_directory, "test_data")
			if os.path.exists(test_data_folder):
				test_images = []
				for file in os.listdir(test_data_folder):
					if file.lower().endswith(('.jpg', '.jpeg', '.png', '.bmp', '.tiff')):
						test_images.append(os.path.join(test_data_folder, file))
				if test_images:
					return test_images
		
		filetypes = [("이미지 파일", "*.jpg *.jpeg *.png *.bmp *.gif *.tiff"), ("모든 파일", "*.*")]
		files = filedialog.askopenfilenames(title="테스트 이미지를 선택하세요", filetypes=filetypes)
		return list(files) if files else []
	
	def perform_inspection(self, test_image_path, rois):
		try:
			img_bgr = cv2_imread_unicode(test_image_path, cv2.IMREAD_COLOR)
			if img_bgr is None:
				return None
			
			result_image = img_bgr.copy()
			
			# 이미지 크기에 따른 동적 폰트 크기 및 박스 두께 계산
			img_height, img_width = img_bgr.shape[:2]
			img_diagonal = np.sqrt(img_width**2 + img_height**2)
			
			# 해상도에 비례한 폰트 크기 계산 (기본 0.6, 최대 3.0)
			base_font_scale = 0.6
			font_scale = base_font_scale * (img_diagonal / 2000.0)  # 2000px 기준
			font_scale = max(0.8, min(3.0, font_scale))  # 최소 0.8, 최대 3.0
			
			# 박스 두께도 동적으로 조정
			box_thickness = max(2, int(3 * (img_diagonal / 2000.0)))
			box_thickness = min(10, box_thickness)  # 최대 10
			
			# 텍스트 두께도 조정
			text_thickness = max(1, int(2 * (img_diagonal / 2000.0)))
			text_thickness = min(5, text_thickness)  # 최대 5
			
			all_ok = True
			for roi in rois:
				x, y, w, h = roi['x'], roi['y'], roi['width'], roi['height']
				if y + h > img_bgr.shape[0] or x + w > img_bgr.shape[1]:
					continue
				
				patch = img_bgr[y:y+h, x:x+w]
				b, g, r = cv2.split(patch)
				
				# 휘도(Luminance) 계산: ITU-R BT.601 표준 가중 평균 사용
				# 인간의 눈이 인지하는 밝기를 더 정확하게 반영
				# 가중치: R=0.299, G=0.587, B=0.114 (초록이 밝기 인지에 가장 큰 영향)
				mean_r = float(np.mean(r))
				mean_g = float(np.mean(g))
				mean_b = float(np.mean(b))
				mean_rgb = 0.299 * mean_r + 0.587 * mean_g + 0.114 * mean_b
				
				rgb_min = roi.get('rgb_min', 0)
				rgb_max = roi.get('rgb_max', 60)
				
				is_ok = rgb_min <= mean_rgb <= rgb_max
				if not is_ok:
					all_ok = False
				
				color = (0, 255, 0) if is_ok else (0, 0, 255)
				cv2.rectangle(result_image, (x, y), (x + w, y + h), color, box_thickness)
				
				text = f"{roi['name']}: {'OK' if is_ok else 'NG'} (RGB={mean_rgb:.0f})"
				text_y = y - 10 if y > 20 else y + 30
				
				# 텍스트 배경 박스 추가 (가독성 향상)
				(text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, text_thickness)
				cv2.rectangle(result_image, 
							 (x - 2, text_y - text_height - 2), 
							 (x + text_width + 2, text_y + baseline + 2), 
							 (0, 0, 0), -1)  # 검은색 배경
				
				cv2.putText(result_image, text, (x, text_y), cv2.FONT_HERSHEY_SIMPLEX, font_scale, color, text_thickness)
			
			# 최종 결과 표시 (더 크게)
			final_font_scale = font_scale * 2.0
			final_font_scale = min(5.0, final_font_scale)  # 최대 5.0
			final_thickness = max(2, int(text_thickness * 1.5))
			final_text = f"Final Result: {'OK' if all_ok else 'NG'}"
			cv2.putText(result_image, final_text, (20, 40), cv2.FONT_HERSHEY_SIMPLEX, final_font_scale, (255, 0, 0), final_thickness)
			
			return result_image
		except Exception as e:
			print(f"검사 실행 오류: {e}")
			return None
	
	def save_settings(self):
		if not self.save_directory:
			messagebox.showwarning("경고", "저장 경로를 찾을 수 없습니다.")
			return
		try:
			config_dir = get_function_folder(self.save_directory, "brightness_inspection")
			os.makedirs(config_dir, exist_ok=True)
			# ROI 설정 저장
			roi_path = os.path.join(config_dir, "roi_settings.json")
			with open(roi_path, 'w', encoding='utf-8') as f:
				json.dump(self.roi_list, f, indent=2, ensure_ascii=False)
			# 명암 검사 설정 저장
			settings_path = os.path.join(config_dir, "settings.json")
			with open(settings_path, 'w', encoding='utf-8') as f:
				json.dump(self.settings, f, indent=2, ensure_ascii=False)
			messagebox.showinfo("저장 완료", f"설정이 저장되었습니다.\n{config_dir}")
			self.grab_release()
			self.destroy()
		except Exception as e:
			messagebox.showerror("오류", f"저장 실패: {e}")
	
	def cancel(self):
		self.grab_release()
		self.destroy()



class BrightnessROIListWindow(ctk.CTkToplevel):
	def __init__(self, parent, roi_list):
		super().__init__(parent)
		self.title("명암 ROI 목록")
		self.geometry("700x600")
		self.resizable(False, False)
		self.configure(fg_color="gray85")
		self.parent = parent
		self.roi_list = roi_list
		
		self.lift()
		self.focus_force()
		self.grab_set()
		
		self.create_widgets()
	
	def create_widgets(self):
		main_frame = ctk.CTkFrame(self, fg_color="gray85")
		main_frame.pack(fill="both", expand=True, padx=10, pady=10)
		
		list_frame = ctk.CTkScrollableFrame(main_frame, height=500)
		list_frame.pack(fill="both", expand=True)
		
		for roi in self.roi_list:
			self.create_roi_item(list_frame, roi)
		
		btn_frame = ctk.CTkFrame(main_frame, fg_color="gray85")
		btn_frame.pack(fill="x", pady=5)
		ctk.CTkButton(btn_frame, text="닫기", width=100, command=self.destroy).pack()
	
	def create_roi_item(self, parent, roi):
		item_frame = ctk.CTkFrame(parent, fg_color="white", height=120)
		item_frame.pack(fill="x", pady=5)
		
		top = ctk.CTkFrame(item_frame, fg_color="white")
		top.pack(fill="x", padx=10, pady=5)
		
		checkbox = ctk.CTkCheckBox(top, text=roi['name'])
		checkbox.pack(side="left")
		if roi.get('selected', False):
			checkbox.select()
		checkbox.configure(command=lambda: self.toggle_selection(roi, checkbox))
		
		ctk.CTkButton(top, text="삭제", width=60, fg_color="red", hover_color="darkred", command=lambda r=roi: self.delete_roi(r)).pack(side="right")
		
		bottom = ctk.CTkFrame(item_frame, fg_color="white")
		bottom.pack(fill="x", padx=20, pady=5)
		
		ctk.CTkLabel(bottom, text="RGB 범위:").pack(side="left", padx=5)
		rgb_min = ctk.CTkEntry(bottom, width=80)
		rgb_min.insert(0, str(roi.get('rgb_min', 0)))
		rgb_min.bind('<KeyRelease>', lambda e, r=roi, entry=rgb_min: self.update_rgb_min(r, entry.get()))
		rgb_min.pack(side="left", padx=5)
		
		ctk.CTkLabel(bottom, text="~").pack(side="left", padx=5)
		rgb_max = ctk.CTkEntry(bottom, width=80)
		rgb_max.insert(0, str(roi.get('rgb_max', 60)))
		rgb_max.bind('<KeyRelease>', lambda e, r=roi, entry=rgb_max: self.update_rgb_max(r, entry.get()))
		rgb_max.pack(side="left", padx=5)
	
	def toggle_selection(self, roi, checkbox):
		roi['selected'] = checkbox.get()
		# 부모 창의 미리보기 업데이트
		if hasattr(self, 'parent') and hasattr(self.parent, 'update_roi_preview'):
			self.parent.update_roi_preview()
	
	def update_rgb_min(self, roi, value):
		try:
			roi['rgb_min'] = float(value)
		except:
			pass
	
	def update_rgb_max(self, roi, value):
		try:
			roi['rgb_max'] = float(value)
		except:
			pass
	
	def delete_roi(self, roi):
		if messagebox.askyesno("삭제 확인", f"'{roi['name']}'을 삭제하시겠습니까?"):
			self.roi_list.remove(roi)
			self.destroy()
			self.create_widgets()


class BrightnessTestResultWindow(ctk.CTkToplevel):
	def __init__(self, parent, results):
		super().__init__(parent)
		self.title("명암 검사 결과")
		self.geometry("900x700")
		self.resizable(False, False)
		self.configure(fg_color="gray85")
		self.parent = parent
		self.results = results
		self.current_index = 0
		
		self.lift()
		self.focus_force()
		self.grab_set()
		
		self.create_widgets()
		self.show_current_result()
	
	def create_widgets(self):
		main_frame = ctk.CTkFrame(self, fg_color="gray85")
		main_frame.pack(fill="both", expand=True, padx=10, pady=10)
		
		title_label = ctk.CTkLabel(main_frame, text="명암 검사 결과", font=ctk.CTkFont(size=20, weight="bold"))
		title_label.pack(pady=10)
		
		image_frame = ctk.CTkFrame(main_frame, fg_color="white")
		image_frame.pack(fill="both", expand=True, pady=10, padx=10)
		
		self.result_image_label = ctk.CTkLabel(image_frame, text="이미지 로딩 중...", width=800, height=500)
		self.result_image_label.pack(expand=True, padx=10, pady=10)
		
		self.info_label = ctk.CTkLabel(main_frame, text="", font=ctk.CTkFont(size=14), text_color="gray60")
		self.info_label.pack(pady=5)
		
		nav_frame = ctk.CTkFrame(main_frame, fg_color="gray85")
		nav_frame.pack(fill="x", pady=10, padx=10)
		
		prev_btn = ctk.CTkButton(nav_frame, text="← 이전", width=120, height=40, font=ctk.CTkFont(size=14), command=self.show_previous)
		prev_btn.pack(side="left", padx=10)
		
		self.index_label = ctk.CTkLabel(nav_frame, text="", font=ctk.CTkFont(size=14, weight="bold"))
		self.index_label.pack(side="left", expand=True)
		
		next_btn = ctk.CTkButton(nav_frame, text="다음 →", width=120, height=40, font=ctk.CTkFont(size=14), command=self.show_next)
		next_btn.pack(side="right", padx=10)
		
		close_btn = ctk.CTkButton(main_frame, text="닫기", width=100, height=35, font=ctk.CTkFont(size=14), command=self.destroy)
		close_btn.pack(pady=10)
	
	def show_current_result(self):
		if not self.results or self.current_index < 0 or self.current_index >= len(self.results):
			return
		
		result = self.results[self.current_index]
		
		try:
			result_rgb = cv2.cvtColor(result['result_image'], cv2.COLOR_BGR2RGB)
			pil_image = Image.fromarray(result_rgb)
			pil_image.thumbnail((800, 500), Image.Resampling.LANCZOS)
			photo = ImageTk.PhotoImage(pil_image)
			self.result_image_label.configure(image=photo, text="")
			self.result_image_label.image = photo
		except Exception as e:
			print(f"이미지 표시 오류: {e}")
			self.result_image_label.configure(text="이미지 로드 실패")
		
		self.info_label.configure(text=f"파일명: {result['filename']}")
		self.index_label.configure(text=f"{self.current_index + 1} / {len(self.results)}")
	
	def show_previous(self):
		if self.current_index > 0:
			self.current_index -= 1
			self.show_current_result()
	
	def show_next(self):
		if self.current_index < len(self.results) - 1:
			self.current_index += 1
			self.show_current_result()


if __name__ == "__main__":
	root = ctk.CTk()
	root.withdraw()
	win = BrightnessInspectionWindow(root)
	root.mainloop()
