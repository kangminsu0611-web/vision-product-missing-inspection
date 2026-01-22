using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Vision_Client.Common.Messages;
using System.Windows.Data;
using Vision_Client.Models;
using Vision_Client.Services;
using Vision_Client.ViewModels.InspectionSettings;
using Vision_Client.Views.InspectionWindows;
using System.Windows.Media.Imaging;
using System.IO;
using System.Net.Http;
using Newtonsoft.Json;
using Vision_Client.Common;
using Microsoft.Win32;
using Vision_Client.Views.Windows.InspectionWindows;

namespace Vision_Client.ViewModels
{
    public partial class WorkEditViewModel : ObservableObject
    {
        private readonly InfoService _infoService = new InfoService();
        private readonly ImageUploadService _imageUploadService = new ImageUploadService();
        private readonly InspectionService _inspectionService = new InspectionService();

        [ObservableProperty]
        private ObservableCollection<Info> _workList = new();

        private ICollectionView _workListView;
        public ICollectionView WorkListView => _workListView ??= CollectionViewSource.GetDefaultView(WorkList);

        [ObservableProperty]
        private string _selectedCamera;

        [ObservableProperty]
        private string _currentModelName;

        [ObservableProperty]
        private string _currentRecipeName;

        [ObservableProperty]
        private int _currentCameraId;

        [ObservableProperty]
        private int _currentInspectionId;

        /// <summary>
        /// 작업 수정 화면에 표시할 기준 이미지 (서버에서 다운로드)
        /// </summary>
        [ObservableProperty]
        private BitmapSource? _referenceImage;

        /// <summary>
        /// 테스트 실행 결과 이미지 (검사 결과 표시용)
        /// </summary>
        [ObservableProperty]
        private BitmapSource? _resultImage;

        /// <summary>
        /// 최종 검사 결과 (OK/NG)
        /// </summary>
        [ObservableProperty]
        private string _testResult = "";

        /// <summary>
        /// 테스트 실행 중 여부
        /// </summary>
        [ObservableProperty]
        private bool _isTesting = false;

        /// <summary>
        /// 테스트 로그 메시지
        /// </summary>
        [ObservableProperty]
        private ObservableCollection<string> _testLogs = new();

        /// <summary>
        /// 테스트에 사용할 이미지 경로 (사용자가 선택하거나 촬영한 이미지)
        /// </summary>
        [ObservableProperty]
        private string? _testImagePath;

        /// <summary>
        /// 테스트 이미지가 설정되었는지 여부
        /// </summary>
        [ObservableProperty]
        private bool _hasTestImage;

        /// <summary>
        /// 테스트 이미지 파일명 (UI 표시용)
        /// </summary>
        [ObservableProperty]
        private string _testImageName = "";

        /// <summary>
        /// 테스트용 이미지 (사용자가 불러오거나 촬영한 이미지)
        /// </summary>
        [ObservableProperty]
        private BitmapSource? _testImage;

        private ProductModel _currentModel;
        private Recipe _currentRecipe;

        public WorkEditViewModel()
        {
            SelectedCamera = "CAM 01";
            _workListView = CollectionViewSource.GetDefaultView(WorkList);
            _workListView.Filter = CameraFilter;
        }

        partial void OnSelectedCameraChanged(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                CurrentCameraId = 0;
            }
            else
            {
                var digits = new string(value.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out int camId)) CurrentCameraId = camId;
                else CurrentCameraId = 0;
            }

