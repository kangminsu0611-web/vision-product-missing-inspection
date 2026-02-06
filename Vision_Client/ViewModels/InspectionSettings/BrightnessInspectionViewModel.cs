using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using Vision_Client.Models;
using Vision_Client.Services;
using Vision_Client.Helpers;
using CommunityToolkit.Mvvm.Messaging;
using Vision_Client.Common.Messages;
using Vision_Client.Common;

namespace Vision_Client.ViewModels.InspectionSettings
{
    public partial class BrightnessInspectionViewModel : ObservableObject, ITestExecutionViewModel
    {
        private Info? _currentInfo; // 원본 정보 (저장할 때 씀)
        private List<Info>? _workList; // WorkEditViewModel의 WorkList (로컬 메모리)
        private readonly InfoService _infoService = new InfoService();
        private readonly InspectionService _inspectionService = new InspectionService();
        private readonly ImageUploadService _imageUploadService = new ImageUploadService(); // LoadReferenceImage에서 사용
        
        // 테스트 실행 관련 Helper
        private readonly TestExecutionHelper _testExecutionHelper = new TestExecutionHelper();

        // [화면 바인딩용 속성들]
        [ObservableProperty]
        private BitmapSource? _displayImage;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(TotalRoisCount))]
        private ObservableCollection<BrightnessItem> _rois = new();

        [ObservableProperty] private BrightnessItem? _selectedRoi;

        public string TotalRoisCount => $"Total: {Rois.Count}";

        // 테스트 실행 관련 속성들 (Helper 위임)
        public bool IsResultViewMode
        {
            get => _testExecutionHelper.IsResultViewMode;
            set => _testExecutionHelper.IsResultViewMode = value;
        }

        public ObservableCollection<TestExecutionHelper.ImageItem> ImageList => _testExecutionHelper.ImageList;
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

        public ObservableCollection<BitmapSource> ResultImages => _testExecutionHelper.ResultImages;
        public int CurrentResultImageIndex
        {
            get => _testExecutionHelper.CurrentResultImageIndex;
            set => _testExecutionHelper.CurrentResultImageIndex = value;
        }

        [RelayCommand]
        private void BackToSettings()
        {
            _testExecutionHelper.BackToSettingsCommand.Execute(null);
        }

        [RelayCommand]
        private void PreviousResultImage()
        {
            _testExecutionHelper.PreviousResultImageCommand.Execute(null);
        }

        [RelayCommand]
        private void NextResultImage()
        {
            _testExecutionHelper.NextResultImageCommand.Execute(null);
        }

        /// <summary>
        /// 테스트 실행 - 명암 검사 실행
        /// </summary>
        [RelayCommand]
        private async Task RunInspectionAsync()
        {
            if (IsInspectionRunning)
            {
                return;
            }

            // 이미지 목록 확인
            var validImages = _testExecutionHelper.GetValidImages();
            if (validImages.Count == 0)
            {
                MessageBox.Show("검사할 이미지가 없습니다. 이미지를 추가해주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // ROI 확인
            if (Rois == null || Rois.Count == 0)
            {
                MessageBox.Show("검사할 ROI 영역이 설정되지왔습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                IsInspectionRunning = true;

                // ROI 설정값을 ROISetting 리스트로 변환
                var roiSettings = new List<ROISetting>();
                foreach (var brightnessItem in Rois)
                {
                    if (brightnessItem.Roi == null) continue;

                    var roiSetting = new ROISetting
                    {
                        Name = brightnessItem.Roi.Name ?? $"ROI_{roiSettings.Count + 1}",
                        X = brightnessItem.Roi.X,
                        Y = brightnessItem.Roi.Y,
                        Width = brightnessItem.Roi.W,
                        Height = brightnessItem.Roi.H,
                        InspectionType = "Brightness",
                        RgbMin = brightnessItem.RgbMin,
                        RgbMax = brightnessItem.RgbMax,
                        IsSelected = true
                    };
                    roiSettings.Add(roiSetting);
                }

                // 결과 이미지 목록 초기화
                _testExecutionHelper.ClearResultImages();

                // 모든 이미지 검사
                int successCount = 0;
                int failCount = 0;
                
                foreach (var imageItem in validImages)
                {
                    // 로컬 이미지 경로를 서버 경로로 변환
                    if (string.IsNullOrEmpty(imageItem.FilePath) || string.IsNullOrEmpty(imageItem.FileName))
                    {
                        failCount++;
                        continue;
                    }
                    
                    string? testImagePath = await _testExecutionHelper.ConvertToServerPathAsync(imageItem.FilePath, imageItem.FileName);
                    if (testImagePath == null)
                    {
                        failCount++;
                        continue;
                    }

                    // 명암 검사 실행
                    var response = await _inspectionService.RunBrightnessInspectionAsync(
                        testImagePath: testImagePath,
                        roiSettings: roiSettings,
                        inspectionId: _currentInfo?.Id ?? 1
                    );

                    if (response != null)
                    {
                        if (response.FinalResult == "OK")
                            successCount++;
                        else
                            failCount++;
                        
                        // 결과 이미지가 있으면 로드하여 결과 이미지 목록에 추가
                        if (!string.IsNullOrEmpty(response.ResultImagePath))
                        {
                            var resultBitmap = await _testExecutionHelper.LoadResultImageAsync(response.ResultImagePath);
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
                
                // 첫 번째 결과 이미지 표시
                _testExecutionHelper.ShowFirstResultImage();
                
                // 검사 완료 메시지
                MessageBox.Show($"검사 완료\n총 {validImages.Count}개 이미지 검사\n성공: {successCount}개\n실패: {failCount}개\n결과 이미지: {ResultImages.Count}개", 
                    "검사 완료", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"검사 실행 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsInspectionRunning = false;
            }
        }

        // ImageItem은 TestExecutionHelper에 정의됨

        // ROI 아이템을 감싸는 뷰모델 (필요 시 확장)
        public class RoiItemViewModel : ObservableObject
        {
            public RoiData? Roi { get; set; }
        }

        public BrightnessInspectionViewModel()
        {
            // Helper의 PropertyChanged 이벤트를 ViewModel에 전파
            _testExecutionHelper.PropertyChanged += (s, e) =>
            {
                OnPropertyChanged(e.PropertyName);
            };
        }

        // ---------------------------------------------------------------------
        // [1] 이미지 불러오기 (Local & Server)
        // ---------------------------------------------------------------------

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
                    bitmap.CacheOption = BitmapCacheOption.OnLoad; // 로드 후 파일 잠금 해제
                    bitmap.EndInit();
                    bitmap.Freeze(); // UI 스레드 접근 허용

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

                // 1. 우선순위: WorkList(로컬 메모리)에서 찾기
                if (_workList != null && _workList.Count > 0)
                {
                    refImageStep = _workList.FirstOrDefault(x => x.InspectionType == "image");
                }

                // 2. WorkList에 없으면 DB에서 가져오기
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
                else
                {
                    // 하위 호환성: 내 정보에서 찾기
                    if (_currentInfo.Parameters is JObject selfObj)
                    {
                        if (selfObj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var sToken))
                            serverPath = sToken.ToString();
                        if (selfObj.TryGetValue("TemplateImageLocalPath", StringComparison.OrdinalIgnoreCase, out var lToken))
                            localPath = lToken.ToString();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Error] 경로 탐색 실패: {ex.Message}");
            }

            if (string.IsNullOrWhiteSpace(serverPath) && string.IsNullOrWhiteSpace(localPath))
            {
                return; // 조용히 종료 (아직 설정 안 된 경우)
            }

            try
            {
                BitmapSource? loadedImage = null;

                // Priority 1: Local File
                if (!string.IsNullOrWhiteSpace(localPath) && File.Exists(localPath))
                {
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        loadedImage = LoadBitmapFromPath(localPath);
                    });
                }
                // Priority 2: Server Download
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

        // ---------------------------------------------------------------------
        // [2] 데이터 로드 (DB -> ViewModel)
        // ---------------------------------------------------------------------
        public void LoadData(Info info, List<Info>? workList = null)
        {
            _currentInfo = info;
            _workList = workList; // WorkEditViewModel의 WorkList 전달

            // JSON 파싱
            var p = info.GetParams<BrightnessParams>();
            Console.WriteLine("로드된 파라미터: " + info.Parameters?.ToString(Formatting.None));

            if (p == null)
            {
                // JArray나 다른 형식이면 호환성 처리
                if (info.Parameters != null && info.Parameters.Type == JTokenType.Array)
                {
                    var list = info.Parameters.ToObject<List<BrightnessItem>>() ?? new List<BrightnessItem>();
                    p = new BrightnessParams { RoiList = list };
                }
                else
                {
                    p = new BrightnessParams();
                }
            }
            else if (p.RoiList == null)
            {
                p.RoiList = new List<BrightnessItem>();
            }

            Rois.Clear();
            if (p.RoiList != null && p.RoiList.Count > 0)
            {
                foreach (var brightness in p.RoiList)
                {
                    if (brightness.Roi == null) brightness.Roi = new RoiData();

                    // ID/Name 없으면 자동 부여
                    if (string.IsNullOrWhiteSpace(brightness.Roi.Id)) brightness.Roi.Id = GetNextRoiId();
                    if (string.IsNullOrWhiteSpace(brightness.Roi.Name)) brightness.Roi.Name = GetNextRoiName();

                    Rois.Add(brightness);
                }
            }

            if (Rois.Count > 0) SelectedRoi = Rois[0];

            // 이미지 로드 시작
            Task.Run(async () => await LoadReferenceImage());
        }

        // ---------------------------------------------------------------------
        // [3] ROI 관리 (추가/삭제/ID생성)
        // ---------------------------------------------------------------------

        // [New] 마우스 드래그로 ROI 추가 (View에서 호출)
        public void AddNewRoiFromDrag(int x, int y, int w, int h)
        {
            if (w <= 0 || h <= 0) return;

            var newRoi = new BrightnessItem
            {
                Roi = new RoiData
                {
                    Id = GetNextRoiId(),
                    Name = GetNextRoiName(),
                    X = x,
                    Y = y,
                    W = w,
                    H = h
                },
                RgbMin = 0.0,
                RgbMax = 60.0
            };

            Rois.Add(newRoi);
            SelectedRoi = newRoi;
            Console.WriteLine($"[ViewModel] ROI Added: {x},{y} {w}x{h}");
        }

        [RelayCommand]
        private void AddRoi()
        {
            // 버튼으로 추가 시 기본 위치(0,0)에 생성
            AddNewRoiFromDrag(50, 50, 200, 200);
        }

        [RelayCommand]
        private void RemoveRoi()
        {
            if (SelectedRoi != null)
            {
                Rois.Remove(SelectedRoi);
                SelectedRoi = Rois.FirstOrDefault()!; // null이면 빈 컬렉션이므로 안전
            }
        }

        private string GetNextRoiId()
        {
            int max = 0;
            foreach (var item in Rois)
            {
                var id = item?.Roi?.Id;
                if (string.IsNullOrEmpty(id)) continue;

                // 숫자 추출 (rgb_01 -> 1)
                var digits = new string(id.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out int n))
                {
                    if (n > max) max = n;
                }
            }
            return $"rgb_{max + 1:00}";
        }

        private string GetNextRoiName()
        {
            // ID와 동일한 로직으로 카운팅
            int max = 0;
            foreach (var item in Rois)
            {
                var name = item?.Roi?.Name;
                if (string.IsNullOrEmpty(name)) continue;

                var digits = new string(name.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out int n))
                {
                    if (n > max) max = n;
                }
            }
            return $"RGB ROI {max + 1}";
        }

        // ---------------------------------------------------------------------
        // [4] 저장 및 닫기
        // ---------------------------------------------------------------------
        [RelayCommand]
        private Task Save(Window window)
        {
            if (_currentInfo == null) return Task.CompletedTask;

            JObject existingParams = _currentInfo.Parameters as JObject ?? new JObject();

            // 1. 현재 ROI 리스트 저장
            var brightnessParams = new BrightnessParams
            {
                RoiList = Rois.ToList()
            };

            var newJson = JObject.FromObject(brightnessParams);

            // 2. 기존 데이터와 병합 (이미지 경로 등 유지)
            existingParams.Merge(newJson, new JsonMergeSettings
            {
                MergeArrayHandling = MergeArrayHandling.Replace
            });

            _currentInfo.Parameters = existingParams;

            // Console.WriteLine("저장할 JSON: " + _currentInfo.Parameters);
            WeakReferenceMessenger.Default.Send(new CloseWindowMessage(true));
            return Task.CompletedTask;
        }

        [RelayCommand]
        private void Close(Window window)
        {
            WeakReferenceMessenger.Default.Send(new CloseWindowMessage(false));
        }

        // ---------------------------------------------------------------------
        // [5] 테스트 실행 (Vision Engine 연동)
        // ---------------------------------------------------------------------
        [RelayCommand]
        private async Task Test()
        {
            // 결과 뷰 모드로 전환 (별도 창 대신 기존 창 내에서 전환)
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                _testExecutionHelper.EnterTestMode();
            });
        }

        // ---------------------------------------------------------------------
        // [Helpers] 이미지 로드 유틸
        // ---------------------------------------------------------------------
        private BitmapImage? LoadBitmapFromPath(string path)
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

        private BitmapImage? LoadBitmapFromBytes(byte[] bytes)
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
    }
}