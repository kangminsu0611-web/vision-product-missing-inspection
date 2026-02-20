using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Vision_Client.Common.Messages;
using Vision_Client.Helpers;
using Vision_Client.Helpers.ROI;
using Vision_Client.Helpers.Testing;
using Vision_Client.Models.Domain;
using Vision_Client.Models.DTOs;
using Vision_Client.Services.Domain;
using Vision_Client.Services.Inspection;
using Vision_Client.Services.Media;

namespace Vision_Client.ViewModels.InspectionSettings
{
    public abstract partial class BaseInspectionViewModel<TItem, TParams> : ObservableObject, ITestExecutionViewModel, IRoiDraggable
        where TItem : ObservableObject, new()
        where TParams : class, new()

    {
        // ========== 1. 공통 필드 (20줄 제거 × 4 = 80줄) ==========
        protected Info? _currentInfo;
        protected List<Info>? _workList;
        protected readonly InfoService _infoService = new();
        protected readonly InspectionService _inspectionService = new();
        protected readonly ImageUploadService _imageUploadService = new();
        protected readonly TestExecutionHelper _testExecutionHelper = new();

        // ========== 2. 공통 속성 (40줄 제거 × 4 = 160줄) ==========
        [ObservableProperty] private BitmapSource? _displayImage;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(TotalRoisCount))]
        private ObservableCollection<TItem> _rois = new();

        [ObservableProperty] private TItem? _selectedRoi;

        public string TotalRoisCount => $"Total: {Rois.Count}";

        public abstract void AddNewRoiFromDrag(int x, int y, int w, int h);

        // TestExecutionHelper 위임 (모든 자식이 공통으로 사용)
        public bool IsResultViewMode
        {
            get => _testExecutionHelper.IsResultViewMode;
            set => _testExecutionHelper.IsResultViewMode = value;
        }

        public ObservableCollection<TestExecutionHelper.ImageItem> ImageList
            => _testExecutionHelper.ImageList;

        public TestExecutionHelper.ImageItem? SelectedImageItem
        {
            get => _testExecutionHelper.SelectedImageItem;
            set => _testExecutionHelper.SelectedImageItem = value;
        }

        public BitmapSource? CurrentDisplayImage
        {
            get => _testExecutionHelper.CurrentDisplayImage;
            set => _testExecutionHelper.CurrentDisplayImage = value;
        }

        public bool IsInspectionRunning
        {
            get => _testExecutionHelper.IsInspectionRunning;
            set => _testExecutionHelper.IsInspectionRunning = value;
        }

        public ObservableCollection<BitmapSource> ResultImages
            => _testExecutionHelper.ResultImages;

        public int CurrentResultImageIndex
        {
            get => _testExecutionHelper.CurrentResultImageIndex;
            set => _testExecutionHelper.CurrentResultImageIndex = value;
        }


        // ========== 3. 공통 명령 (100줄 제거 × 4 = 400줄) ==========
        [RelayCommand]
        private void LoadImage()
        {
            var openFileDialog = new OpenFileDialog
            {
                Title = "검사 이미지 불러오기",
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff|All Files|*.*",
                Multiselect = false
            };

            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(openFileDialog.FileName);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    DisplayImage = bitmap;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"이미지 로드 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        [RelayCommand]
        private async Task LoadReferenceImage()
        {
            if (_currentInfo == null)
            {
                MessageBox.Show("검사 정보가 설정되어 있지 않습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string? serverPath = null;
            string? localPath = null;

            try
            {
                Info? refImageStep = null;

                // 1. WorkList에서 찾기
                if (_workList != null && _workList.Count > 0)
                {
                    refImageStep = _workList.FirstOrDefault(x => x.InspectionType == "image");
                }

                // 2. DB에서 가져오기
                if (refImageStep == null)
                {
                    var allSteps = await _infoService.GetInfosByRecipeIdAsync(_currentInfo.RecipeId);
                    refImageStep = allSteps.FirstOrDefault(x => x.InspectionType == "image");
                }

                if (refImageStep != null && refImageStep.Parameters is JObject obj)
                {
                    if (obj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var sToken))
                        serverPath = sToken.ToString();
                    if (obj.TryGetValue("TemplateImageLocalPath", StringComparison.OrdinalIgnoreCase, out var lToken))
                        localPath = lToken.ToString();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Error] 경로 탐색 실패: {ex.Message}");
            }

            if (string.IsNullOrWhiteSpace(serverPath) && string.IsNullOrWhiteSpace(localPath))
            {
                return;
            }

            try
            {
                BitmapSource? loadedImage = null;

                // Local File 우선
                if (!string.IsNullOrWhiteSpace(localPath) && File.Exists(localPath))
                {
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        loadedImage = LoadBitmapFromPath(localPath);
                    });
                }
                // Server Download
                else if (!string.IsNullOrWhiteSpace(serverPath))
                {
                    var imageBytes = await _imageUploadService.DownloadImageAsync(serverPath);
                    if (imageBytes != null)
                    {
                        await Application.Current.Dispatcher.InvokeAsync(() =>
                        {
                            loadedImage = LoadBitmapFromBytes(imageBytes);
                        });
                    }
                }

                if (loadedImage != null)
                {
                    await Application.Current.Dispatcher.InvokeAsync(() => DisplayImage = loadedImage);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"이미지 로드 중 오류: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task Test()
        {
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                _testExecutionHelper.EnterTestMode();
            });
        }

        [RelayCommand]
        private Task Save(Window window)
        {
            if (_currentInfo == null) return Task.CompletedTask;

            JObject existingParams = _currentInfo.Parameters as JObject ?? new JObject();

            // 자식 클래스에서 TParams 생성
            var paramsObj = CreateParamsFromRois();

            // ★ Hook 3: 저장 전 로그 (ROI 리스트 상태, JSON 확인) ★
            OnBeforeSave(paramsObj);

            var newJson = JObject.FromObject(paramsObj);

            existingParams.Merge(newJson, new JsonMergeSettings
            {
                MergeArrayHandling = MergeArrayHandling.Replace
            });

            _currentInfo.Parameters = existingParams;

            // ★ Hook 4: 저장 후 로그 (최종 JSON 확인) ★
            OnAfterSave(_currentInfo);

            WeakReferenceMessenger.Default.Send(new CloseWindowMessage(true));
            return Task.CompletedTask;
        }

        [RelayCommand]
        private void Close(Window window)
        {
            WeakReferenceMessenger.Default.Send(new CloseWindowMessage(false));
        }

        [RelayCommand]
        private void BackToSettings()
            => _testExecutionHelper.BackToSettingsCommand.Execute(null);

        [RelayCommand]
        private void PreviousResultImage()
            => _testExecutionHelper.PreviousResultImageCommand.Execute(null);

        [RelayCommand]
        private void NextResultImage()
            => _testExecutionHelper.NextResultImageCommand.Execute(null);


        // ========== 4. 추상 메서드 (자식이 구현) ==========
        /// <summary>
        /// ROI ID Prefix 반환 (예: "pm_", "rgb_", "sat_")
        /// </summary>
        protected abstract string GetRoiIdPrefix();

        /// <summary>
        /// ROI Name Prefix 반환 (예: "Pattern ROI", "RGB ROI")
        /// </summary>
        protected abstract string GetRoiNamePrefix();

        /// <summary>
        /// 단일 검사 실행 (자식이 InspectionService 호출)
        /// </summary>
        protected abstract Task<InspectionResponse?> RunSingleInspection(string testImagePath);

        /// <summary>
        /// Rois 컬렉션 → TParams 객체 변환
        /// </summary>
        protected abstract TParams CreateParamsFromRois();

        /// <summary>
        /// TParams 객체 → Rois 컬렉션 파싱
        /// </summary>
        protected abstract void ParseParams(TParams p);


        // ========== 5. 템플릿 메서드 (공통 + 자식 hook) ==========
        public virtual void LoadData(Info info, List<Info>? workList = null)
        {
            _currentInfo = info;
            _workList = workList;

            var p = info.GetParams<TParams>() ?? new TParams();

            // ★ Hook 1: 파싱 전 로그 (원본 JSON 확인) ★
            OnBeforeParse(info, p);

            Rois.Clear();
            ParseParams(p);  // 자식이 구현

            // ★ Hook 2: 파싱 후 로그 (ROI 개수, 내용 확인) ★
            OnAfterParse(p);

            if (Rois.Count > 0) SelectedRoi = Rois[0];

            Task.Run(async () => await LoadReferenceImage());
        }

        [RelayCommand]
        protected virtual async Task RunInspectionAsync()
        {
            if (IsInspectionRunning) return;

            var validImages = _testExecutionHelper.GetValidImages();
            if (validImages.Count == 0)
            {
                MessageBox.Show("검사할 이미지가 없습니다.");
                return;
            }

            if (Rois == null || Rois.Count == 0)
            {
                MessageBox.Show("검사할 ROI 영역이 설정되지 않았습니다.");
                return;
            }

            try
            {
                IsInspectionRunning = true;
                _testExecutionHelper.ClearResultImages();

                int successCount = 0;
                int failCount = 0;

                foreach (var imageItem in validImages)
                {
                    string? testImagePath = await _testExecutionHelper.ConvertToServerPathAsync(
                        imageItem.FilePath, imageItem.FileName);

                    if (testImagePath == null)
                    {
                        failCount++;
                        continue;
                    }

                    // 자식이 구현한 검사 실행
                    var response = await RunSingleInspection(testImagePath);

                    if (response != null)
                    {
                        if (response.FinalResult == "OK") successCount++;
                        else failCount++;

                        if (!string.IsNullOrEmpty(response.ResultImagePath))
                        {
                            var resultBitmap = await _testExecutionHelper.LoadResultImageAsync(
                                response.ResultImagePath);
                            if (resultBitmap != null)
                            {
                                ResultImages.Add(resultBitmap);
                            }
                        }
                    }
                    else
                    {
                        failCount++;
                    }
                }

                _testExecutionHelper.ShowFirstResultImage();

                MessageBox.Show($"검사 완료\n총 {validImages.Count}개\n성공: {successCount}개\n실패: {failCount}개");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"검사 실행 실패: {ex.Message}");
            }
            finally
            {
                IsInspectionRunning = false;
            }
        }

        // ========== Hook 메서드 (자식이 선택적으로 override) ==========

        /// <summary>
        /// LoadData 파싱 전 호출 (원본 JSON 로깅용)
        /// </summary>
        protected virtual void OnBeforeParse(Info info, TParams p) { }

        /// <summary>
        /// ParseParams 후 호출 (파싱된 ROI 개수/내용 로깅용)
        /// </summary>
        protected virtual void OnAfterParse(TParams p) { }

        /// <summary>
        /// Save 시작 시 호출 (저장할 ROI 상태 로깅용)
        /// </summary>
        protected virtual void OnBeforeSave(TParams p) { }

        /// <summary>
        /// Save 완료 시 호출 (최종 JSON 로깅용)
        /// </summary>
        protected virtual void OnAfterSave(Info info) { }

        // ========== 6. 공통 헬퍼 (30줄 제거 × 4 = 120줄) ==========
        
        /// <summary>
        /// 템플릿 이미지 경로 찾기 (Pattern, Sliding 등에서 사용)
        /// - WorkList 또는 DB에서 "image" 타입 Info를 찾아 TemplateImagePath 추출
        /// </summary>
        protected async Task<string?> GetTemplateImagePathAsync()
        {
            if (_currentInfo == null) return null;

            try
            {
                Info? refImageStep = null;

                // 1. WorkList에서 찾기
                if (_workList != null && _workList.Count > 0)
                {
                    refImageStep = _workList.FirstOrDefault(x => x.InspectionType == "image");
                }

                // 2. DB에서 찾기
                if (refImageStep == null)
                {
                    var allSteps = await _infoService.GetInfosByRecipeIdAsync(_currentInfo.RecipeId);
                    refImageStep = allSteps?.FirstOrDefault(x => x.InspectionType == "image");
                }

                // 3. 경로 추출
                if (refImageStep?.Parameters is JObject obj)
                {
                    if (obj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var token))
                        return token.ToString();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Base] 템플릿 경로 탐색 실패: {ex.Message}");
            }

            return null;
        }
        
        protected BitmapImage? LoadBitmapFromPath(string path)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        protected BitmapImage? LoadBitmapFromBytes(byte[] bytes)
        {
            try
            {
                using (var ms = new MemoryStream(bytes))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.StreamSource = ms;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch { return null; }
        }

        protected string GetNextRoiId()
        {
            int max = 0;
            foreach (var item in Rois)
            {
                // TItem이 PatternItem, BrightnessItem 등 어떤 타입이든
                // Roi 속성을 통해 Id 추출
                var id = GetRoiIdFromItem(item);
                if (string.IsNullOrEmpty(id)) continue;

                var digits = new string(id.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out int n) && n > max) 
                    max = n;
            }
            return $"{GetRoiIdPrefix()}{max + 1:00}";
        }

        protected string GetNextRoiName()
        {
            int max = 0;
            foreach (var item in Rois)
            {
                var name = GetRoiNameFromItem(item);
                if (string.IsNullOrEmpty(name)) continue;

                var digits = new string(name.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out int n) && n > max) 
                    max = n;
            }
            return $"{GetRoiNamePrefix()} {max + 1}";
        }

        // 자식 클래스가 필요시 override
        protected virtual string? GetRoiIdFromItem(TItem item)
        {
            // Reflection으로 Roi.Id 가져오기 (기본 구현)
            var roiProp = typeof(TItem).GetProperty("Roi");
            var roiValue = roiProp?.GetValue(item);
            return roiValue?.GetType().GetProperty("Id")?.GetValue(roiValue)?.ToString();
        }

        protected virtual string? GetRoiNameFromItem(TItem item)
        {
            var roiProp = typeof(TItem).GetProperty("Roi");
            var roiValue = roiProp?.GetValue(item);
            return roiValue?.GetType().GetProperty("Name")?.GetValue(roiValue)?.ToString();
        }

        // ========== 7. 생성자 (5줄 제거 × 4 = 20줄) ==========
        protected BaseInspectionViewModel()
        {
            _testExecutionHelper.PropertyChanged += (s, e) =>
            {
                OnPropertyChanged(e.PropertyName);
            };
        }
    }
}
