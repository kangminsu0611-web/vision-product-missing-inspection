#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
공용 검사 모듈: MissingPartInspector

정상 이미지에서 ROI 템플릿을 저장하고, 검사 이미지에서 동일 위치의 패턴 유사도를 계산해
OK/NG 판정을 내리는 핵심 로직을 제공합니다.

# 백엔드 API 서버: python main.py

"""

from typing import List, Tuple, Dict
import numpy as np
import cv2
import os
import time
from ui import validate_roi_coords, save_result_image
import json


class MissingPartInspector:
    def __init__(self, threshold: float = 0.8, normalize_size: bool = True, target_size: tuple | None = None):
        self.threshold = threshold
        self.normalize_size = normalize_size
        self.target_size = target_size
        self.templates: Dict[int, np.ndarray] = {}
        self.roi_coords: List[Tuple[int, int, int, int]] = []
        self.original_roi_coords: List[Tuple[int, int, int, int]] = []
        self.roi_thresholds: Dict[int, float] = {}  # ROI별 개별 임계값
        self.template_name: str = "default"  # 템플릿 이름

    def _normalize_image(self, img: np.ndarray, target_size: tuple | None) -> tuple[np.ndarray, tuple, tuple]:
        if not self.normalize_size:
            h, w = img.shape[:2]
            return img, (h, w), (1.0, 1.0)

        h, w = img.shape[:2]
        if target_size is None:
            if w > h:
                target_w = min(640, w)
                target_h = int(h * target_w / w)
            else:
                target_h = min(640, h)
                target_w = int(w * target_h / h)
            target_size = (target_w, target_h)

        target_w, target_h = target_size
        scale_w = target_w / w
        scale_h = target_h / h
        scale = min(scale_w, scale_h)

        new_w = int(w * scale)
        new_h = int(h * scale)
        resized = cv2.resize(img, (new_w, new_h))

        if new_w == target_w and new_h == target_h:
            return resized, (h, w), (scale, scale)

        padded = np.zeros((target_h, target_w, img.shape[2]), dtype=img.dtype)
        start_y = (target_h - new_h) // 2
        start_x = (target_w - new_w) // 2
        padded[start_y:start_y + new_h, start_x:start_x + new_w] = resized
        return padded, (h, w), (scale, scale)

    def _denormalize_coords(self, coords: List[Tuple[int, int, int, int]], original_size: tuple, scale: tuple) -> List[Tuple[int, int, int, int]]:
        scale_x, scale_y = scale
        orig_h, orig_w = original_size
        denorm: List[Tuple[int, int, int, int]] = []
        for x, y, w, h in coords:
            dx = int(x / scale_x)
            dy = int(y / scale_y)
            dw = int(w / scale_x)
            dh = int(h / scale_y)
            dx = max(0, min(dx, orig_w - dw))
            dy = max(0, min(dy, orig_h - dh))
            denorm.append((dx, dy, dw, dh))
        return denorm

    def set_rois(self, roi_coords: List[Tuple[int, int, int, int]], image_path: str = None) -> None:
        """
        ROI 좌표를 직접 설정합니다.
        
        Args:
            roi_coords: ROI 좌표 리스트 [(x, y, w, h), ...]
            image_path: 이미지 경로 (좌표 검증용, 선택사항)
        """
        if image_path and os.path.exists(image_path):
            img = cv2.imread(image_path)
            if img is not None:
                # 이미지 크기로 ROI 좌표 검증
                roi_coords = validate_roi_coords(roi_coords, img.shape)
        
        self.original_roi_coords = roi_coords
        
        # 정규화된 좌표도 설정
        if self.normalize_size and image_path and os.path.exists(image_path):
            img = cv2.imread(image_path)
            if img is not None:
                norm_img, original_size, norm_scale = self._normalize_image(img, self.target_size)
                self.roi_coords = self._denormalize_coords(roi_coords, original_size, norm_scale)
        else:
            self.roi_coords = roi_coords

    def set_roi_thresholds(self, roi_thresholds: Dict[int, float]) -> None:
        """
        ROI별 개별 임계값을 설정합니다.
        
        Args:
            roi_thresholds: ROI ID별 임계값 딕셔너리 {1: 0.8, 2: 0.7, ...}
        """
        self.roi_thresholds = roi_thresholds.copy()

    def get_roi_threshold(self, roi_id: int) -> float:
        """
        특정 ROI의 임계값을 반환합니다.
        
        Args:
            roi_id: ROI ID (1부터 시작)
        
        Returns:
            ROI별 임계값 또는 기본 임계값
        """
        return self.roi_thresholds.get(roi_id, self.threshold)

    def save_templates(self, normal_image_path: str, roi_coords: List[Tuple[int, int, int, int]], save_dir: str = "templates", template_name: str = "default") -> None:
        if not os.path.exists(normal_image_path):
            raise FileNotFoundError(f"정상 이미지 파일을 찾을 수 없습니다: {normal_image_path}")

        img = cv2.imread(normal_image_path)
        if img is None:
            raise ValueError(f"정상 이미지를 읽을 수 없습니다: {normal_image_path}")

        if self.normalize_size:
            norm_img, original_size, norm_scale = self._normalize_image(img, self.target_size)
        else:
            norm_img, original_size, norm_scale = img, img.shape[:2], (1.0, 1.0)

        os.makedirs(save_dir, exist_ok=True)

        normalized_roi_coords: List[Tuple[int, int, int, int]] = []
        for i, (x, y, w, h) in enumerate(roi_coords):
            if self.normalize_size:
                nx = int(x * norm_scale[0])
                ny = int(y * norm_scale[1])
                nw = int(w * norm_scale[0])
                nh = int(h * norm_scale[1])
                normalized_roi_coords.append((nx, ny, nw, nh))
                roi = norm_img[ny:ny + nh, nx:nx + nw]
            else:
                roi = img[y:y + h, x:x + w]
                normalized_roi_coords.append((x, y, w, h))

            cv2.imwrite(os.path.join(save_dir, f"template_roi{i + 1}.jpg"), roi)

        # 템플릿별 디렉터리 생성
        template_dir = os.path.join(save_dir, template_name)
        os.makedirs(template_dir, exist_ok=True)
        
        # 정상 이미지 복사
        normal_image_dest = os.path.join(template_dir, "normal_image.jpg")
        cv2.imwrite(normal_image_dest, img)
        
        coords_data = {
            "template_name": template_name,
            "original_coords": roi_coords,
            "normalized_coords": normalized_roi_coords,
            "normalize_size": self.normalize_size,
            "target_size": self.target_size,
            "original_image_size": original_size,
            "normalized_image_size": norm_img.shape[:2],
            "roi_thresholds": self.roi_thresholds,
            "default_threshold": self.threshold,
            "created_at": time.time()
        }
        with open(os.path.join(template_dir, "template_config.json"), "w", encoding="utf-8") as f:
            json.dump(coords_data, f, indent=2, ensure_ascii=False)

        self.roi_coords = normalized_roi_coords

    def load_templates(self, save_dir: str = "templates", template_name: str = "default") -> None:
        """
        템플릿을 로드합니다.
        
        Args:
            save_dir: 템플릿 저장 디렉터리
            template_name: 로드할 템플릿 이름
        """
        template_dir = os.path.join(save_dir, template_name)
        config_path = os.path.join(template_dir, "template_config.json")
        
        if not os.path.exists(config_path):
            raise FileNotFoundError(f"템플릿 설정 파일을 찾을 수 없습니다: {config_path}")

        with open(config_path, "r", encoding="utf-8") as f:
            config_data = json.load(f)

        # 설정 로드
        self.template_name = config_data.get("template_name", template_name)
        self.roi_coords = config_data["normalized_coords"]
        self.original_roi_coords = config_data.get("original_coords", [])
        self.normalize_size = config_data.get("normalize_size", True)
        self.target_size = tuple(config_data.get("target_size")) if config_data.get("target_size") else None
        self.roi_thresholds = config_data.get("roi_thresholds", {})
        self.threshold = config_data.get("default_threshold", 0.8)

        # 템플릿 이미지 로드
        self.templates = {}
        for i in range(len(self.roi_coords)):
            path = os.path.join(template_dir, f"template_roi{i + 1}.jpg")
            if os.path.exists(path):
                self.templates[i + 1] = cv2.imread(path, cv2.IMREAD_GRAYSCALE)

    def list_templates(self, save_dir: str = "templates") -> List[str]:
        """
        사용 가능한 템플릿 목록을 반환합니다.
        
        Args:
            save_dir: 템플릿 저장 디렉터리
        
        Returns:
            템플릿 이름 리스트
        """
        if not os.path.exists(save_dir):
            return []
        
        templates = []
        for item in os.listdir(save_dir):
            template_path = os.path.join(save_dir, item)
            if os.path.isdir(template_path):
                config_path = os.path.join(template_path, "template_config.json")
                if os.path.exists(config_path):
                    templates.append(item)
        
        return sorted(templates)


    @staticmethod
    def _similarity_template_matching(template: np.ndarray, test_roi: np.ndarray) -> float:
        """개선된 템플릿 매칭 유사도 계산"""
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




    @staticmethod
    def _preprocess_image(img: np.ndarray) -> np.ndarray:
        """개선된 이미지 전처리"""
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


    @staticmethod
    def _adaptive_threshold(scores: dict, roi_id: int) -> float:
        """ROI별 적응적 임계값 계산"""
        try:
            # 기본 임계값 (더 관대하게)
            base_threshold = 0.65
            
            # 각 점수별 가중치
            weights = {
                'template': 0.35,
                'hist': 0.25,
                'ssim': 0.2,
                'edge': 0.15,
                'orb': 0.05
            }
            
            # 점수 기반 임계값 조정
            weighted_score = sum(weights.get(key, 0) * value for key, value in scores.items())
            
            # 점수 기반 동적 조정
            if weighted_score > 0.85:
                threshold = base_threshold + 0.1
            elif weighted_score > 0.7:
                threshold = base_threshold + 0.05
            elif weighted_score < 0.3:
                threshold = base_threshold - 0.2
            elif weighted_score < 0.5:
                threshold = base_threshold - 0.1
            else:
                threshold = base_threshold
            
            # ROI별 특별 조정 (더 세밀하게)
            if roi_id in [1, 3, 8, 9]:  # 작은 ROI들 - 더 관대하게
                threshold -= 0.08
            elif roi_id in [6]:  # 큰 ROI - 조금 더 엄격하게
                threshold += 0.03
            elif roi_id in [2, 4, 5, 7, 10, 11]:  # 중간 ROI들
                threshold -= 0.02
            
            # 안전 범위 내에서 제한
            return max(0.45, min(0.85, threshold))
            
        except Exception:
            return 0.65

    def inspect(self, test_image_path: str, display_scale: float = 1.2, save_image_path: str | None = None):
        if not os.path.exists(test_image_path):
            raise FileNotFoundError(f"검사 이미지 파일을 찾을 수 없습니다: {test_image_path}")
        if not self.templates:
            raise ValueError("템플릿이 로드되지 않았습니다. load_templates()를 먼저 호출하세요.")

        # 이미지 로드 (한국어 경로 지원)
        from korean_path_utils import cv2_imread_unicode
        img = cv2_imread_unicode(test_image_path)
        if img is None:
            raise ValueError(f"검사 이미지를 읽을 수 없습니다: {test_image_path}")

        if self.normalize_size:
            norm_img, _, _ = self._normalize_image(img, self.target_size)
            gray = cv2.cvtColor(norm_img, cv2.COLOR_BGR2GRAY)
            vis = norm_img.copy()
        else:
            gray = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY)
            vis = img.copy()
        
        # 이미지 전처리 적용
        gray = self._preprocess_image(gray)

        results: Dict = {
            "image_path": test_image_path,
            "method": "template",
            "threshold": self.threshold,
            "roi_results": [],
            "overall_result": "OK",
        }

        ng_count = 0
        placed_labels: list[tuple[int, int, int, int]] = []  # (x1,y1,x2,y2)

        for i, (x, y, w, h) in enumerate(self.roi_coords):
            roi = gray[y:y + h, x:x + w]
            template = self.templates[i + 1]
            
            # 템플릿도 전처리 적용
            template_processed = self._preprocess_image(template)

            # 템플릿 유사도만 계산 (성능 최적화)
            sim_tm = self._similarity_template_matching(template_processed, roi)
            sim = sim_tm
            
            # ROI별 개별 임계값 사용
            roi_threshold = self.get_roi_threshold(i + 1)
            is_ok = sim >= roi_threshold
            if not is_ok:
                ng_count += 1

            color = (0, 255, 0) if is_ok else (0, 0, 255)
            cv2.rectangle(vis, (x, y), (x + w, y + h), color, 2)

            # 겹침/가독성 개선: ROI 크기에 따른 가변 폰트 크기와 배경 박스 적용 + 충돌 회피 배치
            font = cv2.FONT_HERSHEY_SIMPLEX
            # ROI 크기에 비례한 폰트 배율 (0.35 ~ 0.7)
            font_scale = max(0.35, min(0.7, min(w, h) / 220.0))
            thickness = 1 if font_scale <= 0.55 else 2
            label_text = f"R{i + 1}:{'OK' if is_ok else 'NG'} {sim:.2f}"

            (text_w, text_h), baseline = cv2.getTextSize(label_text, font, font_scale, thickness)

            def clamp(p, lo, hi):
                return max(lo, min(hi, p))

            def intersects(r1, r2):
                (x1,y1,x2,y2),(a1,b1,a2,b2)=r1,r2
                return not (x2 < a1 or a2 < x1 or y2 < b1 or b2 < y1)

            def first_non_overlapping_position() -> tuple[int,int]:
                W, H = vis.shape[1], vis.shape[0]
                margin = 4
                candidates = []
                # 1) inside top-left
                candidates.append((x + margin, y + margin + text_h))
                # 2) above box
                candidates.append((x, y - margin))  # we'll subtract text_h later
                # 3) below box
                candidates.append((x, y + h + margin + text_h))
                # 4) right side
                candidates.append((x + w + margin, y + text_h))
                # 5) left side
                candidates.append((x - text_w - margin, y + text_h))
                # 6) inside bottom-left
                candidates.append((x + margin, y + h - margin))

                for idx, (px, py) in enumerate(candidates):
                    # adjust for variants that used raw y
                    if idx == 1:  # above box: anchor baseline at y - margin
                        py = y - margin
                    # compute top-left of bg box
                    tx = clamp(px, 0, W - text_w - 4)
                    ty = clamp(py, text_h + 4, H - 4)
                    tl = (tx - 2, ty - text_h - 2)
                    br = (tx + text_w + 2, ty + baseline + 2)
                    rect = (tl[0], tl[1], br[0], br[1])
                    if all(not intersects(rect, r) for r in placed_labels):
                        placed_labels.append(rect)
                        return tx, ty
                # fallback: place at clamped top-left
                tx = clamp(x + 2, 0, W - text_w - 4)
                ty = clamp(y + 2 + text_h, text_h + 4, H - 4)
                rect = (tx - 2, ty - text_h - 2, tx + text_w + 2, ty + baseline + 2)
                placed_labels.append(rect)
                return tx, ty

            tx, ty = first_non_overlapping_position()

            # 배경 사각형 (검정)
            bg_tl = (tx - 2, ty - text_h - 2)
            bg_br = (tx + text_w + 2, ty + baseline + 2)
            cv2.rectangle(vis, bg_tl, bg_br, (0, 0, 0), thickness=-1)
            # 텍스트는 흰색으로, 테두리 색상은 박스 색 유지
            cv2.putText(vis, label_text, (tx, ty), font, font_scale, (255, 255, 255), thickness, cv2.LINE_AA)

            results["roi_results"].append({
                "roi_id": i + 1,
                "coordinates": (x, y, w, h),
                "similarity": float(sim),
                "threshold": float(roi_threshold),
                "scores": {"template": float(sim_tm)},
                "is_ok": is_ok,
                "result": "OK" if is_ok else "NG",
            })

        if ng_count > 0:
            results["overall_result"] = "NG"

        if save_image_path:
            save_result_image(vis, save_image_path, display_scale)
        
        return results, vis


