using System;
using System.Collections.Generic;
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
using Vision_Client.ViewModels;
using Vision_Client.ViewModels.InspectionSettings;

namespace Vision_Client.Views.Windows.InspectionWindows
{
    /// <summary>
    /// PatternInspection.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class PatternInspection : Window
    {
        private bool _isDragging = false;
        private Point _startPoint; // 클릭 시작점

        public PatternInspection()
        {
            InitializeComponent();
        }

        // 1. 마우스 클릭 (드래그 시작)
        private void RoiCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _isDragging = true;
            _startPoint = e.GetPosition(RoiCanvas); // 현재 클릭한 위치 기억

            // 마우스가 캔버스 밖으로 나가도 이벤트를 받도록 포획
            RoiCanvas.CaptureMouse();
        }

        // 2. 마우스 이동 (그리는 중)
        private void RoiCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging) return;

            var currentPoint = e.GetPosition(RoiCanvas);

            // 시작점과 현재점 사이의 거리 계산
            double x = Math.Min(_startPoint.X, currentPoint.X);
            double y = Math.Min(_startPoint.Y, currentPoint.Y);
            double w = Math.Abs(_startPoint.X - currentPoint.X);
            double h = Math.Abs(_startPoint.Y - currentPoint.Y);

            // 뷰모델의 속성 업데이트 -> 화면의 사각형이 즉시 바뀜!
            if (DataContext is PatternInspectionViewModel vm)
            {
                //vm.RoiX = (int)x;
                //vm.RoiY = (int)y;
                //vm.RoiW = (int)w;
                //vm.RoiH = (int)h;
            }
        }

        // 3. 마우스 뗌 (드래그 종료)
        private void RoiCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _isDragging = false;
            RoiCanvas.ReleaseMouseCapture();
        }

    }
}
