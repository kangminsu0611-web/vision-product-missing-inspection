using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Vision_Client.Services;

namespace Vision_Client.Views
{
    /// <summary>
    /// MainInspectionView.xaml에 대한 상호 작용 논리
    /// </summary>
    /// 새 브랜치 따서 PR 테스트
    public partial class MainInspectionView : UserControl
    {
        public MainInspectionView()
        {
            InitializeComponent();
            this.Loaded += MainInspectionView_Loaded;
        }

        private void MainInspectionView_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is ViewModels.MainInspectionViewModel viewModel)
            {
                // ResultImage 변경 시 UI 업데이트
                viewModel.PropertyChanged += (s, args) =>
                {
                    if (args.PropertyName == nameof(viewModel.ResultImage))
                    {
                        UpdateImageVisibility();
                    }
                };
                UpdateImageVisibility();

                // 로그 컬렉션 변경 시 자동 스크롤
                if (viewModel.Logs != null)
                {
                    viewModel.Logs.CollectionChanged += (s, args) =>
                    {
                        if (LogScrollViewer != null)
                        {
                            // 약간의 지연 후 스크롤 (UI 업데이트 완료 후)
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                LogScrollViewer.ScrollToEnd();
                            }), System.Windows.Threading.DispatcherPriority.Background);
                        }
                    };
                }
            }
        }

        private void UpdateImageVisibility()
        {
            if (DataContext is ViewModels.MainInspectionViewModel viewModel)
            {
                if (viewModel.ResultImage != null)
                {
                    ResultImageControl.Visibility = Visibility.Visible;
                    NoSignalText.Visibility = Visibility.Collapsed;
                }
                else
                {
                    ResultImageControl.Visibility = Visibility.Collapsed;
                    NoSignalText.Visibility = Visibility.Visible;
                }
            }
        }

        private void ToggleButton_Checked(object sender, RoutedEventArgs e)
        {

        }

        private void ClearLogs_Click(object sender, RoutedEventArgs e)
        {
            LogService.Instance.Clear();
            LogService.Instance.Info("로그가 초기화되었습니다.");
        }
    }
}
