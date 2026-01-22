using System;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Vision_Client.ViewModels.InspectionSettings;
using Vision_Client.Models;
using Vision_Client.Helpers;
using CommunityToolkit.Mvvm.Messaging;
using Vision_Client.Common.Messages;
using System.Collections.ObjectModel;
using Vision_Client.Views.InspectionWindows;

namespace Vision_Client.Views.InspectionWindows
{
    /// <summary>
    /// 슬라이딩 윈도우 검사 설정 창
    /// </summary>
    public partial class SlidingInspection : Window
    {
        // 새 영역 그리기
        private bool _isDragging;
        private Point _startPoint;

        // 검색 영역 이동
        private bool _isMovingSearchRoi = false;
        private Point _searchMoveStartMouse;
        private Point _searchMoveStartPos;
        private Point _searchRoiOriginalPos; // 검색 ROI 이동 시작 시점의 원래 위치

        // 패턴 영역 이동
        private bool _isMovingPatternRoi = false;
        private Point _patternMoveStartMouse;
        private Point _patternMoveStartPos;

        // 폴리곤 포인트 UI 요소 딕셔너리
        private System.Collections.Generic.Dictionary<PolygonPoint, Ellipse> _pointEllipses = new();
        
        // 점들 사이를 연결하는 선들 (점선)
        private System.Collections.Generic.List<Line> _polygonLines = new();
        
        // 실시간 마우스 연결선 (마지막 점과 마우스 포인트를 연결)
        private Line? _previewLine = null;

        // 새 폴더 방식: 폴리곤 그리기 관련
        private bool _isDrawingPolygon = false;
        private List<Point> _currentPolygonScreenPoints = new List<Point>();
        private Polygon? _currentPolygonShape = null;

        private readonly SlidingInspectionViewModel _viewModel;

        public SlidingInspection(SlidingInspectionViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;

            // 창 닫기 메시지 수신
            WeakReferenceMessenger.Default.Register<CloseWindowMessage>(this, (r, m) =>
            {
                if (m.Value.HasValue)
                {
                    this.DialogResult = m.Value;
                    this.Close();
                }
            });

            // ViewModel 속성 변경 감지
            _viewModel.PropertyChanged += ViewModel_PropertyChanged;
            
            // CompletePatternPolygonCommand 실행 감지 (간단한 방법: IsEditingPatternRoi가 false로 변경될 때)
            
            // 초기 ROI 선택 시 포인트 표시
            if (_viewModel.SelectedRoi != null)
            {
                UpdatePatternPoints();
            }
            
            // 이미지 컨테이너 크기 변경 시 ROI 위치 업데이트
            ImageContainer.SizeChanged += ImageContainer_SizeChanged;
            
            // 이미지 로드 완료 시 ROI 위치 업데이트
            MainImage.Loaded += MainImage_Loaded;
        }
        
        private void ImageContainer_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            // 이미지 컨테이너 크기가 변경되면 ROI 위치 업데이트
            UpdateAllPatternPointPositions();
        }
        
