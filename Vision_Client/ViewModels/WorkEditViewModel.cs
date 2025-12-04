using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Vision_Client.Common.Messages;
using Vision_Client.Models;
using Vision_Client.Services;

namespace Vision_Client.ViewModels
{
    public partial class WorkEditViewModel : ObservableObject
    {
        InfoService _infoService = new InfoService();   // 검사 

        [ObservableProperty]
        private ObservableCollection<WorkStep> _workList = new();   // 작업 단계 리스트

        [ObservableProperty]
        private string _selectedCamera;

        [ObservableProperty]
        private string _currentModelName;   // 현재 선택된 모델명 표시용

        [ObservableProperty]
        private string _currentRecipeName;  // 현재 선택된 레시피명 표시용

        private ProductModel _currentModel; // 현재 선택된 모델 정보
        private Recipe _currentRecipe;      // 현재 선택된 레시피 정보

        public WorkEditViewModel()
        {
            

            WorkList = new ObservableCollection<WorkStep>();
            SelectedCamera = "CAM 1";

            // 초기 작업 단계 예시 추가
            AddTool("Camera");
        }

        public async Task LoadDataAsync(ProductModel model, Recipe recipe)
        {
            _currentModel = model;
            _currentRecipe = recipe;
            CurrentModelName = model.Name;
            CurrentRecipeName = recipe.Name;

            WorkList.Clear();

            try
            {
                // [수정] InfoService를 통해 진짜 DB 데이터 가져오기
                // (InfoService에 GetInfosByRecipeIdAsync 메서드가 있다고 가정)
                var infos = await _infoService.GetInfosByRecipeIdAsync(recipe.Id);

                MessageBox.Show($"데이터 로드 완료: {infos}");
                // 데이터가 없으면 빈 상태로 시작
            }
            catch (Exception ex)
            {
                MessageBox.Show($"데이터 로드 실패: {ex.Message}");
            }

        }

        [RelayCommand]
        private void AddTool(string toolType)
        {
            if (string.IsNullOrEmpty(toolType)) return;

            var newStep = new WorkStep
            {
                StepNumber = WorkList.Count + 1,
                Name = GetNameByType(toolType),
                Description = GetDescByType(toolType),
                IconKey = GetIconByType(toolType)
            };

            WorkList.Add(newStep);
        }

        [RelayCommand]
        private void RemoveStep(WorkStep step)
        {
            if (step != null && WorkList.Contains(step))
            {
                WorkList.Remove(step);
                ReorderSteps(); // 번호 재정렬 (1, 2, 3...)
            }
        }

        private void ReorderSteps()
        {
            for (int i = 0; i < WorkList.Count; i++)
            {
                WorkList[i].StepNumber = i + 1;
            }
        }

        // 저장 버튼용 커맨드 (예시)
        [RelayCommand]
        private void Save()
        {
            // 저장 로직 구현
            System.Diagnostics.Debug.WriteLine($"저장됨. 총 단계: {WorkList.Count}, 카메라: {SelectedCamera}");
        }

        [RelayCommand]
        private void Close()
        {
            if (MessageBox.Show("저장 후 닫으시겠습니까?", "경고", MessageBoxButton.YesNo) == MessageBoxResult.Yes) ;
            {

            }
        }

        // 헬퍼 메서드: 타입에 따른 정보 반환
        private string GetNameByType(string type)
        {
            return type switch
            {
                "Camera" => "카메라 촬영",
                "Measure" => "치수 측정",
                "Pattern" => "패턴 매칭",
                "Save" => "결과 출력",
                _ => "알 수 없음"
            };
        }
        private string GetDescByType(string type)
        {
            return type switch
            {
                "Camera" => $"{SelectedCamera} / Exposure: 5000us", // 선택된 카메라 정보 활용
                "Measure" => "Width Measurement",
                "Pattern" => "Model: Nozzle_Tip_v1",
                "Save" => "Data Transfer (TCP/IP)",
                _ => "-"
            };
        }

        private string GetIconByType(string type)
        {
            // ResourceDictionary에 정의된 아이콘 키(Key) 이름과 일치해야 함
            return type switch
            {
                "Camera" => "Icon_Camera",
                "Measure" => "Icon_Measure",
                "Pattern" => "Icon_Pattern",
                "Save" => "Icon_Save",
                _ => ""
            };
        }

    }
}
