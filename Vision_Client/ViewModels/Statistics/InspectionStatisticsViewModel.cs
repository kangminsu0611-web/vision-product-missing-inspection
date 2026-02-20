using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Vision_Client.Models;
using Vision_Client.Models.Domain;
using Vision_Client.Models.Inspection.Brightness;
using Vision_Client.Models.Inspection.Pattern;
using Vision_Client.Models.Inspection.Saturation;
using Vision_Client.Models.UI;
using Vision_Client.Services.Domain;
using Vision_Client.Services.InfraStructure;

namespace Vision_Client.ViewModels.Statistics
{
    /// <summary>
    /// 검사 통계 관리 ViewModel
    /// MainInspectionViewModel에서 분리됨
    /// </summary>
    public partial class InspectionStatisticsViewModel : ObservableObject, IStatisticsManager
    {
        private readonly SummaryService _summaryService;
        private readonly InfoService _infoService;

        [ObservableProperty] private bool _isTodayMode = true;

        [ObservableProperty] private bool _isTotalMode = false;

        private int _modelId = 0;
        public int ModelId
        {
            get => _modelId;
            set
            {
                if (SetProperty(ref _modelId, value))
                {
                    OnModelIdChanged(value);
                }
            }
        }

        [ObservableProperty]
        private int _okCount = 0;

        [ObservableProperty]
        private int _ngCount = 0;

        [ObservableProperty]
        private int _totalCount = 0;

        public ObservableCollection<RoiStatsItem> RoiStatsItems { get; } = new ObservableCollection<RoiStatsItem>();

        public InspectionStatisticsViewModel()
        {
            _summaryService = new SummaryService();
            _infoService = new InfoService();
        }

        /// <summary>
        /// 오늘/전체 모드 변경 시 통계 재조회
        /// </summary>
        partial void OnIsTodayModeChanged(bool value)
        {
            if (value)
            {
                IsTotalMode = false;
            }

            if (ModelId > 0)
            {
                _ = LoadStatisticsAsync();
            }
        }

        /// <summary>
        /// 전체 모드 변경 시 통계 재조회
        /// </summary>
        partial void OnIsTotalModeChanged(bool value)
        {
            if (value)
            {
                IsTodayMode = false;
            }

            if (ModelId > 0)
            {
                _ = LoadStatisticsAsync();
            }
        }

        /// <summary>
        /// ModelId 변경 시 통계 로드
        /// </summary>
        private void OnModelIdChanged(int value)
        {
            if (value > 0)
            {
                _ = LoadStatisticsAsync();
            }
            else
            {
                OkCount = 0;
                NgCount = 0;
                TotalCount = 0;
                RoiStatsItems.Clear();
            }
        }

