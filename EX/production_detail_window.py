import os
import json
from datetime import datetime, timedelta
from collections import defaultdict, Counter

import customtkinter as ctk
import tkinter as tk
from tkinter import filedialog, messagebox


class ProductionDetailWindow(ctk.CTkToplevel):
	DATE_FORMAT = "%Y-%m-%d"
	TIME_FORMAT = "%H:%M"

	def __init__(self, parent, models_root=None, initial_model=None, initial_model_path=None):
		super().__init__(parent)
		self.title("생산 상세 보기")
		self.geometry("1200x820")
		self.resizable(False, False)
		self.configure(fg_color="gray90")
		self.lift()
		self.focus_force()
		self.grab_set()

		self.parent = parent
		self.models_root = os.path.abspath(models_root) if models_root else None
		self.initial_model = initial_model
		self.initial_model_path = os.path.abspath(initial_model_path) if initial_model_path else None
		self.model_dirs = {}
		self.entries_cache = {}
		self.aggregate_cache = {}
		self.current_entries = []
		self.filtered_entries = []
		self.current_aggregate_data = {}
		self.range_meta = {"granularity": "all", "start": None, "end": None}

		self._create_variables()
		self._build_ui()
		self.load_models()

	def _create_variables(self):
		self.model_var = ctk.StringVar(value="선택")
		self.start_date_var = ctk.StringVar(value="전체")
		self.end_date_var = ctk.StringVar(value="-")
		self.start_time_var = ctk.StringVar(value="전체")
		self.end_time_var = ctk.StringVar(value="23:00")

	def _build_ui(self):
		main_frame = ctk.CTkFrame(self, fg_color="gray90")
		main_frame.pack(fill="both", expand=True, padx=20, pady=20)

		filter_frame = ctk.CTkFrame(main_frame, fg_color="white", corner_radius=8)
		filter_frame.pack(fill="x", pady=(0, 15))

		ctk.CTkLabel(filter_frame, text="필터", font=ctk.CTkFont(size=18, weight="bold")).grid(row=0, column=0, columnspan=5, padx=20, pady=(15, 10), sticky="w")

		ctk.CTkLabel(filter_frame, text="모델 선택").grid(row=1, column=0, padx=20, pady=10, sticky="w")
		self.model_combo = ctk.CTkComboBox(filter_frame, width=180, variable=self.model_var, values=["선택"], command=self.on_model_change, state="readonly")
		self.model_combo.grid(row=2, column=0, padx=20, pady=(0, 5), sticky="w")
		self.model_browse_btn = ctk.CTkButton(filter_frame, text="모델 폴더 선택", width=180, command=self.browse_models_root)
		self.model_browse_btn.grid(row=3, column=0, padx=20, pady=(0, 15), sticky="w")

		ctk.CTkLabel(filter_frame, text="시작 날짜").grid(row=1, column=1, padx=20, pady=10, sticky="w")
		self.start_date_combo = ctk.CTkComboBox(filter_frame, width=150, variable=self.start_date_var, values=["전체"], command=self.on_start_date_change, state="readonly")
		self.start_date_combo.grid(row=2, column=1, padx=20, pady=(0, 15), sticky="w")

		ctk.CTkLabel(filter_frame, text="시작 시간").grid(row=1, column=2, padx=20, pady=10, sticky="w")
		self.start_time_combo = ctk.CTkComboBox(filter_frame, width=150, variable=self.start_time_var, values=self._hour_values(include_all=True), command=self.on_start_time_change, state="readonly")
		self.start_time_combo.grid(row=2, column=2, padx=20, pady=(0, 15), sticky="w")

		ctk.CTkLabel(filter_frame, text="끝나는 날짜").grid(row=1, column=3, padx=20, pady=10, sticky="w")
		self.end_date_combo = ctk.CTkComboBox(filter_frame, width=150, variable=self.end_date_var, values=["-"], state="disabled", command=self.on_end_date_change)
		self.end_date_combo.grid(row=2, column=3, padx=20, pady=(0, 15), sticky="w")

		ctk.CTkLabel(filter_frame, text="끝나는 시간").grid(row=1, column=4, padx=20, pady=10, sticky="w")
		self.end_time_combo = ctk.CTkComboBox(filter_frame, width=150, variable=self.end_time_var, values=self._hour_values(), state="disabled", command=self.on_end_time_change)
		self.end_time_combo.grid(row=2, column=4, padx=20, pady=(0, 15), sticky="w")

		self.apply_button = ctk.CTkButton(filter_frame, text="적용", width=120, command=self.apply_filters)
		self.apply_button.grid(row=2, column=5, padx=(10, 20), pady=(0, 15))

		for i in range(6):
			filter_frame.grid_columnconfigure(i, weight=1, minsize=100)

		content_frame = ctk.CTkFrame(main_frame, fg_color="gray90")
		content_frame.pack(fill="both", expand=True)

		left_panel = ctk.CTkFrame(content_frame, fg_color="white", corner_radius=8)
		left_panel.pack(side="left", fill="both", expand=True, padx=(0, 10))

		ctk.CTkLabel(left_panel, text="ROI별 NG 현황", font=ctk.CTkFont(size=16, weight="bold")).pack(anchor="w", padx=20, pady=(20, 10))
		self.roi_summary_frame = ctk.CTkScrollableFrame(left_panel, width=340, height=260)
		self.roi_summary_frame.pack(fill="x", padx=20, pady=(0, 20))

		ctk.CTkLabel(left_panel, text="로그", font=ctk.CTkFont(size=16, weight="bold")).pack(anchor="w", padx=20, pady=(0, 10))
		self.log_textbox = ctk.CTkTextbox(left_panel, width=360, height=240, font=ctk.CTkFont(size=12))
		self.log_textbox.pack(fill="both", expand=True, padx=20, pady=(0, 20))
		self.log_textbox.configure(state="disabled")

		right_panel = ctk.CTkFrame(content_frame, fg_color="white", corner_radius=8)
		right_panel.pack(side="right", fill="both", expand=True, padx=(10, 0))

		ctk.CTkLabel(right_panel, text="시간 당 생산 통계", font=ctk.CTkFont(size=16, weight="bold")).pack(anchor="w", padx=20, pady=(20, 10))

		stats_frame = ctk.CTkFrame(right_panel, fg_color="white")
		stats_frame.pack(fill="x", padx=20, pady=(0, 20))

		self.uph_label = ctk.CTkLabel(stats_frame, text="UPH: -", font=ctk.CTkFont(size=14))
		self.uph_label.grid(row=0, column=0, padx=10, pady=5, sticky="w")

		self.per_min_label = ctk.CTkLabel(stats_frame, text="분당: -", font=ctk.CTkFont(size=14))
		self.per_min_label.grid(row=0, column=1, padx=10, pady=5, sticky="w")

		self.ok_total_label = ctk.CTkLabel(stats_frame, text="OK: -", font=ctk.CTkFont(size=14), text_color="green")
		self.ok_total_label.grid(row=1, column=0, padx=10, pady=5, sticky="w")

		self.ng_total_label = ctk.CTkLabel(stats_frame, text="NG: -", font=ctk.CTkFont(size=14), text_color="red")
		self.ng_total_label.grid(row=1, column=1, padx=10, pady=5, sticky="w")

		self.stats_info_label = ctk.CTkLabel(stats_frame, text="범위: -", font=ctk.CTkFont(size=12), text_color="gray40")
		self.stats_info_label.grid(row=2, column=0, columnspan=2, padx=10, pady=(5, 0), sticky="w")

		for i in range(2):
			stats_frame.grid_columnconfigure(i, weight=1)

		graph_container = ctk.CTkFrame(right_panel, fg_color="white")
		graph_container.pack(fill="both", expand=True, padx=20, pady=(0, 20))

		self.graph_canvas = tk.Canvas(graph_container, width=520, height=260, bg="white", highlightthickness=0)
		self.graph_canvas.pack(fill="both", expand=True, padx=10, pady=10)

		self.graph_message_label = ctk.CTkLabel(graph_container, text="", font=ctk.CTkFont(size=12), text_color="gray50", justify="center")
		self.graph_message_label.pack(pady=(0, 10))

	def _hour_values(self, include_all=False):
		hours = [f"{str(h).zfill(2)}:00" for h in range(24)]
		return (["전체"] + hours) if include_all else hours

	def load_models(self):
		if not self.models_root or not os.path.isdir(self.models_root):
			self.model_dirs = {}
			self._set_model_values([], placeholder=True)
			self._show_placeholder_state("모델 폴더를 선택하세요.")
			return

		self.model_dirs = self._find_model_directories(self.models_root)
		if not self.model_dirs:
			if self._has_statistics(self.models_root):
				single_name = os.path.basename(self.models_root.rstrip(os.sep)) or "모델"
				self.model_dirs = {single_name: self.models_root}
			else:
				self._set_model_values([])
				self._show_placeholder_state("통계 데이터를 찾을 수 없습니다.")
				return

		models = list(self.model_dirs.keys())
		self._set_model_values(models)

	def browse_models_root(self):
		path = filedialog.askdirectory(title="모델 통계 폴더를 선택하세요", initialdir=self.models_root or os.getcwd())
		if not path:
			return
		self.models_root = os.path.abspath(path)
		self.initial_model = None
		self.initial_model_path = None
		self.entries_cache.clear()
		self.aggregate_cache.clear()
		self.current_entries = []
		self.filtered_entries = []
		self.current_aggregate_data = {}
		self.load_models()

	def _find_model_directories(self, root_dir):
		result = {}
		for name in sorted(os.listdir(root_dir)):
			path = os.path.join(root_dir, name)
			if not os.path.isdir(path):
				continue
			if self._has_statistics(path):
				result[name] = path
		return result

	def _has_statistics(self, model_dir):
		return bool(self._collect_stat_files(model_dir))

	def _set_model_values(self, values, placeholder=False):
		if not values:
			values = ["선택"]
		if placeholder and "전체" not in values:
			display_values = ["선택"]
		else:
			display_values = ["선택"] + (["전체"] if len(values) > 1 else []) + values
		self.model_combo.configure(values=display_values)
		self.model_combo.set("선택")
		if len(values) == 1 and not placeholder:
			self.model_combo.set(values[0])
			self.on_model_change(values[0])

	def _show_placeholder_state(self, message):
		self.current_aggregate_data = {}
		self.update_roi_summary([])
		self.update_log_view([])
		self.update_stats([], {"granularity": "all", "start": None, "end": None})
		self.clear_graph(message)

	def on_model_change(self, value):
		model = value or self.model_var.get()
		if not model or self.model_combo.cget("state") == "disabled" or model == "선택":
			return

		if model == "전체":
			all_entries = []
			aggregate_maps = []
			for path in self.model_dirs.values():
				entries = self._get_entries_for_path(path)
				all_entries.extend(entries)
				cache_key = os.path.abspath(path)
				aggregate_maps.append(self.aggregate_cache.get(cache_key, {}))
			self.current_entries = sorted(all_entries, key=lambda e: e["timestamp"])
			self.current_aggregate_data = self._merge_aggregate_maps(aggregate_maps)
		else:
			model_path = self.model_dirs.get(model)
			cache_key = os.path.abspath(model_path) if model_path else None
			self.current_entries = sorted(self._get_entries_for_path(model_path), key=lambda e: e["timestamp"])
			self.current_aggregate_data = self.aggregate_cache.get(cache_key, {}) if cache_key else {}

		self._reset_filters()
		self.apply_filters()

	def on_start_date_change(self, value):
		if value == "전체":
			self.end_date_combo.configure(state="disabled")
			self.end_date_combo.set("-")
			self.start_time_combo.configure(values=self._hour_values(include_all=True))
			self.start_time_combo.set("전체")
			self.end_time_combo.configure(state="disabled")
		else:
			self._update_end_date_options()
			self.start_time_combo.configure(values=self._hour_values(include_all=True))
			if self.start_time_var.get() not in self.start_time_combo.cget("values"):
				self.start_time_combo.set("전체")
		self.apply_filters()

	def on_start_time_change(self, value):
		if value == "전체":
			self.end_time_combo.configure(state="disabled")
			self.end_time_combo.set("23:00")
		else:
			if self.end_date_combo.cget("state") == "disabled":
				self.end_date_combo.configure(state="readonly")
				if self.end_date_var.get() in ("-", ""):
					self.end_date_combo.set(self.start_date_var.get())
			self.end_time_combo.configure(state="readonly")
			if self.end_time_var.get() not in self.end_time_combo.cget("values"):
				self.end_time_combo.set("23:00")
		self.apply_filters()

	def on_end_date_change(self, value):
		self.apply_filters()

	def on_end_time_change(self, value):
		self.apply_filters()

	def _reset_filters(self, disable=False):
		state_disabled = "disabled" if disable else "readonly"
		if not self.current_entries:
			self.start_date_combo.configure(values=["전체"])
			self.start_date_combo.set("전체")
			self.start_date_combo.configure(state=state_disabled)
			self.end_date_combo.configure(values=["-"], state="disabled")
			self.start_time_combo.configure(values=self._hour_values(include_all=True))
			self.start_time_combo.set("전체")
			self.start_time_combo.configure(state=state_disabled)
			self.end_time_combo.configure(state="disabled")
			self.update_roi_summary([])
			self.update_log_view([])
			self.update_stats([], {"granularity": "all", "start": None, "end": None})
			return

		date_values = ["전체"] + sorted({entry["timestamp"].strftime(self.DATE_FORMAT) for entry in self.current_entries})
		self.start_date_combo.configure(values=date_values)
		self.start_date_combo.set("전체")
		self.start_date_combo.configure(state="readonly")
		self.end_date_combo.configure(state="disabled")
		self.end_date_combo.set("-")
		self.start_time_combo.configure(values=self._hour_values(include_all=True))
		self.start_time_combo.set("전체")
		self.start_time_combo.configure(state="readonly")
		self.end_time_combo.configure(state="disabled")
		self.end_time_combo.set("23:00")

	def _update_end_date_options(self):
		start_date_str = self.start_date_var.get()
		if start_date_str in ("", "전체"):
			return
		try:
			start_date = datetime.strptime(start_date_str, self.DATE_FORMAT).date()
		except ValueError:
			return
		available_dates = sorted({entry["timestamp"].date() for entry in self.current_entries if entry["timestamp"].date() >= start_date})
		values = [d.strftime(self.DATE_FORMAT) for d in available_dates]
		self.end_date_combo.configure(values=values, state="readonly")
		if values:
			if self.end_date_var.get() not in values:
				self.end_date_combo.set(values[-1])

	def apply_filters(self):
		try:
			filtered, meta = self._filter_entries()
		except ValueError as exc:
			messagebox.showwarning("경고", str(exc))
			return

		self.filtered_entries = filtered
		self.range_meta = meta
		self.update_roi_summary(filtered)
		self.update_log_view(filtered)
		self.update_stats(filtered, meta)
		points, note = self._build_graph_points(filtered, meta)
		if points:
			self.draw_grouped_graph(points, note)
		else:
			self.clear_graph(note or self._graph_message_for_meta(meta))

	def _filter_entries(self):
		if not self.current_entries:
			return [], {"granularity": "all", "start": None, "end": None}

		start_date_str = self.start_date_var.get()
		if start_date_str == "전체":
			return self.current_entries, {"granularity": "all", "start": self.current_entries[0]["timestamp"], "end": self.current_entries[-1]["timestamp"]}

		if not start_date_str:
			raise ValueError("시작 날짜를 선택해주세요.")

		try:
			start_date = datetime.strptime(start_date_str, self.DATE_FORMAT).date()
		except ValueError:
			raise ValueError("시작 날짜 형식이 올바르지 않습니다.")

		end_date_str = self.end_date_var.get()
		if not end_date_str or end_date_str == "-":
			end_date = start_date
		else:
			try:
				end_date = datetime.strptime(end_date_str, self.DATE_FORMAT).date()
			except ValueError:
				raise ValueError("끝나는 날짜 형식이 올바르지 않습니다.")

		if end_date < start_date:
			raise ValueError("끝나는 날짜가 시작 날짜보다 빠릅니다.")

		start_time_str = self.start_time_var.get()
		if start_time_str == "전체":
			start_dt = datetime.combine(start_date, datetime.min.time())
			end_dt = datetime.combine(end_date, datetime.max.time())
			granularity = "daily"
		else:
			end_time_str = self.end_time_var.get()
			if not end_time_str:
				raise ValueError("끝나는 시간을 선택해주세요.")
			try:
				start_time = datetime.strptime(start_time_str, self.TIME_FORMAT).time()
				end_time = datetime.strptime(end_time_str, self.TIME_FORMAT).time()
			except ValueError:
				raise ValueError("시간 형식이 올바르지 않습니다.")
			start_dt = datetime.combine(start_date, start_time)
			raw_end_dt = datetime.combine(end_date, end_time)
			if raw_end_dt < start_dt:
				raise ValueError("끝나는 시간이 시작 시간보다 빠릅니다.")
			end_dt = raw_end_dt + timedelta(hours=1) - timedelta(seconds=1)
			hour_span = int((raw_end_dt - start_dt).total_seconds() // 3600) + 1
			if hour_span <= 0:
				hour_span = 1
			granularity = "hourly"

		filtered = [entry for entry in self.current_entries if start_dt <= entry["timestamp"] <= end_dt]
		return filtered, {"granularity": granularity, "start": start_dt, "end": end_dt, "hour_span": hour_span if granularity == "hourly" else None}

	def _build_graph_points(self, entries, meta):
		start_dt = meta.get("start")
		end_dt = meta.get("end")
		agg_map = self.current_aggregate_data or {}
		if start_dt and end_dt:
			start_date = start_dt.date()
			end_date = end_dt.date()
			if start_date != end_date:
				points, has_data = self._build_daily_points(start_date, end_date, agg_map)
				if has_data:
					return points, "날짜별 합계"
				return self._build_graph_from_entries(entries, meta)
			granularity = meta.get("granularity")
			if granularity == "hourly":
				points, has_data = self._build_hourly_points(start_dt, end_dt, agg_map)
				if has_data:
					return points, None
				return self._build_graph_from_entries(entries, meta)
			points, has_data = self._build_daily_points(start_date, end_date, agg_map)
			if has_data:
				return points, "해당 일자 전체 합계"
			return self._build_graph_from_entries(entries, meta)
		return self._build_graph_from_entries(entries, meta)

	def _build_hourly_points(self, start_dt, end_dt, aggregate_map):
		if not aggregate_map:
			return [], False
		date_key = start_dt.strftime(self.DATE_FORMAT)
		agg = aggregate_map.get(date_key)
		if not agg or not agg.get("hourly"):
			return [], False
		hourly = agg.get("hourly", {})
		start_hour = start_dt.hour
		end_hour = end_dt.hour
		points = []
		for hour in range(start_hour, end_hour + 1):
			hour_key = f"{hour:02d}"
			counts = hourly.get(hour_key, {"ok": 0, "ng": 0})
			points.append({
				"label": f"{hour_key}시",
				"ok": self._safe_int(counts.get("ok", 0)),
				"ng": self._safe_int(counts.get("ng", 0))
			})
		return points, True

	def _build_daily_points(self, start_date, end_date, aggregate_map):
		points = []
		has_data = False
		current_date = start_date
		while current_date <= end_date:
			date_key = current_date.strftime(self.DATE_FORMAT)
			agg = aggregate_map.get(date_key) if aggregate_map else None
			if agg:
				ok = self._safe_int(agg.get("ok", agg.get("total", 0) - agg.get("ng", 0)))
				ng = self._safe_int(agg.get("ng", 0))
				has_data = True
			else:
				ok = 0
				ng = 0
			points.append({
				"label": current_date.strftime("%m-%d"),
				"ok": ok,
				"ng": ng
			})
			current_date += timedelta(days=1)
		return points, has_data

	def _build_graph_from_entries(self, entries, meta):
		if not entries:
			return [], None
		start_dt = meta.get("start")
		end_dt = meta.get("end")
		granularity = meta.get("granularity")
		group_by_hour = False
		if start_dt and end_dt and start_dt.date() == end_dt.date() and granularity == "hourly":
			group_by_hour = True

		inspection_map = {}
		for entry in entries:
			if entry.get("is_summary"):
				continue
			if group_by_hour:
				primary_key = entry["timestamp"].replace(minute=0, second=0, microsecond=0)
			else:
				primary_key = entry["timestamp"].date()
			inspection_key = entry.get("inspection_key") or entry["timestamp"].strftime("%Y-%m-%d %H:%M:%S")
			key = (primary_key, inspection_key)
			bundle = inspection_map.setdefault(key, {"has_ng": False, "final": None})
			if entry["result"] == "NG":
				bundle["has_ng"] = True
			final_result = entry["raw"].get("final_result") or entry["raw"].get("final") or entry["raw"].get("overall_result")
			if final_result:
				bundle["final"] = str(final_result).upper()
			elif entry["result"] == "NG":
				bundle["final"] = "NG"

		grouped = defaultdict(lambda: {"ok": 0, "ng": 0})
		for (primary_key, _), bundle in inspection_map.items():
			final = bundle.get("final")
			if final == "NG":
				grouped[primary_key]["ng"] += 1
			elif final == "OK":
				grouped[primary_key]["ok"] += 1
			else:
				if bundle.get("has_ng"):
					grouped[primary_key]["ng"] += 1
				else:
					grouped[primary_key]["ok"] += 1

		if not grouped:
			return [], None

		points = []
		if group_by_hour:
			for primary_key in sorted(grouped.keys()):
				counts = grouped[primary_key]
				points.append({
					"label": primary_key.strftime("%H시"),
					"ok": counts["ok"],
					"ng": counts["ng"]
				})
		else:
			for primary_key in sorted(grouped.keys()):
				counts = grouped[primary_key]
				if hasattr(primary_key, "strftime"):
					label = primary_key.strftime("%m-%d")
				else:
					label = str(primary_key)
				points.append({
					"label": label,
					"ok": counts["ok"],
					"ng": counts["ng"]
				})

		return points, None

	def update_roi_summary(self, entries):
		for child in self.roi_summary_frame.winfo_children():
			child.destroy()

		if not entries:
			ctk.CTkLabel(self.roi_summary_frame, text="데이터가 없습니다.", text_color="gray50").pack(pady=10)
			return

		roi_counter = Counter()
		for entry in entries:
			ng_count = entry["ng_count"]
			if entry["result"] == "NG" and ng_count == 0:
				ng_count = 1
			roi_counter[entry["roi"]] += ng_count

		if not roi_counter:
			ctk.CTkLabel(self.roi_summary_frame, text="NG 데이터가 없습니다.", text_color="gray50").pack(pady=10)
			return

		max_count = max(roi_counter.values())
		for roi, count in roi_counter.most_common():
			item = ctk.CTkFrame(self.roi_summary_frame, fg_color="white", border_width=2, border_color="red" if count == max_count else "gray80")
			item.pack(fill="x", pady=5, padx=5)
			ctk.CTkLabel(item, text=f"{roi}", font=ctk.CTkFont(size=13, weight="bold"), text_color="red" if count == max_count else "black").pack(anchor="w", padx=10, pady=(8, 2))
			ctk.CTkLabel(item, text=f"NG: {count} 건", font=ctk.CTkFont(size=12)).pack(anchor="w", padx=10, pady=(0, 8))

	def update_log_view(self, entries):
		self.log_textbox.configure(state="normal")
		self.log_textbox.delete("1.0", "end")

		if not entries:
			self.log_textbox.insert("end", "로그가 없습니다.\n")
		else:
			sorted_entries = sorted(entries, key=lambda e: e["timestamp"], reverse=True)
			for entry in sorted_entries[:200]:
				timestamp = entry["timestamp"].strftime("%Y-%m-%d %H:%M:%S")
				status = entry["result"]
				roi = entry["roi"]
				message = entry.get("message", "")
				log_line = f"{timestamp} | {roi} | {status}"
				if message:
					log_line += f" | {message}"
				self.log_textbox.insert("end", log_line + "\n")
		self.log_textbox.configure(state="disabled")

	def update_stats(self, entries, meta):
		if not entries:
			aggregate_totals = self._calculate_aggregate_totals(meta)
			if not aggregate_totals:
				self.uph_label.configure(text="UPH: -")
				self.per_min_label.configure(text="분당: -")
				self.ok_total_label.configure(text="OK: -")
				self.ng_total_label.configure(text="NG: -")
				self.stats_info_label.configure(text="범위: -")
				return
			total_ok = aggregate_totals["ok"]
			total_ng = aggregate_totals["ng"]
			total_count = aggregate_totals["total"]
		else:
			grouped = {}
			for entry in entries:
				if entry.get("is_summary"):
					continue
				key = entry.get("inspection_key") or entry["timestamp"].strftime("%Y-%m-%d %H:%M:%S")
				group = grouped.setdefault(key, {"has_ng": False, "final": None})
				if entry["result"] == "NG":
					group["has_ng"] = True
				final_result = entry["raw"].get("final_result") or entry["raw"].get("final") or entry["raw"].get("overall_result")
				if final_result:
					group["final"] = str(final_result).upper()
				elif entry["result"] == "NG":
					group["final"] = "NG"

			total_ok = 0
			total_ng = 0
			if grouped:
				for group in grouped.values():
					final = group.get("final")
					if final == "NG":
						total_ng += 1
					elif final == "OK":
						total_ok += 1
					else:
						if group.get("has_ng"):
							total_ng += 1
						else:
							total_ok += 1
			else:
				summary_ok = 0
				summary_ng = 0
				for entry in entries:
					if entry.get("is_summary") and entry.get("summary_type") == "total":
						summary_ok = max(summary_ok, entry.get("summary_ok", 0))
						summary_ng = max(summary_ng, entry.get("summary_ng", 0))
				if summary_ok or summary_ng:
					total_ok = summary_ok
					total_ng = summary_ng
				else:
					total_ok = sum(1 for entry in entries if entry["result"] == "OK")
					total_ng = sum(1 for entry in entries if entry["result"] == "NG")

			total_count = total_ok + total_ng
			if total_count == 0:
				total_count = len(grouped) if grouped else len(entries)

		start_dt = meta.get("start")
		end_dt = meta.get("end")
		duration_hours = 0
		if meta.get("granularity") == "hourly" and meta.get("hour_span"):
			duration_hours = float(meta["hour_span"])
		elif start_dt and end_dt:
			duration_hours = (end_dt - start_dt).total_seconds() / 3600
		if duration_hours <= 0:
			duration_hours = max(len(entries) / 60.0, 1.0)

		uph = total_count / duration_hours
		per_min = uph / 60

		self.uph_label.configure(text=f"UPH: {uph:.1f}")
		self.per_min_label.configure(text=f"분당: {per_min:.2f}")
		self.ok_total_label.configure(text=f"OK: {total_ok}")
		self.ng_total_label.configure(text=f"NG: {total_ng}")

		if start_dt and end_dt:
			range_text = f"범위: {start_dt.strftime('%Y-%m-%d %H:%M')} ~ {end_dt.strftime('%Y-%m-%d %H:%M')}"
		else:
			range_text = "범위: 전체"
		self.stats_info_label.configure(text=range_text)

	def _calculate_aggregate_totals(self, meta):
		aggregate_map = self.current_aggregate_data or {}
		if not aggregate_map:
			return None
		start_dt = meta.get("start")
		end_dt = meta.get("end")
		granularity = meta.get("granularity")
		total_ok = 0
		total_ng = 0
		total_total = 0
		if start_dt and end_dt:
			start_date = start_dt.date()
			end_date = end_dt.date()
			if granularity == "hourly" and start_date == end_date:
				date_key = start_dt.strftime(self.DATE_FORMAT)
				day_agg = aggregate_map.get(date_key)
				if not day_agg:
					return None
				hourly = day_agg.get("hourly") or {}
				start_hour = start_dt.hour
				end_hour = end_dt.hour
				for hour in range(start_hour, end_hour + 1):
					counts = hourly.get(f"{hour:02d}")
					if not counts:
						continue
					ok_val = self._safe_int(counts.get("ok"), 0)
					ng_val = self._safe_int(counts.get("ng"), 0)
					total_val = self._safe_int(counts.get("total"), ok_val + ng_val)
					total_ok += ok_val
					total_ng += ng_val
					total_total += total_val
				if total_total == 0 and total_ok == 0 and total_ng == 0:
					return {"ok": 0, "ng": 0, "total": 0}
				if total_total == 0:
					total_total = total_ok + total_ng
				return {"ok": total_ok, "ng": total_ng, "total": total_total}
			current_date = start_date
			while current_date <= end_date:
				date_key = current_date.strftime(self.DATE_FORMAT)
				data = aggregate_map.get(date_key)
				if data:
					ok_val = self._safe_int(data.get("ok"), data.get("total", 0) - self._safe_int(data.get("ng"), 0))
					ng_val = self._safe_int(data.get("ng"), 0)
					total_val = self._safe_int(data.get("total"), ok_val + ng_val)
					total_ok += ok_val
					total_ng += ng_val
					total_total += total_val
				current_date += timedelta(days=1)
			if total_total == 0 and total_ok == 0 and total_ng == 0:
				return {"ok": 0, "ng": 0, "total": 0}
			if total_total == 0:
				total_total = total_ok + total_ng
			return {"ok": total_ok, "ng": total_ng, "total": total_total}
		# fallback: 전체 합계
		for data in aggregate_map.values():
			ok_val = self._safe_int(data.get("ok"), data.get("total", 0) - self._safe_int(data.get("ng"), 0))
			ng_val = self._safe_int(data.get("ng"), 0)
			total_val = self._safe_int(data.get("total"), ok_val + ng_val)
			total_ok += ok_val
			total_ng += ng_val
			total_total += total_val
		if total_total == 0 and total_ok == 0 and total_ng == 0:
			return None
		if total_total == 0:
			total_total = total_ok + total_ng
		return {"ok": total_ok, "ng": total_ng, "total": total_total}

	def draw_grouped_graph(self, points, message=None):
		self.graph_canvas.delete("all")
		if not points:
			self.graph_message_label.configure(text=message or "그래프를 표시할 데이터가 없습니다.")
			return

		self.graph_message_label.configure(text=message or "")

		max_total = max((self._safe_int(p.get("ok", 0)) + self._safe_int(p.get("ng", 0))) for p in points)
		if max_total == 0:
			max_total = 1

		canvas_width = int(self.graph_canvas.winfo_width() or 520)
		canvas_height = int(self.graph_canvas.winfo_height() or 260)
		self.graph_canvas.configure(bg="white")

		padding = 40
		bar_spacing = 20
		num_points = len(points)
		if num_points <= 0:
			self.graph_message_label.configure(text=message or "그래프를 표시할 데이터가 없습니다.")
			return
		bar_width = max(20, (canvas_width - padding * 2 - bar_spacing * (num_points - 1)) // max(num_points * 2, 1))
		if bar_width <= 0:
			bar_width = 20

		x = padding
		for point in points:
			ok_value = self._safe_int(point.get("ok", 0))
			ng_value = self._safe_int(point.get("ng", 0))
			label = str(point.get("label", ""))

			ok_height = int((ok_value / max_total) * (canvas_height - padding * 2))
			ng_height = int((ng_value / max_total) * (canvas_height - padding * 2))

			ok_x1 = x
			ok_y1 = canvas_height - padding - ok_height
			ok_x2 = x + bar_width
			ok_y2 = canvas_height - padding
			self.graph_canvas.create_rectangle(ok_x1, ok_y1, ok_x2, ok_y2, fill="#4CAF50", outline="")

			ng_x1 = x + bar_width + 4
			ng_y1 = canvas_height - padding - ng_height
			ng_x2 = x + bar_width * 2 + 4
			ng_y2 = canvas_height - padding
			self.graph_canvas.create_rectangle(ng_x1, ng_y1, ng_x2, ng_y2, fill="#F44336", outline="")

			self.graph_canvas.create_text(ok_x1 + bar_width, canvas_height - padding + 15, text=label, font=("Arial", 10))

			x += bar_width * 2 + bar_spacing + 4

		self.graph_canvas.create_line(padding - 10, canvas_height - padding, canvas_width - padding + 10, canvas_height - padding, fill="#888888")
		self.graph_canvas.create_line(padding, padding - 10, padding, canvas_height - padding + 10, fill="#888888")

	def clear_graph(self, message=""):
		self.graph_canvas.delete("all")
		self.graph_message_label.configure(text=message)

	def _graph_message_for_meta(self, meta):
		granularity = meta.get("granularity")
		if granularity == "daily":
			return "선택한 기간을 일자 단위로 요약합니다."
		if granularity == "all":
			return "전체 데이터 요약입니다."
		return "그래프를 표시할 데이터가 없습니다."

	def _get_entries_for_path(self, model_path):
		if not model_path:
			return []
		cache_key = os.path.abspath(model_path)
		if cache_key in self.entries_cache:
			return self.entries_cache[cache_key]

		model_name = os.path.basename(model_path.rstrip(os.sep)) or "모델"
		entries = []
		aggregate_map = {}
		for file_path in self._collect_stat_files(model_path):
			entries.extend(self._load_entries_from_file(file_path, model_name, aggregate_map))

		self.entries_cache[cache_key] = entries
		self.aggregate_cache[cache_key] = aggregate_map
		return entries

	def _collect_stat_files(self, model_dir):
		stat_files = []
		for root_dir, _, files in os.walk(model_dir):
			rel_path = os.path.relpath(root_dir, model_dir)
			in_root = rel_path == "."
			if not in_root and "result" not in rel_path.split(os.sep):
				continue
			for file in files:
				file_lower = file.lower()
				if not file_lower.endswith(".json"):
					continue
				if in_root and not file_lower.startswith("stats"):
					continue
				stat_files.append(os.path.join(root_dir, file))
		if not stat_files:
			fallback = os.path.join(model_dir, "stats.json")
			if os.path.exists(fallback):
				stat_files.append(fallback)
		return stat_files

	def _load_entries_from_file(self, file_path, fallback_model, aggregate_map):
		entries = []
		try:
			with open(file_path, "r", encoding="utf-8") as f:
				data = json.load(f)
		except Exception:
			return entries

		candidate_lists = []
		if isinstance(data, list):
			candidate_lists = [data]
		elif isinstance(data, dict):
			self._store_aggregate_data(aggregate_map, data)
			for key in ("records", "data", "entries", "events", "logs"):
				if key in data and isinstance(data[key], list):
					candidate_lists.append(data[key])
			if not candidate_lists:
				if "roi_ng_counts" in data:
					entries.extend(self._convert_summary_to_entries(data, fallback_model))
				else:
					candidate_lists = [[data]]

		for candidate in candidate_lists:
			for raw in candidate:
				normalized = self._normalize_entry(raw, fallback_model)
				if normalized:
					entries.append(normalized)

		return entries

	def _store_aggregate_data(self, aggregate_map, summary):
		if aggregate_map is None or not isinstance(summary, dict):
			return
		date_str = summary.get("date") or summary.get("day")
		if not date_str:
			return
		try:
			datetime.strptime(date_str, self.DATE_FORMAT)
		except Exception:
			return
		total = self._safe_int(summary.get("total", 0))
		ng = self._safe_int(summary.get("ng", 0))
		ok = summary.get("ok")
		ok = self._safe_int(ok, total - ng)
		if total == 0:
			total = ok + ng
		hourly_source = summary.get("hourly_counts") or summary.get("hourly") or summary.get("hourly_stats")
		hourly_map = {}
		if isinstance(hourly_source, dict):
			for hour_key, counts in hourly_source.items():
				hour = str(hour_key).zfill(2)
				h_total = self._safe_int(counts.get("total", 0))
				h_ok = self._safe_int(counts.get("ok", 0))
				h_ng = self._safe_int(counts.get("ng", 0))
				if h_total == 0:
					h_total = h_ok + h_ng
				hourly_map[hour] = {"total": h_total, "ok": h_ok, "ng": h_ng}
		aggregate_map[date_str] = {
			"total": total,
			"ok": ok,
			"ng": ng,
			"hourly": hourly_map
		}

	def _convert_summary_to_entries(self, summary, fallback_model):
		entries = []
		timestamp = self._parse_timestamp(summary.get("updated_at") or summary.get("saved_at"))
		if not timestamp and summary.get("date"):
			try:
				timestamp = datetime.strptime(summary["date"], "%Y-%m-%d")
				timestamp = timestamp.replace(hour=12, minute=0, second=0)
			except Exception:
				timestamp = None
		if not timestamp:
			timestamp = datetime.now()

		total_ok = self._safe_int(summary.get("ok"), 0)
		total_ng = self._safe_int(summary.get("ng"), 0)

		raw_total = {
			"timestamp": timestamp.strftime("%Y-%m-%d %H:%M:%S"),
			"model": summary.get("model") or fallback_model,
			"roi": "전체",
			"result": "OK" if total_ng == 0 else "NG",
			"ok_count": total_ok,
			"ng_count": total_ng,
			"message": summary.get("message") or "누적 통계",
			"__summary__": True,
			"summary_type": "total",
			"summary_ok": total_ok,
			"summary_ng": total_ng,
			"inspection_id": f"summary-total-{timestamp.strftime('%Y%m%d%H%M%S')}"
		}
		total_entry = self._normalize_entry(raw_total, fallback_model)
		if total_entry:
			entries.append(total_entry)

		roi_counts = summary.get("roi_ng_counts") or {}
		for roi_name, ng_count in roi_counts.items():
			ng_value = self._safe_int(ng_count, 0)
			raw_roi = {
				"timestamp": timestamp.strftime("%Y-%m-%d %H:%M:%S"),
				"model": summary.get("model") or fallback_model,
				"roi": roi_name,
				"result": "NG" if ng_value > 0 else "OK",
				"ok_count": 0,
				"ng_count": ng_value,
				"message": summary.get("message") or "ROI 누적 통계",
				"__summary__": True,
				"summary_type": "roi",
				"summary_ok": 0,
				"summary_ng": ng_value,
				"inspection_id": f"summary-roi-{roi_name}-{timestamp.strftime('%Y%m%d%H%M%S')}"
			}
			roi_entry = self._normalize_entry(raw_roi, fallback_model)
			if roi_entry:
				entries.append(roi_entry)

		return entries

	def _normalize_entry(self, raw, fallback_model):
		if not isinstance(raw, dict):
			return None

		timestamp_str = raw.get("timestamp") or raw.get("time") or raw.get("datetime")
		if not timestamp_str:
			return None

		timestamp = self._parse_timestamp(timestamp_str)
		if not timestamp:
			return None

		model = raw.get("model") or fallback_model or "미지정"
		roi = raw.get("roi") or raw.get("roi_name") or "미지정"
		result = str(raw.get("result") or raw.get("status") or raw.get("outcome") or "").upper() or "UNKNOWN"

		ok_count = self._safe_int(raw.get("ok_count"), default=0)
		ng_count = self._safe_int(raw.get("ng_count"), default=0)

		if ok_count == 0 and ng_count == 0:
			if result == "OK":
				ok_count = 1
			elif result == "NG":
				ng_count = 1

		message = raw.get("message") or raw.get("log") or ""

		is_summary = bool(raw.get("__summary__"))
		inspection_key = self._build_inspection_key(raw, timestamp)

		return {
			"timestamp": timestamp,
			"model": model,
			"roi": str(roi),
			"result": result,
			"ok_count": ok_count,
			"ng_count": ng_count,
			"message": message,
			"raw": raw,
			"is_summary": is_summary,
			"summary_type": raw.get("summary_type"),
			"summary_ok": self._safe_int(raw.get("summary_ok"), 0),
			"summary_ng": self._safe_int(raw.get("summary_ng"), ng_count),
			"inspection_key": inspection_key
		}

	def _build_inspection_key(self, raw, timestamp):
		key_candidates = [
			raw.get("inspection_id"),
			raw.get("inspection_key"),
			raw.get("inspection"),
			raw.get("record_id"),
			raw.get("sequence"),
			raw.get("index"),
			raw.get("frame"),
			raw.get("image_id"),
			raw.get("image_name"),
			raw.get("image"),
			raw.get("image_path"),
			raw.get("filename"),
			raw.get("file"),
			raw.get("id")
		]
		for candidate in key_candidates:
			if candidate is not None and candidate != "":
				return str(candidate)
		base = timestamp.strftime("%Y-%m-%d %H:%M:%S")
		extra = raw.get("roi") or raw.get("message") or ""
		return f"{base}|{extra}"

	def _parse_timestamp(self, value):
		if isinstance(value, (int, float)):
			try:
				return datetime.fromtimestamp(value)
			except Exception:
				return None
		if not isinstance(value, str):
			return None
		value = value.strip()
		formats = [
			"%Y-%m-%d %H:%M:%S",
			"%Y-%m-%d %H:%M",
			"%Y/%m/%d %H:%M:%S",
			"%Y/%m/%d %H:%M",
			"%Y-%m-%dT%H:%M:%S",
			"%Y-%m-%dT%H:%M"
		]
		for fmt in formats:
			try:
				return datetime.strptime(value, fmt)
			except ValueError:
				continue
		try:
			return datetime.fromisoformat(value)
		except Exception:
			return None

	def _safe_int(self, value, default=0):
		try:
			if value is None:
				return default
			return int(value)
		except Exception:
			try:
				return int(float(value))
			except Exception:
				return default

	def _merge_aggregate_maps(self, aggregate_maps):
		merged = {}
		for agg in aggregate_maps:
			for date_key, data in (agg or {}).items():
				entry = merged.setdefault(date_key, {"total": 0, "ok": 0, "ng": 0, "hourly": {}})
				entry["total"] += self._safe_int(data.get("total"), 0)
				entry["ok"] += self._safe_int(data.get("ok"), entry["total"] - entry["ng"])
				entry["ng"] += self._safe_int(data.get("ng"), 0)
				hourly = data.get("hourly") or {}
				for hour_key, hour_counts in hourly.items():
					hour_entry = entry["hourly"].setdefault(hour_key, {"total": 0, "ok": 0, "ng": 0})
					hour_entry["total"] += self._safe_int(hour_counts.get("total"), 0)
					hour_entry["ok"] += self._safe_int(hour_counts.get("ok"), hour_entry["total"] - hour_entry["ng"])
					hour_entry["ng"] += self._safe_int(hour_counts.get("ng"), 0)

		return merged

