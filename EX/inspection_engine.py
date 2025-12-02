"""
검사 실행 엔진
위치 보정, 템플릿 매칭, 결과 이미지 생성 및 저장
"""
import cv2
import numpy as np
import json
import os
from datetime import datetime
from PIL import Image
from folder_structure import get_function_folder
from korean_path_utils import cv2_imread_unicode, cv2_imwrite_unicode


class InspectionEngine:
    def __init__(self, model_path):
        self.model_path = model_path
        self.normal_image = None
        self.roi_settings = []
        self.position_settings = {}
        # 명암 검사 설정/ROI
        self.brightness_settings = {}
        self.brightness_rois = []

    def load_model_settings(self):
        """모델 설정 로드"""
        try:
            # 위치 보정 설정 로드 (선택적)
            position_path = get_function_folder(self.model_path, "position_correction")
            settings_file = os.path.join(position_path, "settings.json")
            if os.path.exists(settings_file):
                with open(settings_file, 'r', encoding='utf-8') as f:
                    self.position_settings = json.load(f)
                print(f"위치 보정 설정 로드됨: {settings_file}")
            else:
                print(f"위치 보정 설정 파일 없음 (선택적): {settings_file}")
            
            # 패턴 검사 ROI 설정 로드 (필수)
            pattern_path = get_function_folder(self.model_path, "pattern_inspection")
            roi_file = os.path.join(pattern_path, "roi_settings.json")
            if os.path.exists(roi_file):
                with open(roi_file, 'r', encoding='utf-8') as f:
                    self.roi_settings = json.load(f)
                print(f"ROI 설정 로드됨: {roi_file}, ROI 개수: {len(self.roi_settings)}")
            else:
                print(f"ROI 설정 파일 없음: {roi_file}")

            # 명암 검사 설정/ROI 로드(선택)
            bright_dir = get_function_folder(self.model_path, "brightness_inspection")
            b_roi_file = os.path.join(bright_dir, "roi_settings.json")
            b_cfg_file = os.path.join(bright_dir, "settings.json")
            if os.path.exists(b_roi_file):
                with open(b_roi_file, 'r', encoding='utf-8') as f:
                    self.brightness_rois = json.load(f)
                print(f"명암 ROI 설정 로드: {b_roi_file}, ROI 개수: {len(self.brightness_rois)}")
            # 기본 임계
            default_brightness_cfg = {
                "mean_max": 60,
                "dark_th": 20,
                "dark_ratio_min": 0.20,
                "glare_th": 220,
                "glare_ratio_max": 0.02,
                "tint_max": 0.10,
                "use_bg_contrast": True,
                "ratio_max": 0.65,
                "delta_min": 40
            }
            if os.path.exists(b_cfg_file):
                try:
                    with open(b_cfg_file, 'r', encoding='utf-8') as f:
                        self.brightness_settings = {**default_brightness_cfg, **json.load(f)}
                except Exception:
                    self.brightness_settings = default_brightness_cfg
            else:
                self.brightness_settings = default_brightness_cfg
            
            # 정상 이미지 로드 (필수)
            normal_dir = get_function_folder(self.model_path, "normal_data")
            if os.path.exists(normal_dir):
                normal_files = [f for f in os.listdir(normal_dir) if f.lower().endswith(('.jpg', '.jpeg', '.png', '.bmp'))]
                if normal_files:
                    normal_path = os.path.join(normal_dir, normal_files[0])
                    self.normal_image = cv2_imread_unicode(normal_path, cv2.IMREAD_GRAYSCALE)
                    print(f"정상 이미지 로드됨: {normal_path}")
                else:
                    print(f"정상 이미지 없음: {normal_dir}")
            else:
                print(f"정상 이미지 폴더 없음: {normal_dir}")
            
            # 필수 요소 확인 (ROI와 정상 이미지)
            if not self.roi_settings:
                print("경고: ROI 설정이 없습니다.")
            if self.normal_image is None:
                print("경고: 정상 이미지가 없습니다.")
            
            return True
        except Exception as e:
            print(f"모델 설정 로드 오류: {e}")
            import traceback
            traceback.print_exc()
            return False
    
    def apply_position_correction(self, test_image):
        """위치 보정 적용 (선택적)"""
        # 위치 보정 설정이 없으면 보정 없이 원본 이미지 반환
        if not self.position_settings:
            return test_image
        
        if self.normal_image is None or test_image is None:
            return test_image
        
        try:
            # 회전 각도 측정
            rotation_angle = self.measure_rotation(self.normal_image, test_image)
            
            # 설정값 가져오기
            angle_start = self.position_settings.get('angle_start', -5)
            angle_end = self.position_settings.get('angle_end', 5)
            
            # 허용 범위 내면 보정 불필요
            if angle_start <= rotation_angle <= angle_end:
                return test_image
            
            # 보정 적용
            (h, w) = test_image.shape
            center = (w // 2, h // 2)
            M = cv2.getRotationMatrix2D(center, rotation_angle, 1.0)
            corrected = cv2.warpAffine(test_image, M, (w, h))
            return corrected
        except Exception as e:
            print(f"위치 보정 오류: {e}, 원본 이미지 사용")
            return test_image
    
    def measure_rotation(self, template_img, test_img):
        """회전 각도 측정"""
        try:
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
        except Exception as e:
            print(f"회전 측정 오류: {e}")
            return 0.0
    
    def _run_brightness_for_roi(self, image_bgr, roi):
        # ROI 자르기(컬러 필요)
        x, y, w, h = roi['x'], roi['y'], roi['width'], roi['height']
        h_img, w_img = image_bgr.shape[:2]
        if y + h > h_img or x + w > w_img:
            return None
        patch = image_bgr[y:y+h, x:x+w]
        import numpy as np
        
        # RGB 채널 분리
        b, g, r = cv2.split(patch)
        
        # RGB 평균값 계산
        mean_r = float(np.mean(r))
        mean_g = float(np.mean(g))
        mean_b = float(np.mean(b))
        mean_rgb = (mean_r + mean_g + mean_b) / 3.0
        
        # ROI별 RGB 범위 판정
        rgb_min = roi.get('rgb_min', 0)
        rgb_max = roi.get('rgb_max', 60)
        result = 'OK' if (rgb_min <= mean_rgb <= rgb_max) else 'NG'
        
        # 리포트
        metrics = {
            'mean_rgb': mean_rgb,
            'mean_r': mean_r,
            'mean_g': mean_g,
            'mean_b': mean_b
        }
        return {
            'roi': roi,
            'score': max(0.0, 1.0 - (mean_rgb / 255.0)),
            'result': result,
            'metrics': metrics,
            'position': (x, y, w, h)
        }

    def run_inspection(self, test_image_path):
        """검사 실행 (메인 함수)"""
        try:
            # 테스트 이미지 로드 (한국어 경로 지원)
            test_image_gray = cv2_imread_unicode(test_image_path, cv2.IMREAD_GRAYSCALE)
            if test_image_gray is None:
                return None
            # 위치 보정
            corrected_image = self.apply_position_correction(test_image_gray)
            # 컬러도 필요하므로 다시 컬러 로드
            test_image_bgr = cv2_imread_unicode(test_image_path, cv2.IMREAD_COLOR)
            if test_image_bgr is None:
                # 컬러 로드 실패 시 회색을 3채널로
                test_image_bgr = cv2.cvtColor(corrected_image, cv2.COLOR_GRAY2BGR)

            # 템플릿 매칭 검사(패턴)
            roi_results = []
            for roi in self.roi_settings:
                # 체크된 ROI만 검사에 반영 (selected 속성이 True인 경우만)
                # selected 속성이 없으면 기본값 False로 처리 (패턴 검사는 체크 안하면 제외)
                if not roi.get('selected', False):
                    continue
                
                template = self.extract_template(roi)
                if template is None:
                    continue
                x = roi['x']; y = roi['y']; w = roi['width']; h = roi['height']
                if y + h <= corrected_image.shape[0] and x + w <= corrected_image.shape[1]:
                    roi_region = corrected_image[y:y+h, x:x+w]
                else:
                    continue
                score = self._similarity_template_matching(template, roi_region)
                ok_min = roi.get('ok_min', None); ok_max = roi.get('ok_max', None); threshold = roi.get('threshold', None)
                if ok_min is not None or ok_max is not None:
                    lower = ok_min if ok_min is not None else (threshold if threshold is not None else 0.0)
                    upper = ok_max if ok_max is not None else 1.0
                    result = 'OK' if (lower <= score <= upper) else 'NG'
                else:
                    th = threshold if threshold is not None else 0.8
                    result = 'OK' if score >= th else 'NG'
                roi_results.append({'roi': roi, 'score': score, 'result': result, 'position': (x, y, w, h)})

            # 명암 검사 수행(있다면)
            if self.brightness_rois:
                for broi in self.brightness_rois:
                    # 체크된 ROI만 검사에 반영 (selected 속성이 True인 경우만)
                    # selected 속성이 없으면 기본값 False로 처리 (명암 검사는 체크 안하면 제외)
                    if not broi.get('selected', False):
                        continue
                    
                    bres = self._run_brightness_for_roi(test_image_bgr, broi)
                    if bres is not None:
                        roi_results.append(bres)

            # 최종 판정
            final_result = 'OK' if all(r['result'] == 'OK' for r in roi_results) else 'NG'
            # 결과 이미지 생성(원본 gray 기준으로)
            result_image = self.create_result_image(test_image_gray, roi_results, final_result)
            save_path = self.save_result_image(result_image, final_result)
            return {'roi_results': roi_results, 'final_result': final_result, 'result_image': result_image, 'save_path': save_path}
        except Exception as e:
            print(f"검사 실행 오류: {e}")
            return None
    
    def extract_template(self, roi):
        """정상 이미지에서 템플릿 추출"""
        if self.normal_image is None:
            return None
        
        try:
            x = roi['x']
            y = roi['y']
            w = roi['width']
            h = roi['height']
            
            # ROI 영역 추출
            template = self.normal_image[y:y+h, x:x+w]
            return template
        except Exception as e:
            print(f"템플릿 추출 오류: {e}")
            return None
    
    def template_matching(self, image, template, roi):
        """템플릿 매칭 수행 (개선된 버전 - new.py 로직 적용)"""
        try:
            # 이미지 전처리 적용
            processed_image = self._preprocess_image(image)
            processed_template = self._preprocess_image(template)
            
            # 여러 크기로 매칭 시도
            scales = [0.85, 0.9, 0.95, 1.0, 1.05, 1.1, 1.15]
            best_score = 0
            best_pos = None
            
            for scale in scales:
                template_scaled = cv2.resize(processed_template, None, fx=scale, fy=scale)
                if template_scaled.shape[0] > processed_image.shape[0] or template_scaled.shape[1] > processed_image.shape[1]:
                    continue
                
                # 여러 매칭 방법 시도
                methods = [cv2.TM_CCOEFF_NORMED, cv2.TM_CCORR_NORMED, cv2.TM_SQDIFF_NORMED]
                scores = []
                
                for method in methods:
                    result = cv2.matchTemplate(processed_image, template_scaled, method)
                    min_val, max_val, min_loc, max_loc = cv2.minMaxLoc(result)
                    
                    if method == cv2.TM_SQDIFF_NORMED:
                        # SQDIFF는 낮을수록 좋음
                        score = 1.0 - float(min_val)
                    else:
                        score = float(max_val)
                    scores.append(max(0.0, score))
                
                # 평균 점수
                avg_score = float(np.mean(scores))
                
                if avg_score > best_score:
                    best_score = avg_score
                    best_pos = (min_loc[0], min_loc[1], int(roi['width'] * scale), int(roi['height'] * scale))
            
            return best_score, best_pos
        except Exception as e:
            print(f"템플릿 매칭 오류: {e}")
            import traceback
            traceback.print_exc()
            return 0.0, None
    
    def _preprocess_image(self, img):
        """개선된 이미지 전처리 (new.py 로직)"""
        try:
            # 1. 노이즈 제거 (가우시안 블러)
            blurred = cv2.GaussianBlur(img, (3, 3), 0)
            
            # 2. CLAHE (Contrast Limited Adaptive Histogram Equalization) 적용
            clahe = cv2.createCLAHE(clipLimit=3.0, tileGridSize=(8, 8))
            enhanced = clahe.apply(blurred)
            
            # 3. 대비 향상 (적응적)
            mean_val = np.mean(enhanced)
            if mean_val < 100:  # 어두운 이미지
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.3, beta=20)
            elif mean_val > 180:  # 밝은 이미지
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.1, beta=5)
            else:  # 일반적인 이미지
                enhanced = cv2.convertScaleAbs(enhanced, alpha=1.2, beta=10)
            
            # 4. 샤프닝 적용 (엣지 강화)
            kernel = np.array([[-1,-1,-1], [-1,9,-1], [-1,-1,-1]])
            sharpened = cv2.filter2D(enhanced, -1, kernel)
            enhanced = cv2.addWeighted(enhanced, 0.7, sharpened, 0.3, 0)
            
            # 5. 히스토그램 스트레칭
            enhanced = cv2.normalize(enhanced, None, 0, 255, cv2.NORM_MINMAX)
            
            return enhanced
        except Exception:
            return img
    
    def _similarity_template_matching(self, template, test_roi):
        """개선된 템플릿 매칭 유사도 계산 (new.py 로직)"""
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
                    # SQDIFF는 낮을수록 좋음
                    score = 1.0 - float(cv2.minMaxLoc(res)[0])
                else:
                    score = float(cv2.minMaxLoc(res)[1])
                scores.append(max(0.0, score))
            
            # 평균 점수 반환
            return float(np.mean(scores))
            
        except Exception:
            return 0.0
    
    def create_result_image(self, original_image, roi_results, final_result):
        """결과 이미지 생성 (ROI 박스 + 정보 표시)"""
        # 컬러 이미지로 변환
        result_image = cv2.cvtColor(original_image, cv2.COLOR_GRAY2BGR)
        
        # 이미지 크기에 따른 동적 폰트 크기 및 박스 두께 계산
        img_height, img_width = result_image.shape[:2]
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
        
        # 각 ROI별로 박스 그리기 및 정보 표시
        for idx, roi_result in enumerate(roi_results):
            roi = roi_result['roi']
            score = roi_result['score']
            result = roi_result['result']
            position = roi_result['position']
            
            # 색상 설정
            if result == 'OK':
                color = (0, 255, 0)  # 녹색
            else:
                color = (0, 0, 255)  # 빨간색
            
            # 박스 그리기
            if position:
                x, y, w, h = position
                cv2.rectangle(result_image, (x, y), (x + w, y + h), color, box_thickness)
            
            # 명암 검사인지 패턴 검사인지 구분 (metrics 필드 존재 여부로 판단)
            if 'metrics' in roi_result:
                # 명암 검사: RGB 평균값 표시
                mean_rgb = roi_result['metrics'].get('mean_rgb', 0)
                text = f"{roi['name']}: {result} (RGB={mean_rgb:.0f})"
            else:
                # 패턴 검사: 유사도 점수 표시
                text = f"{roi['name']}: {result} ({score:.2f})"
            
            text_x = roi['x']
            text_y = roi['y'] - 10 if roi['y'] > 20 else roi['y'] + 30
            
            # 텍스트 배경 박스 추가 (가독성 향상)
            (text_width, text_height), baseline = cv2.getTextSize(text, cv2.FONT_HERSHEY_SIMPLEX, font_scale, text_thickness)
            cv2.rectangle(result_image, 
                         (text_x - 2, text_y - text_height - 2), 
                         (text_x + text_width + 2, text_y + baseline + 2), 
                         (0, 0, 0), -1)  # 검은색 배경
            
            cv2.putText(result_image, text, (text_x, text_y),
                       cv2.FONT_HERSHEY_SIMPLEX, font_scale, color, text_thickness)
        
        # 최종 결과 표시 (더 크게)
        final_font_scale = font_scale * 2.0
        final_font_scale = min(5.0, final_font_scale)  # 최대 5.0
        final_thickness = max(2, int(text_thickness * 1.5))
        final_text = f"Final Result: {final_result}"
        cv2.putText(result_image, final_text, (20, 40),
                   cv2.FONT_HERSHEY_SIMPLEX, final_font_scale, (255, 0, 0), final_thickness)
        
        return result_image
    
    def save_result_image(self, result_image, final_result):
        """결과 이미지 저장"""
        try:
            # 현재 시간
            now = datetime.now()
            
            # 폴더 경로 생성
            folder_path = self.get_result_folder_path(now, final_result)
            os.makedirs(folder_path, exist_ok=True)
            
            # 파일명
            filename = f"result_{now.strftime('%Y%m%d_%H%M%S')}.png"
            save_path = os.path.join(folder_path, filename)
            
            # 이미지 저장 (한국어 경로 지원)
            cv2_imwrite_unicode(save_path, result_image)
            
            return save_path
        except Exception as e:
            print(f"이미지 저장 오류: {e}")
            return None
    
    def get_result_folder_path(self, now, final_result):
        """결과 폴더 경로 생성 (모델 폴더 안에 result 저장)"""
        year = now.strftime('%Y')
        month = now.strftime('%m')
        day = now.strftime('%d')
        hour = now.strftime('%H')
        
        # 10분 간격 계산
        minute = now.minute
        min_interval = (minute // 10) * 10
        min_folder = f"{min_interval:02d}min"
        
        # 경로 조합 (모델 폴더 + result)
        path = os.path.join(self.model_path, 'result', year, month, day, hour, min_folder, final_result)
        return path


# 테스트용
if __name__ == "__main__":
    import sys
    if len(sys.argv) > 1:
        model_path = sys.argv[1]
        engine = InspectionEngine(model_path)
        engine.load_model_settings()
        print("검사 엔진 준비 완료")
    else:
        print("사용법: python inspection_engine.py <model_path>")

