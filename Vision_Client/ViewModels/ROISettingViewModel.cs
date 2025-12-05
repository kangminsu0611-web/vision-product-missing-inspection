using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using Vision_Client.Models;

namespace Vision_Client.ViewModels
{
    public partial class ROISettingViewModel : ObservableObject
    {
        [ObservableProperty]
        private string _templateImagePath = "";

        [ObservableProperty]
        private BitmapImage? _templateImage;

        // 원본 이미지 크기 (픽셀 단위)
        public int OriginalImageWidth { get; private set; }
        public int OriginalImageHeight { get; private set; }

        [ObservableProperty]
        private ObservableCollection<ROISetting> _patternROIs = new();

        [ObservableProperty]
        private ObservableCollection<ROISetting> _brightnessROIs = new();

        [ObservableProperty]
        private ROISetting? _selectedROI;

        [ObservableProperty]
        private string _currentInspectionType = "Pattern"; // "Pattern" or "Brightness"

        [ObservableProperty]
        private bool _isDrawingROI = false;

        private System.Windows.Point _startPoint;
        private System.Windows.Point _currentPoint;

        public ROISettingViewModel(string templateImagePath)
        {
            TemplateImagePath = templateImagePath;
            LoadTemplateImage();
        }

        private void LoadTemplateImage()
        {
            try
            {
                if (File.Exists(TemplateImagePath))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(TemplateImagePath, UriKind.Absolute);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    TemplateImage = bitmap;
                    
                    // 원본 이미지 크기 저장
                    OriginalImageWidth = bitmap.PixelWidth;
                    OriginalImageHeight = bitmap.PixelHeight;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"이미지를 로드할 수 없습니다: {ex.Message}", "오류",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Canvas 좌표를 원본 이미지 좌표로 변환 (EX 파일의 image_to_original 방식)
        /// </summary>
        public (int x, int y, int width, int height) ConvertCanvasToOriginal(
            double canvasX, double canvasY, double canvasWidth, double canvasHeight,
            double displayWidth, double displayHeight)
        {
            if (OriginalImageWidth == 0 || OriginalImageHeight == 0)
                return ((int)canvasX, (int)canvasY, (int)canvasWidth, (int)canvasHeight);

            // 스케일 비율 계산 (EX 파일 방식)
            double scaleX = (double)OriginalImageWidth / displayWidth;
            double scaleY = (double)OriginalImageHeight / displayHeight;

            int xOriginal = (int)(canvasX * scaleX);
            int yOriginal = (int)(canvasY * scaleY);
            int widthOriginal = (int)(canvasWidth * scaleX);
            int heightOriginal = (int)(canvasHeight * scaleY);

            return (xOriginal, yOriginal, widthOriginal, heightOriginal);
        }

        /// <summary>
        /// 원본 이미지 좌표를 Canvas 좌표로 변환 (ROI 표시용)
        /// </summary>
        public (double x, double y, double width, double height) ConvertOriginalToCanvas(
            int originalX, int originalY, int originalWidth, int originalHeight,
            double displayWidth, double displayHeight)
        {
            if (OriginalImageWidth == 0 || OriginalImageHeight == 0)
                return (originalX, originalY, originalWidth, originalHeight);

            // 스케일 비율 계산
            double scaleX = displayWidth / (double)OriginalImageWidth;
            double scaleY = displayHeight / (double)OriginalImageHeight;

            double xCanvas = originalX * scaleX;
            double yCanvas = originalY * scaleY;
            double widthCanvas = originalWidth * scaleX;
            double heightCanvas = originalHeight * scaleY;

            return (xCanvas, yCanvas, widthCanvas, heightCanvas);
        }

        // ROI 추가 (드래그로 선택된 영역)
        public void AddROI(int x, int y, int width, int height)
        {
            if (width <= 0 || height <= 0)
                return;

            var roi = new ROISetting
            {
                Name = $"{CurrentInspectionType} ROI {GetROICount() + 1}",
                X = x,
                Y = y,
                Width = width,
                Height = height,
                InspectionType = CurrentInspectionType,
                IsSelected = true
            };

            // 기본값 설정
            if (CurrentInspectionType == "Pattern")
            {
                roi.OkMin = 0.0;
                roi.OkMax = 1.0;
                roi.Threshold = 0.8;
            }
            else // Brightness
            {
                roi.RgbMin = 0.0;
                roi.RgbMax = 60.0;
            }

            if (CurrentInspectionType == "Pattern")
            {
                PatternROIs.Add(roi);
            }
            else
            {
                BrightnessROIs.Add(roi);
            }

            SelectedROI = roi;

            // 디버깅: ROI 좌표 출력
            System.Diagnostics.Debug.WriteLine($"ROI 추가됨: {roi.Name} - X:{x}, Y:{y}, Width:{width}, Height:{height}");
        }

        private int GetROICount()
        {
            return CurrentInspectionType == "Pattern" 
                ? PatternROIs.Count 
                : BrightnessROIs.Count;
        }

        [RelayCommand]
        private void DeleteSelectedROI()
        {
            if (SelectedROI == null)
                return;

            if (CurrentInspectionType == "Pattern")
            {
                PatternROIs.Remove(SelectedROI);
            }
            else
            {
                BrightnessROIs.Remove(SelectedROI);
            }

            SelectedROI = null;
        }

        [RelayCommand]
        private void SwitchToPattern()
        {
            CurrentInspectionType = "Pattern";
            SelectedROI = null;
        }

        [RelayCommand]
        private void SwitchToBrightness()
        {
            CurrentInspectionType = "Brightness";
            SelectedROI = null;
        }

        [RelayCommand]
        private void SaveROISettings()
        {
            // ROI 설정 저장 (나중에 검사 실행 시 사용)
            MessageBox.Show("ROI 설정이 저장되었습니다.", "알림",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // 드래그 시작
        public void StartDrawingROI(System.Windows.Point point)
        {
            _startPoint = point;
            IsDrawingROI = true;
        }

        // 드래그 중
        public void UpdateDrawingROI(System.Windows.Point point)
        {
            _currentPoint = point;
        }

        // 드래그 종료
        public void EndDrawingROI(System.Windows.Point point)
        {
            if (!IsDrawingROI)
                return;

            int x = (int)Math.Min(_startPoint.X, point.X);
            int y = (int)Math.Min(_startPoint.Y, point.Y);
            int width = (int)Math.Abs(point.X - _startPoint.X);
            int height = (int)Math.Abs(point.Y - _startPoint.Y);

            // 디버깅: 드래그 좌표 출력
            System.Diagnostics.Debug.WriteLine($"드래그 종료 - 시작점: ({_startPoint.X}, {_startPoint.Y}), 끝점: ({point.X}, {point.Y})");
            System.Diagnostics.Debug.WriteLine($"계산된 ROI - X:{x}, Y:{y}, Width:{width}, Height:{height}");

            AddROI(x, y, width, height);
            IsDrawingROI = false;
        }

        // 모든 ROI 가져오기
        public ObservableCollection<ROISetting> GetAllROIs()
        {
            var allROIs = new ObservableCollection<ROISetting>();
            foreach (var roi in PatternROIs)
                allROIs.Add(roi);
            foreach (var roi in BrightnessROIs)
                allROIs.Add(roi);
            return allROIs;
        }
    }
}
