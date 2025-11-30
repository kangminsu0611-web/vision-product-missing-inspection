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
        private ObservableCollection<InspectionStep> _steps = new ObservableCollection<InspectionStep>();

        [RelayCommand]
        private void AddStep(string type)
        {
            int nextId = Steps.Count + 1;

            var newStep = new InspectionStep
            {
                Id = nextId,
                Type = type,
                Name = $"{type} {nextId:00}",
                IsOk = true,
                HasConnection = true
            };

            Steps.Add(newStep);
        }

        [RelayCommand]
        private void RemoveStep(InspectionStep item)
        {
            if (item != null) Steps.Remove(item);
        }

        // [저장/닫기 명령] (메인으로 돌아가기 위함)
        // 이 로직은 나중에 MainViewModel이랑 연결
    }
}
