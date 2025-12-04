using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Vision_Client.Common;
using Vision_Client.Common.Messages;
using Vision_Client.Models;
using Vision_Client.Views;
using Vision_Client.Views.Windows;

namespace Vision_Client.ViewModels
{
    public partial class MainInspectionViewModel : ObservableObject
    {
        [ObservableProperty]
        private ProductModel _currentModel; // 현재 선택된 모델 정보

        [ObservableProperty]
        private Recipe _currentRecipe; // 현재 선택된 레시피 정보

        [ObservableProperty]
        private string _title = "VISION INSPECTION SYSTEM";

        [ObservableProperty]
        private string _modelName = ""; // 화면 표시용 모델명

        [ObservableProperty]
        private string _recipeName = ""; // 화면 표시용 레시피명

        [ObservableProperty]
        private string _currentDateTime = "";

        [ObservableProperty]
        private bool _isAutoMode = true; // 기본값은 자동 모드

        [ObservableProperty]
        private bool _isManualMode = false;

        private DispatcherTimer? _timer;

        public MainInspectionViewModel()
        {
            // 초기 시간 설정
            UpdateDateTime();
            
            // 실시간 시간 업데이트 타이머 시작
            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += (s, e) => UpdateDateTime();
            _timer.Start();

            // 레시피 선택 메시지 수신 등록 (r : Recipient(수신자) / m : Message(메시지))
            WeakReferenceMessenger.Default.Register<MainInspectionViewModel, RecipeAppliedMessage>(this, (r, m) =>
            {
                // 레시피가 적용되면 레시피명과 모델명 갱신
                if (m.Value != null)
                {
                    r.CurrentRecipe = m.Value;
                    r.RecipeName = m.Value.Name;
                }
                if (m.Model != null)
                {
                    r.CurrentModel = m.Model;
                    r.ModelName = m.Model.Name;
                }
            });
        }

        private void UpdateDateTime()
        {
            CurrentDateTime = DateTime.Now.ToString("yyyy-MM-dd  HH:mm:ss");
        }

        // 자동 모드가 변경될 때 수동 모드를 해제tnwjd em
        partial void OnIsAutoModeChanged(bool value)
        {
            if (value)
            {
                IsManualMode = false;
            }
        }

        // 수동 모드가 변경될 때 자동 모드를 해제
        partial void OnIsManualModeChanged(bool value)
        {
            if (value)
            {
                IsAutoMode = false;
            }
        }

        // [API 테스트 버튼 명령]
        [RelayCommand]
        private void OpenApiTestWindow()
        {
            // 새 창 생성
            var testWindow = new APITEST();

            testWindow.Show();
        }

        // [작업 변경 버튼 명령]
        [RelayCommand]
        private async Task OpenWorkChangeWindow()
        {
            try
            {
                var workChangeVM = new WorkChangeViewModel();

                await workChangeVM.ProductVM.LoadDataAsync();

                // 작업 변경 창 생성
                var workChangeWindow = new WorkChangeView();
                workChangeWindow.DataContext = workChangeVM; // 뷰모델 주입

                workChangeWindow.Show();
            }
            catch (Exception ex)
            {
                // 예외 처리
                MessageBox.Show($"작업 변경 창을 여는 중 오류가 발생했습니다: {ex.Message}");
            }

        }

        [RelayCommand]
        private async Task OpenWorkEditWindow()
        {
            if (CurrentRecipe == null || CurrentModel == null)
            {
                MessageBox.Show("먼저 [작업 변경] 메뉴에서 모델과 레시피를 선택하여 적용해주세요.", "알림");
                return;
            }

            try
            {
                var workEditVM = new WorkEditViewModel();

                await workEditVM.LoadDataAsync(CurrentModel, CurrentRecipe);

                // 작업 수정 창 생성
                var workEditWindow = new WorkEditView();
                workEditWindow.DataContext = workEditVM; // 뷰모델 주입

                workEditWindow.Show();
            }
            catch (Exception ex)
            {
                // 예외 처리
                MessageBox.Show($"작업 수정 창을 여는 중 오류가 발생했습니다: {ex.Message}");
            }

        }

    }
}
