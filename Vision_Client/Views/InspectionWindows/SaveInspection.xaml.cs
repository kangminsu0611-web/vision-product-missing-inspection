using System.Windows;
using Vision_Client.ViewModels.InspectionSettings;
using CommunityToolkit.Mvvm.Messaging;
using Vision_Client.Common.Messages;

namespace Vision_Client.Views.Windows.InspectionWindows
{
    public partial class SaveInspection : Window
    {
        private SaveInspectionViewModel _viewModel;

        public SaveInspection()
        {
            InitializeComponent();

            // ViewModel 연결
            this.DataContextChanged += (s, e) =>
            {
                if (this.DataContext is SaveInspectionViewModel vm)
                    _viewModel = vm;
            };

            // 창 닫기 메시지 수신 (ViewModel -> View)
            WeakReferenceMessenger.Default.Register<CloseWindowMessage>(this, (r, m) =>
            {
                if (m.Value.HasValue)
                {
                    try { this.DialogResult = m.Value.Value; }
                    catch (InvalidOperationException) { this.Close(); }
                }
                else
                {
                    this.Close();
                }
            });
        }
    }
}
