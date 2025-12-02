using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Models;

namespace Vision_Client.ViewModels
{
    public partial class WorkEditViewModel : ObservableObject
    {
        [ObservableProperty]
        private ObservableCollection<WorkStep> _workList = new();

        [ObservableProperty]
        private string _selectedCamera;

        public WorkEditViewModel()
        {
            WorkList = new ObservableCollection<WorkStep>();
            SelectedCamera = "CAM 1";

            // 초기 작업 단계 예시 추가
            AddTool("Camera");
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