        private void MainImage_Loaded(object sender, RoutedEventArgs e)
        {
            // 이미지가 로드되면 ROI 위치 업데이트
            Dispatcher.BeginInvoke(new Action(() =>
            {
                UpdateAllPatternPointPositions();
                // 검색 ROI 위치도 강제로 업데이트하기 위해 Rois 컬렉션을 재설정하여 바인딩 갱신
                if (_viewModel.Rois != null && _viewModel.Rois.Count > 0)
                {
                    // 컬렉션을 재설정하여 모든 바인딩 갱신
                    var roisCopy = _viewModel.Rois.ToList();
                    _viewModel.Rois.Clear();
                    foreach (var roi in roisCopy)
                    {
                        _viewModel.Rois.Add(roi);
                    }
                }
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }
        
        /// <summary>
        /// 저장 버튼 클릭 시 점선을 실선으로 변경하고 마지막 점과 첫 번째 점을 연결
        /// </summary>
        private void ConvertLinesToSolid()
        {
            // 모든 폴리곤 선을 실선으로 변경
            foreach (var line in _polygonLines)
            {
                line.StrokeDashArray = null; // 점선 제거 = 실선
            }
            
            // 마지막 점과 첫 번째 점을 연결하는 선 추가 (폴리곤 닫기)
            if (_viewModel.SelectedRoi?.Roi?.PatternPolygonPoints != null)
            {
                var points = _viewModel.SelectedRoi.Roi.PatternPolygonPoints;
                if (points.Count >= 3)
                {
                    // 이미 닫는 선이 있는지 확인
                    bool hasClosingLine = false;
                    foreach (var line in _polygonLines)
                    {
                        if (line.Tag != null)
                        {
                            var tag = line.Tag as dynamic;
                            if (tag != null && tag.StartPoint == points[points.Count - 1] && tag.EndPoint == points[0])
                            {
                                hasClosingLine = true;
                                break;
                            }
                        }
                    }
                    
                    if (!hasClosingLine)
                    {
                        var firstPoint = points[0];
                        var lastPoint = points[points.Count - 1];
                        
                        var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
                        if (info.IsValid)
                        {
                            // 패턴 폴리곤 포인트는 검색 ROI 내부 상대 좌표로 저장되어 있음
                            // 검색 ROI의 절대 좌표 가져오기
                            int searchX = _viewModel.SelectedRoi.Roi.SearchX;
                            int searchY = _viewModel.SelectedRoi.Roi.SearchY;
                            
                            // 검색 ROI 내부 상대 좌표를 이미지 절대 좌표로 변환
                            int absX1 = searchX + lastPoint.X;
                            int absY1 = searchY + lastPoint.Y;
                            int absX2 = searchX + firstPoint.X;
                            int absY2 = searchY + firstPoint.Y;
                            
                            double x1 = TransformRoiHelper.ToScreenX(absX1, info);
                            double y1 = TransformRoiHelper.ToScreenY(absY1, info);
                            double x2 = TransformRoiHelper.ToScreenX(absX2, info);
                            double y2 = TransformRoiHelper.ToScreenY(absY2, info);
                            
                            // 마지막 점과 첫 번째 점을 연결하는 실선 추가
                            var closingLine = new Line
                            {
                                X1 = x1,
                                Y1 = y1,
                                X2 = x2,
                                Y2 = y2,
                                Stroke = Brushes.Red,
                                StrokeThickness = 1,
                                IsHitTestVisible = false,
                                Tag = new { StartPoint = lastPoint, EndPoint = firstPoint }
                            };
                            // 실선 (점선 없음)
                            
                            _polygonLines.Add(closingLine);
                            RoiCanvas.Children.Add(closingLine);
                        }
                    }
                }
            }
            
            // 미리보기 선 제거 (기존 점선 방식 제거됨)
        }

        private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(_viewModel.DisplayImage))
            {
                // 이미지가 로드되면 ROI 위치 업데이트
                if (_viewModel.DisplayImage != null)
                {
                    // 이미지 로드 후 약간의 지연을 두고 ROI 위치 업데이트
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        UpdateAllPatternPointPositions();
                        // 검색 ROI 위치도 강제로 업데이트하기 위해 Rois 컬렉션을 재설정하여 바인딩 갱신
                        if (_viewModel.Rois != null && _viewModel.Rois.Count > 0)
                        {
                            // 컬렉션을 재설정하여 모든 바인딩 갱신
                            var roisCopy = _viewModel.Rois.ToList();
                            _viewModel.Rois.Clear();
                            foreach (var roi in roisCopy)
                            {
                                _viewModel.Rois.Add(roi);
                            }
                        }
                    }), System.Windows.Threading.DispatcherPriority.Loaded);
                }
            }
            else if (e.PropertyName == nameof(_viewModel.SelectedRoi))
            {
                UpdatePatternPoints();
                // 폴리곤 모드가 아니면 현재 그리기 중인 폴리곤 정리
                if (!_viewModel.IsPolygonMode)
                {
                    ClearCurrentPolygon();
                }
            }
            else if (e.PropertyName == nameof(_viewModel.IsEditingPatternRoi))
            {
                if (!_viewModel.IsEditingPatternRoi)
                {
                    // 편집 모드 종료 시 저장된 폴리곤이면 실선으로 변경
                    if (_viewModel.SelectedRoi?.Roi?.IsPolygonSaved == true)
                    {
                        ConvertLinesToSolid();
                    }
                    // 폴리곤 모드 종료
                    ClearCurrentPolygon();
                }
                else
                {
                    // 편집 모드 재진입 시 저장 상태가 아니면 점선으로 복원
                    if (_viewModel.SelectedRoi?.Roi?.IsPolygonSaved != true)
                    {
                        UpdateAllPolygonLines(); // 모든 선을 다시 그리면서 점선으로 설정
                    }
                }
            }
            else if (e.PropertyName == nameof(_viewModel.IsPolygonMode))
            {
                // 폴리곤 모드 변경 시
                if (!_viewModel.IsPolygonMode)
                {
                    // 폴리곤 모드 종료 시 정리
                    ClearCurrentPolygon();
                }
            }
            else if (e.PropertyName?.StartsWith("Roi.") == true && _viewModel.SelectedRoi?.Roi != null)
            {
                // ROI 속성 변경 감지 (IsPolygonSaved 포함)
                if (e.PropertyName.Contains("IsPolygonSaved"))
                {
                    if (_viewModel.SelectedRoi.Roi.IsPolygonSaved)
                    {
                        ConvertLinesToSolid();
                    }
                    else
                    {
                        UpdateAllPolygonLines();
                    }
                }
            }
        }

        private void UpdatePatternPoints()
        {
            // 기존 포인트 제거
            ClearPatternPointEllipses();

            if (_viewModel.SelectedRoi?.Roi?.PatternPolygonPoints == null) return;

            var points = _viewModel.SelectedRoi.Roi.PatternPolygonPoints;
            
            // CollectionChanged 이벤트 구독
            points.CollectionChanged -= PatternPoints_CollectionChanged;
            points.CollectionChanged += PatternPoints_CollectionChanged;

            // 기존 포인트 표시
            foreach (var point in points)
            {
                AddPatternPointEllipse(point);
            }
        }

        private void PatternPoints_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Add)
            {
                foreach (PolygonPoint point in e.NewItems!)
                {
                    AddPatternPointEllipse(point);
                }
                UpdateAllPolygonLines();
            }
            else if (e.Action == NotifyCollectionChangedAction.Remove)
            {
                foreach (PolygonPoint point in e.OldItems!)
                {
                    RemovePatternPointEllipse(point);
                }
                UpdateAllPolygonLines();
            }
            else if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                ClearPatternPointEllipses();
            }
        }
        
        /// <summary>
        /// 모든 폴리곤 선의 위치 업데이트
        /// </summary>
        private void UpdateAllPolygonLines()
        {
            if (_viewModel.SelectedRoi?.Roi?.PatternPolygonPoints == null) return;
            
            var points = _viewModel.SelectedRoi.Roi.PatternPolygonPoints;
            if (points.Count < 2) return;
            
            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid) return;
            
            // 패턴 폴리곤 포인트는 검색 ROI 내부 상대 좌표로 저장되어 있음
            // 검색 ROI의 절대 좌표 가져오기
            int searchX = _viewModel.SelectedRoi.Roi.SearchX;
            int searchY = _viewModel.SelectedRoi.Roi.SearchY;
            
            // 모든 선을 제거하고 다시 생성
            ClearPolygonLines();
            
            // 점들 사이를 연결하는 선 생성
            for (int i = 0; i < points.Count - 1; i++)
            {
                var p1 = points[i];
                var p2 = points[i + 1];
                
                // 검색 ROI 내부 상대 좌표를 이미지 절대 좌표로 변환
                int absX1 = searchX + p1.X;
                int absY1 = searchY + p1.Y;
                int absX2 = searchX + p2.X;
                int absY2 = searchY + p2.Y;
                
                double x1 = TransformRoiHelper.ToScreenX(absX1, info);
                double y1 = TransformRoiHelper.ToScreenY(absY1, info);
                double x2 = TransformRoiHelper.ToScreenX(absX2, info);
                double y2 = TransformRoiHelper.ToScreenY(absY2, info);
                
                var line = new Line
                {
                    X1 = x1,
                    Y1 = y1,
                    X2 = x2,
                    Y2 = y2,
                    Stroke = Brushes.Red,
                    StrokeThickness = 1,
                    IsHitTestVisible = false,
                    Tag = new { StartPoint = p1, EndPoint = p2 }
                };
                
                // 저장되지 않았으면 점선, 저장되었으면 실선
                if (_viewModel.SelectedRoi?.Roi?.IsPolygonSaved != true)
                {
                    line.StrokeDashArray = new DoubleCollection(new[] { 4.0, 2.0 });
                }
                
                _polygonLines.Add(line);
                RoiCanvas.Children.Add(line);
            }
            
            // 저장되었고 점이 3개 이상이면 마지막 점과 첫 번째 점을 연결하는 선 추가
            if (_viewModel.SelectedRoi?.Roi?.IsPolygonSaved == true && points.Count >= 3)
            {
                var firstPoint = points[0];
                var lastPoint = points[points.Count - 1];
                
                // 검색 ROI 내부 상대 좌표를 이미지 절대 좌표로 변환
                int absX1 = searchX + lastPoint.X;
                int absY1 = searchY + lastPoint.Y;
                int absX2 = searchX + firstPoint.X;
                int absY2 = searchY + firstPoint.Y;
                
                double x1 = TransformRoiHelper.ToScreenX(absX1, info);
                double y1 = TransformRoiHelper.ToScreenY(absY1, info);
                double x2 = TransformRoiHelper.ToScreenX(absX2, info);
                double y2 = TransformRoiHelper.ToScreenY(absY2, info);
                
                var closingLine = new Line
                {
                    X1 = x1,
                    Y1 = y1,
                    X2 = x2,
                    Y2 = y2,
                    Stroke = Brushes.Red,
                    StrokeThickness = 1,
                    IsHitTestVisible = false,
                    Tag = new { StartPoint = lastPoint, EndPoint = firstPoint }
                };
                // 실선 (저장된 상태이므로 점선 없음)
                
                _polygonLines.Add(closingLine);
                RoiCanvas.Children.Add(closingLine);
            }
        }

        private void AddPatternPointEllipse(PolygonPoint point)
        {
            if (point == null) return;

            // 작은 점 (4x4)
            var ellipse = new Ellipse
            {
                Width = 4,
                Height = 4,
                Fill = Brushes.Red,
                Stroke = Brushes.Red,
                StrokeThickness = 1,
                Cursor = Cursors.Hand,
                Tag = point
            };

            var grid = new Grid();
            grid.Children.Add(ellipse);

            ellipse.MouseLeftButtonDown += PolygonPoint_MouseLeftButtonDown;
            ellipse.MouseMove += PolygonPoint_MouseMove;
            ellipse.MouseLeftButtonUp += PolygonPoint_MouseLeftButtonUp;
            ellipse.MouseRightButtonDown += PolygonPoint_MouseRightButtonDown;

            _pointEllipses[point] = ellipse;

            UpdatePatternPointPosition(point, grid);
            
            // RoiCanvas에 직접 추가
            RoiCanvas.Children.Add(grid);
            
            // 이전 점과 새 점을 연결하는 선 추가
            ConnectPointsWithLine();
        }
        
        /// <summary>
        /// 마지막 두 점을 연결하는 선 추가
        /// </summary>
        private void ConnectPointsWithLine()
        {
            if (_viewModel.SelectedRoi?.Roi?.PatternPolygonPoints == null) return;
            
            var points = _viewModel.SelectedRoi.Roi.PatternPolygonPoints;
            if (points.Count < 2) return;
            
            // 마지막 두 점 가져오기
            var lastPoint = points[points.Count - 1];
            var prevPoint = points[points.Count - 2];
            
            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid) return;
            
            // 패턴 폴리곤 포인트는 검색 ROI 내부 상대 좌표로 저장되어 있음
            // 검색 ROI의 절대 좌표 가져오기
            int searchX = _viewModel.SelectedRoi.Roi.SearchX;
            int searchY = _viewModel.SelectedRoi.Roi.SearchY;
            
            // 검색 ROI 내부 상대 좌표를 이미지 절대 좌표로 변환
            int absX1 = searchX + prevPoint.X;
            int absY1 = searchY + prevPoint.Y;
            int absX2 = searchX + lastPoint.X;
            int absY2 = searchY + lastPoint.Y;
            
            double x1 = TransformRoiHelper.ToScreenX(absX1, info);
            double y1 = TransformRoiHelper.ToScreenY(absY1, info);
            double x2 = TransformRoiHelper.ToScreenX(absX2, info);
            double y2 = TransformRoiHelper.ToScreenY(absY2, info);
            
            // 점선으로 연결하는 선 생성
            var line = new Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,
                Stroke = Brushes.Red,
                StrokeThickness = 1,
                IsHitTestVisible = false,
                Tag = new { StartPoint = prevPoint, EndPoint = lastPoint } // 나중에 위치 업데이트를 위해 태그 저장
            };
            
                // 저장되지 않았으면 점선, 저장되었으면 실선
                if (_viewModel.SelectedRoi?.Roi?.IsPolygonSaved != true)
                {
                    line.StrokeDashArray = new DoubleCollection(new[] { 4.0, 2.0 });
                }
            
            _polygonLines.Add(line);
            RoiCanvas.Children.Add(line);
        }

        private Canvas FindRoiItemCanvas()
        {
            // RoiCanvas를 직접 사용
            return RoiCanvas;
        }

        private T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T t)
                    return t;
                var childOfChild = FindVisualChild<T>(child);
                if (childOfChild != null)
                    return childOfChild;
            }
            return null;
        }

        private void RemovePatternPointEllipse(PolygonPoint point)
        {
            if (_pointEllipses.TryGetValue(point, out var ellipse))
            {
                var grid = ellipse.Parent as Grid;
                if (grid != null && RoiCanvas.Children.Contains(grid))
                {
                    RoiCanvas.Children.Remove(grid);
                }
                _pointEllipses.Remove(point);
            }
            
            // 해당 점과 연결된 선들 제거
            RemoveLinesConnectedToPoint(point);
        }
        
        /// <summary>
        /// 특정 점과 연결된 선들 제거
        /// </summary>
        private void RemoveLinesConnectedToPoint(PolygonPoint point)
        {
            var linesToRemove = new List<Line>();
            foreach (var line in _polygonLines)
            {
                if (line.Tag != null)
                {
                    var tag = line.Tag as dynamic;
                    if (tag.StartPoint == point || tag.EndPoint == point)
                    {
                        linesToRemove.Add(line);
                    }
                }
            }
            
            foreach (var line in linesToRemove)
            {
                if (RoiCanvas.Children.Contains(line))
                {
                    RoiCanvas.Children.Remove(line);
                }
                _polygonLines.Remove(line);
            }
        }

        private void ClearPatternPointEllipses()
        {
            foreach (var ellipse in _pointEllipses.Values.ToList())
            {
                var grid = ellipse.Parent as Grid;
                if (grid != null && RoiCanvas.Children.Contains(grid))
                {
                    RoiCanvas.Children.Remove(grid);
                }
            }
            _pointEllipses.Clear();
            
            // 모든 선 제거
            ClearPolygonLines();
        }
        
        private void ClearPolygonLines()
        {
            foreach (var line in _polygonLines)
            {
                if (RoiCanvas.Children.Contains(line))
                {
                    RoiCanvas.Children.Remove(line);
                }
            }
            _polygonLines.Clear();
        }

        private void UpdatePatternPointPosition(PolygonPoint point, FrameworkElement element)
        {
            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid) return;

            // 패턴 폴리곤 포인트는 검색 ROI 내부 상대 좌표로 저장되어 있음
            // 이미지 절대 좌표로 변환: 검색 ROI 시작점 + 상대 좌표
            if (_viewModel.SelectedRoi?.Roi != null)
            {
                int absoluteX = _viewModel.SelectedRoi.Roi.SearchX + point.X;
                int absoluteY = _viewModel.SelectedRoi.Roi.SearchY + point.Y;

                double screenX = TransformRoiHelper.ToScreenX(absoluteX, info);
                double screenY = TransformRoiHelper.ToScreenY(absoluteY, info);

                Canvas.SetLeft(element, screenX);
                Canvas.SetTop(element, screenY);
            }
        }

        private void UpdateAllPatternPointPositions()
        {
            foreach (var kvp in _pointEllipses)
            {
                var point = kvp.Key;
                var ellipse = kvp.Value;
                var grid = ellipse.Parent as Grid;
                if (grid != null)
                {
                    UpdatePatternPointPosition(point, grid);
                }
            }
            UpdateAllPolygonLines();
        }

        // =============================================================
        // [1] 캔버스 배경 이벤트: "새 영역 그리기" (Rubber-band 또는 폴리곤 포인트 추가)
        // =============================================================
        private void RoiCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 폴리곤 모드일 때는 폴리곤 그리기 (패턴 ROI 편집 모드에서만)
            if (_viewModel.IsEditingPatternRoi && _viewModel.IsPolygonMode)
            {
                if (_viewModel.SelectedRoi == null || _viewModel.SelectedRoi.Roi == null)
                {
                    MessageBox.Show("검색 ROI를 먼저 설정해주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                    e.Handled = true;
                    return;
                }

                // 더블클릭 체크 (ClickCount == 2)
                if (e.ClickCount == 2 && _isDrawingPolygon && _currentPolygonScreenPoints.Count >= 3)
                {
                    CompletePolygonDrawing();
                    e.Handled = true;
                    return;
                }

                // 더블클릭이 아닌 일반 클릭인 경우
                if (e.ClickCount == 1)
                {
                    // 검색 ROI 관련 요소 위에서 클릭한 경우는 무시
                    var source = e.Source as FrameworkElement;
                    if (source != null)
                    {
                        var parent = source.Parent as FrameworkElement;
                        while (parent != null)
                        {
                            if (parent.Name?.Contains("SearchRoi") == true || 
                                parent.Tag?.ToString()?.Contains("Search_") == true)
                            {
                                return;
                            }
                            parent = parent.Parent as FrameworkElement;
                        }
                        
                        if (source.Tag?.ToString()?.Contains("Search_") == true)
                        {
                            return;
                        }
                    }

                    // RoiCanvas 기준 좌표 사용
                    var clickPoint = e.GetPosition(RoiCanvas);
                    
                    // 첫 번째 점인 경우
                    if (!_isDrawingPolygon)
                    {
                        _isDrawingPolygon = true;
                        _currentPolygonScreenPoints.Clear();
                        _currentPolygonScreenPoints.Add(clickPoint);
                        
                        // 폴리곤 Shape 생성
                        _currentPolygonShape = new Polygon
                        {
                            Stroke = new SolidColorBrush(Color.FromRgb(0xDA, 0x36, 0x33)), // 빨간색
                            StrokeThickness = 2,
                            Fill = new SolidColorBrush(Color.FromArgb(0x44, 0xDA, 0x36, 0x33)),
                            Points = new PointCollection { clickPoint }
                        };
                        Canvas.SetZIndex(_currentPolygonShape, 1000);
                        RoiCanvas.Children.Add(_currentPolygonShape);
                    }
                    else
                    {
                        // 추가 점 추가
                        _currentPolygonScreenPoints.Add(clickPoint);
                        if (_currentPolygonShape != null)
                        {
                            // 마지막 점(미리보기용) 제거 후 새 점 추가
                            if (_currentPolygonShape.Points.Count > _currentPolygonScreenPoints.Count - 1)
                            {
                                _currentPolygonShape.Points.RemoveAt(_currentPolygonShape.Points.Count - 1);
                            }
                            _currentPolygonShape.Points.Add(clickPoint);
                            // 마우스 이동 시 미리보기용으로 마지막 점을 다시 추가
                            _currentPolygonShape.Points.Add(clickPoint);
                        }
                    }
                    
                    e.Handled = true;
                    return;
                }
            }

            // 검색 영역 편집 모드일 때는 배경 클릭만 처리
            if (_viewModel.IsEditingSearchRoi)
            {
                if (e.Source != RoiCanvas) return; // 배경 클릭만 처리

                // 드래그 시작 - ROI는 드래그 완료 시 AddOrUpdateRoiFromDrag에서 생성됨
                _isDragging = true;
                _startPoint = e.GetPosition(RoiCanvas);

                DragRect.Visibility = Visibility.Visible;
                Canvas.SetLeft(DragRect, _startPoint.X);
                Canvas.SetTop(DragRect, _startPoint.Y);
                DragRect.Width = 0;
                DragRect.Height = 0;

                DragRect.Stroke = new SolidColorBrush(Color.FromRgb(0xFF, 0x98, 0x00));
                DragRect.Fill = new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0x98, 0x00));

                RoiCanvas.CaptureMouse();
                e.Handled = true;
            }
        }

        private void RoiCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            // 폴리곤 모드에서는 마우스 이동 시 미리보기 선 표시
            if (_viewModel.IsEditingPatternRoi && _viewModel.IsPolygonMode && _isDrawingPolygon)
            {
                var polygonMousePoint = e.GetPosition(RoiCanvas);
                if (_currentPolygonShape != null && _currentPolygonScreenPoints.Count > 0)
                {
                    // 마지막 점(미리보기용)을 현재 마우스 위치로 업데이트
                    if (_currentPolygonShape.Points.Count > _currentPolygonScreenPoints.Count)
                    {
                        _currentPolygonShape.Points[_currentPolygonShape.Points.Count - 1] = polygonMousePoint;
                    }
                    else
                    {
                        _currentPolygonShape.Points.Add(polygonMousePoint);
                    }
                }
                return;
            }
            
            // 검색 ROI 드래그 처리
            if (!_isDragging) return;
            if (!_viewModel.IsEditingSearchRoi) return; // 검색 영역 편집 모드일 때만

            var currentPoint = e.GetPosition(RoiCanvas);

            double x = Math.Min(_startPoint.X, currentPoint.X);
            double y = Math.Min(_startPoint.Y, currentPoint.Y);
            double width = Math.Abs(currentPoint.X - _startPoint.X);
            double height = Math.Abs(currentPoint.Y - _startPoint.Y);

            Canvas.SetLeft(DragRect, x);
            Canvas.SetTop(DragRect, y);
            DragRect.Width = width;
            DragRect.Height = height;
        }

        private void RoiCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging) return;
            if (!_viewModel.IsEditingSearchRoi) return; // 검색 영역 편집 모드일 때만

            _isDragging = false;
            RoiCanvas.ReleaseMouseCapture();
            DragRect.Visibility = Visibility.Collapsed;

            double screenX = Canvas.GetLeft(DragRect);
            double screenY = Canvas.GetTop(DragRect);
            double screenW = DragRect.Width;
            double screenH = DragRect.Height;

            if (screenW < 10 || screenH < 10) return;

            // [핵심] 화면 좌표 -> 이미지 좌표로 변환
            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid) return;

            int realX = TransformRoiHelper.ToImageX(screenX, info);
            int realY = TransformRoiHelper.ToImageY(screenY, info);
            int realW = TransformRoiHelper.ToImageSize(screenW, info);
            int realH = TransformRoiHelper.ToImageSize(screenH, info);

            // 이미지 범위 벗어남 방지
            var bmp = MainImage.Source as BitmapSource;
            if (bmp != null)
            {
                if (realX < 0) realX = 0;
                if (realY < 0) realY = 0;
                if (realX + realW > bmp.PixelWidth) realW = bmp.PixelWidth - realX;
                if (realY + realH > bmp.PixelHeight) realH = bmp.PixelHeight - realY;
            }

            if (realW > 0 && realH > 0)
            {
                _viewModel.AddOrUpdateRoiFromDrag(realX, realY, realW, realH);
            }
        }

        // =============================================================
        // [2] 검색 영역 이동
        // =============================================================
        private void SearchRoi_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 패턴 영역 편집 모드일 때는 검색 ROI 이동 비활성화
            if (_viewModel.IsEditingPatternRoi) return;

            var element = sender as FrameworkElement;
            if (element?.DataContext is SlidingItem item && _viewModel != null)
            {
                _viewModel.SelectedRoi = item;
                _isMovingSearchRoi = true;
                _searchMoveStartMouse = e.GetPosition(MainImage);
                _searchMoveStartPos = new Point(item.Roi.SearchX, item.Roi.SearchY);
                _searchRoiOriginalPos = new Point(item.Roi.SearchX, item.Roi.SearchY); // 원래 위치 저장
                element.CaptureMouse();
                e.Handled = true;
            }
        }

        private void SearchRoi_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isMovingSearchRoi) return;
            // 패턴 영역 편집 모드일 때는 검색 ROI 이동 비활성화
            if (_viewModel.IsEditingPatternRoi) return;

            var element = sender as FrameworkElement;
            var item = element?.DataContext as SlidingItem;
            if (item == null) return;

            // 렌더링 정보 가져오기
            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            // 마우스 이동 거리 계산
            Point current = e.GetPosition(MainImage);
            double diffScreenX = current.X - _searchMoveStartMouse.X;
            double diffScreenY = current.Y - _searchMoveStartMouse.Y;

            // 화면 이동량을 이미지 이동량으로 변환
            int diffRealX = (int)(diffScreenX / info.Scale);
            int diffRealY = (int)(diffScreenY / info.Scale);

            int newX = (int)_searchMoveStartPos.X + diffRealX;
            int newY = (int)_searchMoveStartPos.Y + diffRealY;

            if (newX < 0) newX = 0;
            if (newY < 0) newY = 0;

            // 검색 ROI 이동 전의 현재 위치
            int oldX = item.Roi.SearchX;
            int oldY = item.Roi.SearchY;

            // 검색 ROI 위치 업데이트
            item.Roi.SearchX = newX;
            item.Roi.SearchY = newY;

            // 패턴 ROI 점들도 같은 거리만큼 이동 (검색 ROI와 함께 이동)
            if (item.Roi.PatternPolygonPoints != null && item.Roi.PatternPolygonPoints.Count > 0)
            {
                // 이동 거리 계산
                int deltaX = newX - oldX;
                int deltaY = newY - oldY;
                
                // 패턴 ROI 점들 이동
                foreach (var point in item.Roi.PatternPolygonPoints)
                {
                    point.X += deltaX;
                    point.Y += deltaY;
                }
                
                // 바운딩 박스 업데이트
                item.Roi.UpdateBoundingBoxFromPolygon();
                
                // UI 업데이트
                UpdateAllPatternPointPositions();
            }
        }

        private void SearchRoi_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isMovingSearchRoi)
            {
                _isMovingSearchRoi = false;
                (sender as FrameworkElement)?.ReleaseMouseCapture();
            }
        }

        // =============================================================
        // [3] 패턴 폴리곤 관련 이벤트
        // =============================================================
        private void PatternPolygon_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var polygon = sender as Polygon;
            if (polygon?.DataContext is SlidingItem item && _viewModel != null)
            {
                _viewModel.SelectedRoi = item;
                e.Handled = true;
            }
        }

        // 폴리곤 포인트 클릭 (이동)
        private void PolygonPoint_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var ellipse = sender as Ellipse;
            var point = ellipse?.Tag as PolygonPoint;
            if (point != null && _viewModel?.SelectedRoi != null)
            {
                _isMovingPatternRoi = true;
                _patternMoveStartMouse = e.GetPosition(RoiCanvas);
                _patternMoveStartPos = new Point(point.X, point.Y);
                ellipse.CaptureMouse();
                e.Handled = true;
            }
        }

        // 폴리곤 포인트 우클릭 (삭제)
        private void PolygonPoint_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            var ellipse = sender as Ellipse;
            var point = ellipse?.Tag as PolygonPoint;
            if (point != null && _viewModel != null)
            {
                _viewModel.RemovePatternPolygonPoint(point);
                e.Handled = true;
            }
        }

        // 패턴 포인트 이동 처리
        private void PolygonPoint_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isMovingPatternRoi) return;

            var ellipse = sender as Ellipse;
            var point = ellipse?.Tag as PolygonPoint;
            if (point == null || _viewModel?.SelectedRoi == null) return;

            // 렌더링 정보 가져오기
            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            // 패턴 폴리곤 포인트는 검색 ROI 내부 상대 좌표로 저장되어 있음
            // 시작 위치를 이미지 절대 좌표로 변환
            int searchX = _viewModel.SelectedRoi.Roi.SearchX;
            int searchY = _viewModel.SelectedRoi.Roi.SearchY;
            int startAbsX = searchX + (int)_patternMoveStartPos.X;
            int startAbsY = searchY + (int)_patternMoveStartPos.Y;

            // 마우스 이동 거리 계산
            Point current = e.GetPosition(RoiCanvas);
            double diffScreenX = current.X - _patternMoveStartMouse.X;
            double diffScreenY = current.Y - _patternMoveStartMouse.Y;

            // 화면 이동량을 이미지 이동량으로 변환
            int diffRealX = (int)(diffScreenX / info.Scale);
            int diffRealY = (int)(diffScreenY / info.Scale);

            // 새로운 이미지 절대 좌표 계산
            int newAbsX = startAbsX + diffRealX;
            int newAbsY = startAbsY + diffRealY;

            // 이미지 범위 체크
            var bmp = MainImage.Source as BitmapSource;
            if (bmp != null)
            {
                if (newAbsX < 0) newAbsX = 0;
                if (newAbsY < 0) newAbsY = 0;
                if (newAbsX >= bmp.PixelWidth) newAbsX = bmp.PixelWidth - 1;
                if (newAbsY >= bmp.PixelHeight) newAbsY = bmp.PixelHeight - 1;
            }

            // 검색 ROI 내부 상대 좌표로 변환
            int newRelX = newAbsX - searchX;
            int newRelY = newAbsY - searchY;

            // 검색 ROI 범위 내에 있는지 확인
            if (newRelX < 0) newRelX = 0;
            if (newRelY < 0) newRelY = 0;
            if (newRelX > _viewModel.SelectedRoi.Roi.SearchW) newRelX = _viewModel.SelectedRoi.Roi.SearchW;
            if (newRelY > _viewModel.SelectedRoi.Roi.SearchH) newRelY = _viewModel.SelectedRoi.Roi.SearchH;

            point.X = newRelX;
            point.Y = newRelY;
            _viewModel.SelectedRoi.Roi.UpdateBoundingBoxFromPolygon();
            
            // 포인트 위치 업데이트
            if (_pointEllipses.TryGetValue(point, out var movedEllipse))
            {
                var grid = movedEllipse.Parent as Grid;
                if (grid != null)
                {
                    UpdatePatternPointPosition(point, grid);
                }
            }
        }


        private void PolygonPoint_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isMovingPatternRoi)
            {
                _isMovingPatternRoi = false;
                (sender as FrameworkElement)?.ReleaseMouseCapture();
            }
        }

        // =============================================================
        // [4] 검색 영역 리사이즈
        // =============================================================
        private void SearchResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            // 패턴 영역 편집 모드일 때는 검색 ROI 리사이즈 비활성화
            if (_viewModel.IsEditingPatternRoi) return;

            var thumb = sender as Thumb;
            var item = thumb?.DataContext as SlidingItem;
            if (item == null) return;

            // 렌더링 정보 가져오기
            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid || info.Scale == 0) return;

            // 화면 이동량을 이미지 이동량으로 변환
            double dx = e.HorizontalChange / info.Scale;
            double dy = e.VerticalChange / info.Scale;

            double x = item.Roi.SearchX;
            double y = item.Roi.SearchY;
            double w = item.Roi.SearchW;
            double h = item.Roi.SearchH;

            string tag = (thumb.Tag as string) ?? "";
            tag = tag.Replace("Search_", "");

            if (tag.Contains("L")) { double right = x + w; x += dx; w -= dx; if (w < 10) { x = right - 10; w = 10; } }
            if (tag.Contains("R")) { w += dx; if (w < 10) w = 10; }
            if (tag.Contains("T")) { double bottom = y + h; y += dy; h -= dy; if (h < 10) { y = bottom - 10; h = 10; } }
            if (tag.Contains("B")) { h += dy; if (h < 10) h = 10; }

            item.Roi.SearchX = (int)x;
            item.Roi.SearchY = (int)y;
            item.Roi.SearchW = (int)w;
            item.Roi.SearchH = (int)h;
        }

        // =============================================================
        // [5] 패턴 영역 리사이즈 (더 이상 사용하지 않음 - 폴리곤으로 대체)
        // =============================================================
        private void PatternResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
        {
            // 폴리곤 방식으로 변경되어 더 이상 사용하지 않음
        }

        // =============================================================
        // [6] 윈도우 이벤트
        // =============================================================
        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            RoiCanvas.InvalidateVisual();
            UpdateAllPatternPointPositions();
        }
        
        private void RoiCanvas_MouseLeave(object sender, MouseEventArgs e)
        {
            // 폴리곤 모드에서 마우스가 캔버스 밖으로 나가면 처리할 필요 없음 (새 폴더 방식에서는 미리보기가 폴리곤 Shape 내부에서 처리됨)
        }
        
        private void RoiCanvas_MouseEnter(object sender, MouseEventArgs e)
        {
            // 폴리곤 모드에서 마우스가 캔버스로 들어오면 처리할 필요 없음 (새 폴더 방식에서는 미리보기가 폴리곤 Shape 내부에서 처리됨)
        }

        // =============================================================
        // [7] 새 폴더 방식: 폴리곤 그리기 관련 메서드
        // =============================================================
        private void ClearCurrentPolygon()
        {
            if (_currentPolygonShape != null)
            {
                RoiCanvas.Children.Remove(_currentPolygonShape);
                _currentPolygonShape = null;
            }
            _currentPolygonScreenPoints.Clear();
            _isDrawingPolygon = false;
        }

        private void CompletePolygonDrawing()
        {
            if (_viewModel == null || _viewModel.SelectedRoi == null || 
                _viewModel.SelectedRoi.Roi == null)
            {
                MessageBox.Show("ROI가 선택되지 않았습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!_isDrawingPolygon || _currentPolygonScreenPoints.Count < 3)
            {
                MessageBox.Show("폴리곤을 완성하려면 최소 3개 이상의 점이 필요합니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 미리보기용 마지막 점 제거
            if (_currentPolygonShape != null && _currentPolygonShape.Points.Count > _currentPolygonScreenPoints.Count)
            {
                _currentPolygonShape.Points.RemoveAt(_currentPolygonShape.Points.Count - 1);
            }

            var info = TransformRoiHelper.GetRenderInfo(MainImage, ImageContainer.ActualWidth, ImageContainer.ActualHeight);
            if (!info.IsValid) return;

            // RoiCanvas 좌표를 이미지 좌표로 변환
            var imagePoints = new List<System.Windows.Point>();
            foreach (var canvasPoint in _currentPolygonScreenPoints)
            {
                int imageX = TransformRoiHelper.ToImageX(canvasPoint.X, info);
                int imageY = TransformRoiHelper.ToImageY(canvasPoint.Y, info);
                imagePoints.Add(new System.Windows.Point(imageX, imageY));
            }

            // 검색 ROI 내부 상대 좌표로 변환 및 검증
            var searchRoi = _viewModel.SelectedRoi.Roi;
            var relativePoints = new List<System.Windows.Point>();
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;

            foreach (var imagePoint in imagePoints)
            {
                // 검색 ROI 내부 상대 좌표 계산
                int relX = (int)imagePoint.X - searchRoi.SearchX;
                int relY = (int)imagePoint.Y - searchRoi.SearchY;
                
                // 검색 ROI 범위 내에 있는지 확인
                if (relX >= 0 && relX <= searchRoi.SearchW && relY >= 0 && relY <= searchRoi.SearchH)
                {
                    relativePoints.Add(new System.Windows.Point(relX, relY));
                    
                    // 바운딩 박스 계산
                    minX = Math.Min(minX, relX);
                    minY = Math.Min(minY, relY);
                    maxX = Math.Max(maxX, relX);
                    maxY = Math.Max(maxY, relY);
                }
            }

            if (relativePoints.Count < 3)
            {
                MessageBox.Show("폴리곤의 모든 점이 검색 ROI 범위 내에 있어야 합니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 폴리곤의 바운딩 박스를 패턴 ROI로 자동 설정
            int patternW = maxX - minX;
            int patternH = maxY - minY;
            
            if (patternW <= 0 || patternH <= 0)
            {
                MessageBox.Show("폴리곤이 유효하지 않습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 패턴 ROI 설정 (검색 ROI 내부 상대 좌표)
            searchRoi.PatternX = minX;
            searchRoi.PatternY = minY;
            searchRoi.PatternW = patternW;
            searchRoi.PatternH = patternH;

            // 폴리곤 좌표를 검색 ROI 내부 상대 좌표로 저장 (새 폴더 방식)
            // 기존 PatternPolygonPoints를 검색 ROI 내부 상대 좌표로 업데이트
            if (searchRoi.PatternPolygonPoints == null)
            {
                searchRoi.PatternPolygonPoints = new ObservableCollection<PolygonPoint>();
            }
            else
            {
                searchRoi.PatternPolygonPoints.Clear();
            }

            // 검색 ROI 내부 상대 좌표로 저장 (이미지 좌표 기준이 아닌 검색 ROI 내부 상대 좌표)
            foreach (var relPoint in relativePoints)
            {
                searchRoi.PatternPolygonPoints.Add(new PolygonPoint((int)relPoint.X, (int)relPoint.Y));
            }

            // 폴리곤 저장 상태로 표시
            searchRoi.IsPolygonSaved = true;
            
            MessageBox.Show($"폴리곤이 저장되었습니다. ({searchRoi.PatternPolygonPoints.Count}개 점)", "완료", MessageBoxButton.OK, MessageBoxImage.Information);

            ClearCurrentPolygon();
            _viewModel.IsPolygonMode = false;
            
            // UI 업데이트
            UpdatePatternPoints();
        }

        // 저장 버튼 클릭 이벤트 핸들러
        private void CompletePatternPolygonButton_Click(object sender, RoutedEventArgs e)
        {
            // 폴리곤 모드에서 그리기 중이면 완성
            if (_viewModel.IsPolygonMode && _isDrawingPolygon)
            {
                CompletePolygonDrawing();
            }
            else
            {
                // 기존 방식: 저장된 폴리곤 완성
                _viewModel.CompletePatternPolygonCommand.Execute(null);
            }
        }

        // 취소 버튼 클릭 이벤트 핸들러
        private void CancelPatternPolygonButton_Click(object sender, RoutedEventArgs e)
        {
            // 폴리곤 모드에서 그리기 중이면 취소
            if (_viewModel.IsPolygonMode && _isDrawingPolygon)
            {
                ClearCurrentPolygon();
                _viewModel.IsPolygonMode = false;
            }
            else
            {
                // 기존 방식: 저장된 폴리곤 취소
                _viewModel.CancelPatternPolygonCommand.Execute(null);
            }
        }

        // 결과 뷰 모드에서 사용할 버튼 이벤트 핸들러 (공통 헬퍼 클래스 사용)
        private void CaptureCameraButton_Click(object sender, RoutedEventArgs e)
        {
            TestExecutionViewHelper.HandleCaptureCamera(_viewModel);
        }

        private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
        {
            TestExecutionViewHelper.HandleOpenFolder(_viewModel);
        }

        // 검사 실행 버튼 이벤트 핸들러
        private async void RunInspectionButton_Click(object sender, RoutedEventArgs e)
        {
            await TestExecutionViewHelper.HandleRunInspection(_viewModel);
        }

        // 이미지 네비게이션 버튼 이벤트 핸들러 (결과 뷰 모드일 때는 결과 이미지, 아니면 원본 이미지)
        private void PreviousImageButton_Click(object sender, RoutedEventArgs e)
        {
            TestExecutionViewHelper.HandlePreviousImage(_viewModel);
        }

        private void NextImageButton_Click(object sender, RoutedEventArgs e)
        {
            TestExecutionViewHelper.HandleNextImage(_viewModel);
        }

        // 이미지 삭제 버튼 이벤트 핸들러
        private void DeleteSelectedImageButton_Click(object sender, RoutedEventArgs e)
        {
            TestExecutionViewHelper.HandleDeleteSelectedImage(_viewModel);
        }

        private void DeleteAllImagesButton_Click(object sender, RoutedEventArgs e)
        {
            TestExecutionViewHelper.HandleDeleteAllImages(_viewModel);
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            try 
            { 
                WeakReferenceMessenger.Default.Unregister<CloseWindowMessage>(this);
                if (_viewModel != null)
                {
                    _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
                }
                // 포인트 이벤트 구독 해제
                if (_viewModel?.SelectedRoi?.Roi?.PatternPolygonPoints != null)
                {
                    _viewModel.SelectedRoi.Roi.PatternPolygonPoints.CollectionChanged -= PatternPoints_CollectionChanged;
                }
            } 
            catch { }
        }
    }
}
