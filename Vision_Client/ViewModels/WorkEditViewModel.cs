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
using Vision_Client.Views.Windows.InspectionWindows;

namespace Vision_Client.ViewModels
{
    public partial class WorkEditViewModel : ObservableObject
    {
        private readonly InfoService _infoService = new InfoService();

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

                WorkListView.Refresh();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"데이터 로드 실패: {ex.Message}");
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
                case "Save":
                    newInfo.SetParams(new SaveParams());
                    break;
                case "test":
                    newInfo.SetParams(new TestParams());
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
                    var vm = new ReferenceImageViewModel();
                    vm.LoadData(info, CurrentModelName, CurrentRecipeName);

                    var window = new ReferenceImageWindow();
                    window.DataContext = vm;

                    bool? result = window.ShowDialog();

                    if (result == true)
                    {
                        WorkListView?.Refresh();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"기준 이미지 설정 열기 실패: {ex.Message}");
                }
            }
            else if (info.InspectionType == "test")
            {
                // test 항목은 설정할 파라미터가 없으므로 설정 창 없음
                // Recipe의 Pattern 및 Brightness 설정을 사용하여 검사 실행
                MessageBox.Show("검사 실행 항목은 별도 설정이 필요하지 않습니다.\nRecipe의 Pattern 및 Brightness 설정을 사용합니다.", 
                    "알림", MessageBoxButton.OK, MessageBoxImage.Information);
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
                _ => "알 수 없음"
            };
        }
    }
}