        /// <summary>
        /// 통계 데이터 로드 (오늘/전체 모드에 따라)
        /// </summary>
        public async Task LoadStatisticsAsync()
        {
            if (ModelId <= 0)
            {
                OkCount = 0;
                NgCount = 0;
                TotalCount = 0;
                return;
            }

            try
            {
                int okCount = 0;
                int ngCount = 0;

                if (IsTodayMode)
                {
                    var today = DateTime.Now.Date;
                    var startHour = today;  // 2026-01-01 00:00:00
                    var endHour = today.AddDays(1).AddSeconds(-1); // 2026-01-01 23:59:59

                    var summaries = await _summaryService.GetHourlySummariesAsync(ModelId, startHour, endHour);

                    foreach (var summary in summaries ?? new List<SummaryService.ResultSummary>())
                    {
                        okCount += summary.OkCount;
                        ngCount += summary.NgCount;
                    }
                }
                else if (IsTotalMode)
                {
                    var startHour = DateTime.Now.AddYears(-10);
                    var endHour = DateTime.Now.AddDays(1);

                    var summaries = await _summaryService.GetHourlySummariesAsync(ModelId, startHour, endHour);


                    foreach (var summary in summaries ?? new List<SummaryService.ResultSummary>())
                    {
                        okCount += summary.OkCount;
                        ngCount += summary.NgCount;
                    }
                }

                OkCount = okCount;
                NgCount = ngCount;
                TotalCount = okCount + ngCount;

                await LoadRoiNgCountsAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Statistics] 통계 로드 오류: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"[Statistics] StackTrace: {ex.StackTrace}");
                OkCount = 0;
                NgCount = 0;
                TotalCount = 0;
            }
        }

        /// <summary>
        /// 현재 레시피의 검사(Info)에서 ROI 목록을 수집하여 RoiStatsItems 구성
        /// </summary>
        public async Task LoadRoiListAsync(Recipe recipe)
        {
            if (recipe == null)
            {
                Application.Current.Dispatcher.Invoke(() => RoiStatsItems.Clear());
                return;
            }

            try
            {
                var infos = await _infoService.GetInfosByRecipeIdAsync(recipe.Id);
                var list = new List<RoiStatsItem>();

                foreach (var info in infos ?? new List<Info>())
                {
                    var typeStr = info.InspectionType?.ToString() ?? "";
                    var typeLower = typeStr.ToLowerInvariant();

                    if (string.Equals(typeLower, "pattern", StringComparison.OrdinalIgnoreCase))
                    {
                        var p = info.GetParams<PatternParams>();
                        foreach (var item in p?.RoiList ?? new List<PatternItem>())
                        {
                            var name = item.Roi?.Name ?? "";
                            if (string.IsNullOrEmpty(name)) continue;
                            list.Add(new RoiStatsItem
                            {
                                InspectionId = info.Id,
                                RoiName = name,
                                InspectionTypeDisplay = "패턴",
                                OkRangeText = $"{item.MinScore:F2} ~ {item.MaxScore:F2}",
                                NgCount = 0
                            });
                        }
                    }
                    else if (string.Equals(typeLower, "brightness", StringComparison.OrdinalIgnoreCase))
                    {
                        var p = info.GetParams<BrightnessParams>();
                        foreach (var item in p?.RoiList ?? new List<BrightnessItem>())
                        {
                            var name = item.Roi?.Name ?? "";
                            if (string.IsNullOrEmpty(name)) continue;
                            list.Add(new RoiStatsItem
                            {
                                InspectionId = info.Id,
                                RoiName = name,
                                InspectionTypeDisplay = "명암",
                                OkRangeText = $"{item.RgbMin:F0} ~ {item.RgbMax:F0}",
                                NgCount = 0
                            });
                        }
                    }
                    else if (string.Equals(typeLower, "sliding", StringComparison.OrdinalIgnoreCase))
                    {
                        var p = info.GetParams<SlidingParams>();
                        foreach (var item in p?.RoiList ?? new List<SlidingItem>())
                        {
                            var name = item.Roi?.Name ?? "";
                            if (string.IsNullOrEmpty(name)) continue;
                            list.Add(new RoiStatsItem
                            {
                                InspectionId = info.Id,
                                RoiName = name,
                                InspectionTypeDisplay = "슬라이딩",
                                OkRangeText = $"{item.MinScore:F2} ~ {item.MaxScore:F2}",
                                NgCount = 0
                            });
                        }
                    }
                }

                Application.Current.Dispatcher.Invoke(() =>
                {
                    RoiStatsItems.Clear();
                    foreach (var item in list)
                        RoiStatsItems.Add(item);
                });

                if (ModelId > 0)
                    await LoadRoiNgCountsAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ROI 목록 로드 오류: {ex.Message}");
                Application.Current.Dispatcher.Invoke(() => RoiStatsItems.Clear());
            }
        }

        /// <summary>
        /// 오늘/전체 모드에 맞는 기간으로 ROI별 NG 건수 API 호출
        /// </summary>
        private async Task LoadRoiNgCountsAsync()
        {
            if (ModelId <= 0 || RoiStatsItems.Count == 0) return;

            DateTime startTime;
            DateTime endTime;

            if (IsTodayMode)
            {
                var today = DateTime.Now.Date;
                startTime = today;  // 2026-01-01 00:00:00
                endTime = today.AddDays(1).AddSeconds(-1); // 2026-01-01 23:59:59
            }
            else if (IsTotalMode)
            {
                startTime = DateTime.Now.AddYears(-10);
                endTime = DateTime.Now.AddDays(1);
            }
            else
                return;

            try
            {
                var counts = await _summaryService.GetRoiNgCountsAsync(ModelId, startTime, endTime);
                var dict = (counts ?? new List<SummaryService.RoiNgCountDto>())
                    .ToDictionary(x => (x.InspectionId, x.RoiName), x => x.NgCount);

                Application.Current.Dispatcher.Invoke(() =>
                {
                    foreach (var item in RoiStatsItems)
                    {
                        var key = (item.InspectionId, item.RoiName);
                        item.NgCount = dict.TryGetValue(key, out var c) ? c : 0;
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ROI NG 집계 로드 오류: {ex.Message}");
            }
        }
    }
}