            WorkListView?.Refresh();
        }

        private bool CameraFilter(object obj)
        {
            if (obj is not Info info) return false;
            if (CurrentCameraId == 0) return true;
            return info.CameraId == CurrentCameraId;
        }

        public async Task LoadDataAsync(ProductModel model, Recipe recipe)
        {
            _currentModel = model;
            _currentRecipe = recipe;
            CurrentModelName = model.Name;
            CurrentRecipeName = recipe.Name;

            WorkList.Clear();
            _removedInfos.Clear();

            try
            {
                var infos = await _infoService.GetInfosByRecipeIdAsync(recipe.Id);

                // 서버에서 받은 데이터 로그
                System.Diagnostics.Debug.WriteLine($"[LoadDataAsync] total infos from DB: {infos?.Count ?? 0}");

                // 기억: 서버의 최대 Id는 UI 표시 용도로만 참고할 수 있지만
                // 동시성 문제 때문에 클라이언트에서 양수 Id를 미리 할당하지 않도록 함.
                if (infos != null && infos.Count > 0)
                {
                    CurrentInspectionId = infos.Max(i => i.Id);
                }
                else
                {
                    CurrentInspectionId = 0;
                }

                // 카메라별로 인덱스를 1부터 재정렬해서 WorkList에 추가
                if (infos != null && infos.Count > 0)
                {
                    var grouped = infos
                        .GroupBy(x => x.CameraId)
                        .OrderBy(g => g.Key);

                    foreach (var grp in grouped)
                    {
                        int idx = 1;
                        var ordered = grp.OrderBy(i => i.InspectionIndex == 0 ? int.MaxValue : i.InspectionIndex)
                                         .ThenBy(i => i.Id);
                        foreach (var info in ordered)
                        {
                            info.InspectionIndex = idx++;
                            WorkList.Add(info);
                        }
                    }
                }

                // [새 기능] 기준 이미지 자동 로드
                // WorkList에서 InspectionType == "image"인 항목을 찾아 서버 경로를 가져옴
                await LoadReferenceImageAsync();

                WorkListView.Refresh();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"데이터 로드 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// WorkList에서 "image" 타입 Info를 찾아 서버 이미지를 다운로드하여 ReferenceImage에 설정
        /// </summary>
        private async Task LoadReferenceImageAsync()
        {
            try
            {
                // WorkList에서 InspectionType == "image" 찾기
                var imageInfo = WorkList.FirstOrDefault(i => i.InspectionType == "image");
                if (imageInfo == null)
                {
                    System.Diagnostics.Debug.WriteLine("[LoadReferenceImage] 기준 이미지 설정 단계가 없습니다.");
                    ReferenceImage = null;
                    return;
                }

                // Parameters에서 ReferenceImageParams 추출
                var refParams = imageInfo.GetParams<ReferenceImageParams>();
                if (refParams == null || string.IsNullOrWhiteSpace(refParams.TemplateImagePath))
                {
                    System.Diagnostics.Debug.WriteLine("[LoadReferenceImage] 기준 이미지 경로가 설정되지 않았습니다.");
                    ReferenceImage = null;
                    return;
                }

                // 로컬 경로 우선 확인
                if (!string.IsNullOrWhiteSpace(refParams.TemplateImageLocalPath) && 
                    File.Exists(refParams.TemplateImageLocalPath))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(refParams.TemplateImageLocalPath, UriKind.Absolute);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    ReferenceImage = bitmap;
                    System.Diagnostics.Debug.WriteLine($"[LoadReferenceImage] 로컬에서 로드: {refParams.TemplateImageLocalPath}");
                    return;
                }

                // 서버에서 다운로드
                var imageBytes = await _imageUploadService.DownloadImageAsync(refParams.TemplateImagePath);
                if (imageBytes == null || imageBytes.Length == 0)
                {
                    System.Diagnostics.Debug.WriteLine($"[LoadReferenceImage] 서버 다운로드 실패: {refParams.TemplateImagePath}");
                    ReferenceImage = null;
                    return;
                }

                // 바이트 → BitmapImage
                using (var ms = new MemoryStream(imageBytes))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = ms;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    ReferenceImage = bitmap;
                }

                System.Diagnostics.Debug.WriteLine($"[LoadReferenceImage] 서버에서 로드 성공: {refParams.TemplateImagePath}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[LoadReferenceImage] 오류: {ex.Message}");
                ReferenceImage = null;
            }
        }

        // Helper: 동일 검사 타입 개수 계산 (카메라 필터 적용)
        private int CountExistingOfType(string inspectionType)
        {
            if (CurrentCameraId == 0)
            {
                return WorkList.Count(w => w.InspectionType == inspectionType);
            }
            else
            {
                return WorkList.Count(w => w.InspectionType == inspectionType && w.CameraId == CurrentCameraId);
            }
        }

        [RelayCommand]
        private void AddTool(string InspectionType)
        {
            if (string.IsNullOrEmpty(InspectionType)) return;
            if (_currentRecipe == null)
            {
                MessageBox.Show("레시피 정보가 없습니다.");
                return;
            }

            // 동일 타입(선택된 카메라 기준)의 개수를 세어 이름 뒤에 숫자 붙임
            int count = CountExistingOfType(InspectionType);
            string baseName = GetNameByType(InspectionType);
            string numberedName = $"{baseName}{count + 1}";

            // 새 항목은 서버 저장 전까지 Id = 0 으로 둠 (서버가 생성 시 Id 발급)
            var newInfo = new Info
            {
                Id = 0, // 서버에서 생성되면 실제 Id로 바뀜
                RecipeId = _currentRecipe.Id,
                InspectionIndex = GetNextIndexForCamera(CurrentCameraId),
                Name = numberedName,
                InspectionType = InspectionType,
                CameraId = CurrentCameraId
            };

            switch (InspectionType)
            {
                case "image":
                    newInfo.SetParams(new ReferenceImageParams());
                    break;
                case "Pattern":
                    newInfo.SetParams(new PatternParams());
                    break;
                case "Brightness":
                    newInfo.SetParams(new BrightnessParams());
                    break;
                case "Sliding":
                    newInfo.SetParams(new SlidingParams());
                    break;
                case "Save":
                    newInfo.SetParams(new SaveParams());
                    break;
                case "test":
                    newInfo.SetParams(new TestParams());
                    break;
                case "image_alignment":
                    newInfo.SetParams(new ImageAlignmentParams());
                    break;
            }

            WorkList.Add(newInfo);
            WorkListView.Refresh();
        }

        // 현재 선택된 카메라에서 다음 인덱스 계산 (카메라별 1부터 연속)
        private int GetNextIndexForCamera(int cameraId)
        {
            var sameCam = WorkList.Where(w => w.CameraId == cameraId).ToList();
            if (!sameCam.Any()) return 1;
            return sameCam.Max(x => x.InspectionIndex) + 1;
        }

        // 삭제 추적 (Save 항목 외)
        private readonly List<Info> _removedInfos = new();

        [RelayCommand]
        private async Task RemoveStep(Info info)
        {
            if (info == null || !WorkList.Contains(info)) return;

            // 삭제 확인
            var result = MessageBox.Show(
                $"'{info.Name ?? info.InspectionType}' 항목을 삭제하시겠습니까?",
                "삭제 확인",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            // 서버에 저장된 항목(Id > 0)만 즉시 DB에서 삭제
            if (info.Id > 0)
            {
                bool deleteSuccess = await _infoService.DeleteInfoAsync(info.Id);
                if (!deleteSuccess)
                {
                    MessageBox.Show(
                        $"항목 삭제에 실패했습니다.\n\n항목: {info.Name ?? info.InspectionType}",
                        "오류",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }
            }

            // 리스트에서 제거
            WorkList.Remove(info);

            ReorderIndexesPerCamera();
            WorkListView.Refresh();
        }

        private void ReorderIndexesPerCamera()
        {
            // UI에 표시된 순서대로 InspectionIndex 재정렬
            var grouped = WorkList.GroupBy(i => i.CameraId);
            foreach (var grp in grouped)
            {
                int idx = 1;
                // WorkList의 순서를 유지하면서 같은 카메라 그룹 내에서만 재정렬
                foreach (var info in WorkList.Where(i => i.CameraId == grp.Key))
                {
                    info.InspectionIndex = idx++;
                }
            }
        }

        [RelayCommand]
        private async Task OpenSettings(Info info)
        {
            if (info == null) return;

            if (info.InspectionType == "Pattern")
            {
                try
                {
                    var vm = new PatternInspectionViewModel();
                    vm.LoadData(info, WorkList.ToList()); // WorkList 전달
                    Console.WriteLine("[Debug] PatternInspectionViewModel 데이터 로드 완료.");
                    var window = new PatternInspection();
                    window.DataContext = vm;

                    bool? result = window.ShowDialog();

                    Console.WriteLine($"[Debug] PatternInspection 창 닫힘. 결과: {result}");
                    if (result == true)
                    {
                        if (WorkListView != null)
                        {
                            WorkListView?.Refresh();
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine("[Warn] WorkListView가 null이라 새로고침을 못했습니다.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Warn] 화면 갱신 중 무시된 에러: {ex.Message}");
                }
            }
            else if (info.InspectionType == "Brightness")
            {
                try
                {
                    var vm = new BrightnessInspectionViewModel();
                    vm.LoadData(info, WorkList.ToList()); // WorkList 전달
                    Console.WriteLine("[Debug] BrightnessInspectionViewModel 데이터 로드 완료.");
                    var window = new BrightnessInspection();
                    window.DataContext = vm;

                    bool? result = window.ShowDialog();

                    Console.WriteLine($"[Debug] BrightnessInspection 창 닫힘. 결과: {result}");
                    if (result == true)
                    {
                        if (WorkListView != null)
                        {
                            WorkListView?.Refresh();
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine("[Warn] WorkListView가 null이라 새로고침을 못했습니다.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Warn] 화면 갱신 중 무시된 에러: {ex.Message}");
                }
            }
            else if (info.InspectionType == "Brightness")
            {
                try
                {
                    var vm = new BrightnessInspectionViewModel();
                    vm.LoadData(info, WorkList.ToList()); // WorkList 전달
                    Console.WriteLine("[Debug] BrightnessInspectionViewModel 데이터 로드 완료.");
                    var window = new BrightnessInspection();
                    window.DataContext = vm;

                    bool? result = window.ShowDialog();

                    Console.WriteLine($"[Debug] BrightnessInspection 창 닫힘. 결과: {result}");
                    if (result == true)
                    {
                        if (WorkListView != null)
                        {
                            WorkListView?.Refresh();
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine("[Warn] WorkListView가 null이라 새로고침을 못했습니다.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Warn] 화면 갱신 중 무시된 에러: {ex.Message}");
                }
            }
            else if (info.InspectionType == "Brightness")
            {
                try
                {
                    var vm = new BrightnessInspectionViewModel();
                    vm.LoadData(info, WorkList.ToList()); // WorkList 전달
                    Console.WriteLine("[Debug] BrightnessInspectionViewModel 데이터 로드 완료.");
                    var window = new BrightnessInspection();
                    window.DataContext = vm;

                    bool? result = window.ShowDialog();

                    Console.WriteLine($"[Debug] BrightnessInspection 창 닫힘. 결과: {result}");
                    if (result == true)
                    {
                        if (WorkListView != null)
                        {
                            WorkListView?.Refresh();
                        }
                        else
                        {
                            // 디버깅용 로그 (나중에 원인을 찾기 위해)
                            System.Diagnostics.Debug.WriteLine("[Warn] WorkListView가 null이라 새로고침을 못했습니다.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    // MessageBox.Show($"패턴 검사 설정 열기 실패: {ex.Message}");
                    System.Diagnostics.Debug.WriteLine($"[Warn] 화면 갱신 중 무시된 에러: {ex.Message}");
                }
            }
            else if (info.InspectionType == "Brightness")
            {
                try
                {
                    var vm = new BrightnessInspectionViewModel();
                    vm.LoadData(info, WorkList.ToList()); // WorkList 전달
                    Console.WriteLine("[Debug] BrightnessInspectionViewModel 데이터 로드 완료.");
                    var window = new BrightnessInspection();
                    window.DataContext = vm;

                    bool? result = window.ShowDialog();

                    Console.WriteLine($"[Debug] BrightnessInspection 창 닫힘. 결과: {result}");
                    if (result == true)
                    {
                        // [수정] WorkListView가 null인지 확인 후 실행
                        if (WorkListView != null)
                        {
                            WorkListView?.Refresh();
                        }
                        else
                        {
                            // 디버깅용 로그 (나중에 원인을 찾기 위해)
                            System.Diagnostics.Debug.WriteLine("[Warn] WorkListView가 null이라 새로고침을 못했습니다.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    // MessageBox.Show($"명암 검사 설정 열기 실패: {ex.Message}");
                    System.Diagnostics.Debug.WriteLine($"[Warn] 화면 갱신 중 무시된 에러: {ex.Message}");
                }
            }
            else if (info.InspectionType == "Sliding")
            {
                try
                {
                    var vm = new SlidingInspectionViewModel();
                    vm.LoadData(info, WorkList.ToList());
                    Console.WriteLine("[Debug] SlidingInspectionViewModel 데이터 로드 완료.");
                    var window = new SlidingInspection(vm);

                    bool? result = window.ShowDialog();

                    Console.WriteLine($"[Debug] SlidingInspection 창 닫힘. 결과: {result}");
                    if (result == true)
                    {
                        if (WorkListView != null)
                        {
                            WorkListView?.Refresh();
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine("[Warn] WorkListView가 null이라 새로고침을 못했습니다.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Warn] 슬라이딩 검사 설정 열기 실패: {ex.Message}");
                }
            }
            else if (info.InspectionType == "Save")
            // Save 설정 창 열기
            {
                try
                {
                    var vm = new SaveInspectionViewModel();
                    vm.LoadData(info);
                    Console.WriteLine("[Debug] SaveInspectionViewModel 데이터 로드 완료.");
                    var window = new SaveInspection();
                    window.DataContext = vm;

                    bool? result = window.ShowDialog();

                    Console.WriteLine($"[Debug] SaveInspection 창 닫힘. 결과: {result}");
                    
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"결과 출력 설정 열기 실패: {ex.Message}");
                }
            }
            else if (info.InspectionType == "image")
            {
                try
                {
                    // 카메라 서비스를 MainViewModel의 SharedCameraService에서 가져와서 전달
                    var vm = new ReferenceImageViewModel(MainViewModel.SharedCameraService);
                    vm.LoadData(info, CurrentModelName, CurrentRecipeName);

                    var window = new ReferenceImageWindow();
                    window.DataContext = vm;

                    bool? result = window.ShowDialog();

                    if (result == true)
                    {
                        WorkListView?.Refresh();
                        // 기준 이미지 변경 및 저장 후 이미지 영역 업데이트 (로컬에서 이미지 불러오기)
                        await LoadReferenceImageAsync();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"기준 이미지 설정 열기 실패: {ex.Message}");
                }
            }
            else if (info.InspectionType == "test")
            {
                MessageBox.Show("검사 실행 항목은 별도 설정이 필요하지 않습니다.\nRecipe의 Pattern 및 Brightness 설정을 사용합니다.", 
                    "알림", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else if (info.InspectionType == "image_alignment")
            {
                try
                {
                    var vm = new ImageAlignmentViewModel();
                    vm.LoadData(info, WorkList.ToList());
                    Console.WriteLine("[Debug] ImageAlignmentViewModel 데이터 로드 완료.");
                    var window = new ImageAlignment(vm);

                    bool? result = window.ShowDialog();

                    Console.WriteLine($"[Debug] ImageAlignment 창 닫힘. 결과: {result}");
                    if (result == true)
                    {
                        if (WorkListView != null)
                        {
                            WorkListView?.Refresh();
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine("[Warn] WorkListView가 null이라 새로고침을 못했습니다.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Warn] 화면 갱신 중 무시된 에러: {ex.Message}");
                }
            }
        }

        [RelayCommand]
        private async Task Save(Window window)
        {
            if (_currentRecipe == null)
            {
                MessageBox.Show("레시피 정보가 없습니다.");
                return;
            }

            try
            {
                // 저장 전에 모든 항목의 InspectionIndex를 올바르게 재정렬
                ReorderIndexesPerCamera();

                // Save 항목도 포함하여 모든 항목의 InspectionIndex를 업데이트
                // Save 항목은 이미 DB에 저장되어 있지만, InspectionIndex가 업데이트되지 않았을 수 있음
                var allInfosToSave = WorkList.ToList();
                var (success, failedDeletes) = await _infoService.SaveAllAsync(_currentRecipe.Id, allInfosToSave, new List<Info>());
                if (success)
                {
                    // 저장 후 서버에서 재조회하여 정확한 Id/Index 반영
                    await LoadDataAsync(_currentModel, _currentRecipe);
                    
                    // 삭제 실패한 항목이 있으면 알림 (현재는 발생하지 않지만 예외 처리용)
                    if (failedDeletes.Count > 0)
                    {
                        string failedNames = string.Join(", ", failedDeletes.Select(f => f.Name ?? f.InspectionType));
                        MessageBox.Show($"일부 항목 삭제에 실패했습니다:\n{failedNames}\n\n다시 시도해주세요.", 
                            "경고", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    else
                    {
                        MessageBox.Show("저장이 완료되었습니다.");
                        window?.Close();
                    }
                }
                else
                {
                    MessageBox.Show("저장 중 오류가 발생했습니다.");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"저장 실패: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task Close(Window window)
        {
            if (window == null) return;

            if (MessageBox.Show("저장 후 닫으시겠습니까?", "경고", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            {
                await Save(window);
            }
            else
            {
                window?.Close();
            }
        }
        private string GetNameByType(string type)
        {
            return type switch
            {
                "Camera" => "카메라 촬영",
                "image" => "기준 이미지 설정",
                "test" => "검사 실행",
                "Brightness" => "명도 검사",
                "Measure" => "치수 측정",
                "Pattern" => "패턴 매칭",
                "Save" => "결과 출력",
                "image_alignment" => "위치 보정",
                "Sliding" => "슬라이딩 검사",
                _ => "알 수 없음"
            };
        }









        partial void OnTestImagePathChanged(string? value)
        {
            HasTestImage = !string.IsNullOrWhiteSpace(value);
            TestImageName = HasTestImage ? Path.GetFileName(value) : "";
        }

        /// <summary>
        /// 파일에서 테스트 이미지 불러오기
        /// </summary>
        [RelayCommand]
        private void LoadTestImage()
        {
            try
            {
                var dialog = new OpenFileDialog
                {
                    Title = "테스트 이미지 선택",
                    Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp|모든 파일|*.*",
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
                };

                if (dialog.ShowDialog() == true)
                {
                    TestImagePath = dialog.FileName;

                    // 이미지 로드하여 미리보기
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(TestImagePath, UriKind.Absolute);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();

                    TestImage = bitmap;
                    ResultImage = null; // 기존 결과 이미지 초기화
                    TestResult = ""; // 결과 초기화

                    AddTestLog($"테스트 이미지 로드: {TestImageName}");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"이미지 로드 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                AddTestLog($"[오류] 이미지 로드 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 카메라로 테스트 이미지 촬영
        /// </summary>
        [RelayCommand]
        private async Task CaptureTestImage()
        {
            try
            {
                var cameraService = MainViewModel.SharedCameraService;
                if (cameraService == null || !cameraService.IsConnected)
                {
                    MessageBox.Show("카메라가 연결되어 있지 않습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    AddTestLog("[오류] 카메라 연결 안됨");
                    return;
                }

                AddTestLog("카메라 촬영 중...");

                // TaskCompletionSource를 사용하여 비동기 촬영 대기
                var tcs = new TaskCompletionSource<BitmapSource?>();
                
                void OnFrameCaptured(object? sender, VisionSystem.Models.Frame.VisionFrame frame)
                {
                    try
                    {
                        if (frame?.DisplayImage != null)
                        {
                            // UI 스레드에서 Freeze 처리
                            Application.Current.Dispatcher.Invoke(() =>
                            {
                                if (frame.DisplayImage.CanFreeze && !frame.DisplayImage.IsFrozen)
                                {
                                    frame.DisplayImage.Freeze();
                                }
                                tcs.TrySetResult(frame.DisplayImage);
                            });
                        }
                        else
                        {
                            tcs.TrySetResult(null);
                        }
                    }
                    catch (Exception ex)
                    {
                        tcs.TrySetException(ex);
                    }
                }

                // 이벤트 구독
                cameraService.FrameCaptured += OnFrameCaptured;

                try
                {
                    // 촬영 트리거
                    await cameraService.TriggerOnceAsync();

                    // 타임아웃 5초
                    var capturedImage = await Task.WhenAny(tcs.Task, Task.Delay(5000)) == tcs.Task 
                        ? await tcs.Task 
                        : null;

                    if (capturedImage == null)
                    {
                        MessageBox.Show("카메라 촬영에 실패했거나 타임아웃되었습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                        AddTestLog("[오류] 카메라 촬영 실패/타임아웃");
                        return;
                    }

                    // 임시 파일로 저장
                    string tempFolder = Path.Combine(Path.GetTempPath(), "VisionTest");
                    Directory.CreateDirectory(tempFolder);
                    string tempFileName = $"test_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                    string tempFilePath = Path.Combine(tempFolder, tempFileName);

                    // BitmapSource를 파일로 저장
                    using (var fileStream = new FileStream(tempFilePath, FileMode.Create))
                    {
                        var encoder = new PngBitmapEncoder();
                        encoder.Frames.Add(BitmapFrame.Create(capturedImage));
                        encoder.Save(fileStream);
                    }

                    TestImagePath = tempFilePath;
                    TestImage = capturedImage;
                    ResultImage = null; // 기존 결과 이미지 초기화
                    TestResult = ""; // 결과 초기화

                    AddTestLog($"카메라 촬영 완료: {TestImageName}");
                }
                finally
                {
                    // 이벤트 구독 해제
                    cameraService.FrameCaptured -= OnFrameCaptured;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"카메라 촬영 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                AddTestLog($"[오류] 카메라 촬영 실패: {ex.Message}");
            }
        }

        private readonly RunService _runService = new RunService();

        /// <summary>
        /// 전체 테스트 실행 (RunService를 통해 백엔드에서 Pattern + Brightness 검사 실행)
        /// </summary>
        [RelayCommand]
        private async Task RunFullTest()
        {
            if (IsTesting)
            {
                MessageBox.Show("이미 테스트가 실행 중입니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (_currentRecipe == null)
            {
                MessageBox.Show("레시피 정보가 없습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                IsTesting = true;
                TestLogs.Clear();
                AddTestLog("=== 전체 테스트 시작 ===");

                // 1. 테스트 이미지 경로 결정 (사용자가 선택한 이미지 우선, 없으면 기준 이미지 사용)
                string testImagePath;

                if (!string.IsNullOrWhiteSpace(TestImagePath) && File.Exists(TestImagePath))
                {
                    // 사용자가 선택하거나 촬영한 테스트 이미지 사용
                    testImagePath = TestImagePath;
                    AddTestLog($"사용자 테스트 이미지 사용: {Path.GetFileName(testImagePath)}");
                }
                else
                {
                    // 기준 이미지를 테스트 이미지로 사용 (로컬 경로 우선)
                    var imageInfo = WorkList.FirstOrDefault(i => i.InspectionType == "image");
                    if (imageInfo == null)
                    {
                        MessageBox.Show("테스트 이미지를 선택하거나 기준 이미지를 설정해주세요.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                        AddTestLog("[오류] 테스트 이미지가 없습니다.");
                        return;
                    }

                    var refParams = imageInfo.GetParams<ReferenceImageParams>();
                    
                    // 로컬 경로 우선 확인
                    if (!string.IsNullOrWhiteSpace(refParams?.TemplateImageLocalPath) && 
                        File.Exists(refParams.TemplateImageLocalPath))
                    {
                        // 로컬 기준 이미지를 서버에 업로드하여 백엔드가 찾을 수 있도록 함
                        AddTestLog("로컬 기준 이미지 서버 업로드 중...");
                        var uploadResult = await _imageUploadService.UploadReferenceImageAsync(
                            refParams.TemplateImageLocalPath, 
                            CurrentModelName, 
                            CurrentRecipeName);
                        
                        if (uploadResult != null && uploadResult.Success && !string.IsNullOrWhiteSpace(uploadResult.FilePath))
                        {
                            // 업로드된 서버 경로를 임시로 TemplateImagePath에 저장 (DB에는 저장하지 않음)
                            refParams.TemplateImagePath = uploadResult.FilePath;
                            imageInfo.SetParams(refParams);
                            testImagePath = refParams.TemplateImageLocalPath; // 테스트 이미지는 로컬 경로 사용
                            AddTestLog($"로컬 기준 이미지 업로드 완료: {Path.GetFileName(uploadResult.Filename)}");
                            AddTestLog($"로컬 기준 이미지를 테스트 이미지로 사용: {Path.GetFileName(testImagePath)}");
                        }
                        else
                        {
                            MessageBox.Show("기준 이미지 업로드에 실패했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                            AddTestLog("[오류] 기준 이미지 업로드 실패");
                            return;
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(refParams?.TemplateImagePath))
                    {
                        // 로컬 경로가 없으면 서버 경로 사용
                        testImagePath = refParams.TemplateImagePath;
                        AddTestLog($"서버 기준 이미지를 테스트 이미지로 사용: {Path.GetFileName(testImagePath)}");
                    }
                    else
                    {
                        MessageBox.Show("테스트 이미지를 선택하거나 기준 이미지 경로를 설정해주세요.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                        AddTestLog("[오류] 기준 이미지 경로가 설정되지 않았습니다.");
                        return;
                    }
                }

                // 2. 테스트 이미지가 로컬 파일인 경우 서버에 업로드
                string serverTestImagePath = testImagePath;

                if (File.Exists(testImagePath))
                {
                    AddTestLog("테스트 이미지 서버 업로드 중...");
                    var uploadResult = await _imageUploadService.UploadImageAsync(testImagePath);
                    if (uploadResult != null && uploadResult.Success)
                    {
                        serverTestImagePath = uploadResult.FilePath;
                        AddTestLog($"업로드 완료: {uploadResult.Filename}");
                    }
                    else
                    {
                        AddTestLog("[경고] 이미지 업로드 실패, 로컬 경로로 시도합니다.");
                    }
                }

                // 3. 백엔드 검사 실행 API 호출 (RunService 사용, testOnly=true로 DB 저장/통계 스킵)
                AddTestLog("백엔드 검사 API 호출 중... (테스트 모드)");
                var runResult = await _runService.RunInspectionAsync(_currentRecipe.Id, serverTestImagePath, testOnly: true);

                if (runResult == null)
                {
                    AddTestLog("[오류] 검사 실행 결과가 null입니다.");
                    MessageBox.Show("검사 실행에 실패했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // 4. 백엔드 실행 로그 표시
                if (runResult.ExecutionLogs != null)
                {
                    foreach (var log in runResult.ExecutionLogs)
                    {
                        AddTestLog($"[Backend] {log}");
                    }
                }

                // 5. 최종 결과 표시
                string finalResult = runResult.OverallResult == true ? "OK" : "NG";
                TestResult = finalResult;
                AddTestLog($"=== 최종 결과: {finalResult} ===");

                // 6. 결과 이미지 표시 (백엔드에서 base64로 반환)
                if (!string.IsNullOrWhiteSpace(runResult.ResultImageData))
                {
                    AddTestLog("결과 이미지 로드 중...");
                    try
                    {
                        byte[] imageBytes = Convert.FromBase64String(runResult.ResultImageData);
                        using (var ms = new MemoryStream(imageBytes))
                        {
                            var bitmap = new BitmapImage();
                            bitmap.BeginInit();
                            bitmap.CacheOption = BitmapCacheOption.OnLoad;
                            bitmap.StreamSource = ms;
                            bitmap.EndInit();
                            bitmap.Freeze();
                            ResultImage = bitmap;
                        }
                        AddTestLog("결과 이미지 로드 완료");
                    }
                    catch (Exception imgEx)
                    {
                        AddTestLog($"[경고] 결과 이미지 로드 실패: {imgEx.Message}");
                    }
                }
                else
                {
                    AddTestLog("[경고] 결과 이미지 데이터가 없습니다.");
                }

                MessageBox.Show($"테스트 완료!\n\n최종 결과: {finalResult}", "테스트 완료", MessageBoxButton.OK, 
                    finalResult == "OK" ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                AddTestLog($"[오류] {ex.Message}");
                MessageBox.Show($"테스트 실행 중 오류가 발생했습니다:\n{ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsTesting = false;
            }
        }

        private void AddTestLog(string message)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            TestLogs.Add($"[{timestamp}] {message}");
            System.Diagnostics.Debug.WriteLine($"[TEST] {message}");
        }
    }
}
