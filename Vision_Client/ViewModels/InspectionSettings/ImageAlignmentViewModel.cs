using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Vision_Client.Models;
using CommunityToolkit.Mvvm.Messaging;
using Vision_Client.Common.Messages;
using Vision_Client.Common;
using Vision_Client.Models.Domain;
using Vision_Client.Services.Domain;
using Vision_Client.Services.Media;

namespace Vision_Client.ViewModels.InspectionSettings
{
    /// <summary>
    /// 위치보정 (Image Alignment) 설정 ViewModel
    /// 기준점을 설정하여 이미지 간 오프셋 계산
    /// </summary>
    public partial class ImageAlignmentViewModel : ObservableObject
    {
        private Info? _currentInfo;
        private List<Info>? _workList;
        private readonly InfoService _infoService = new InfoService();
        private readonly ImageUploadService _imageUploadService = new ImageUploadService();
        private static readonly HttpClient _httpClient = new HttpClient();

        // 기준 이미지 경로 (reference_image에서 가져옴)
        private string? _templateImageServerPath;

        // ===================== 화면 바인딩 속성 =====================

        [ObservableProperty]
        private BitmapSource? _displayImage;

        public double ImageWidth => DisplayImage?.PixelWidth ?? 0;
        public double ImageHeight => DisplayImage?.PixelHeight ?? 0;

        partial void OnDisplayImageChanged(BitmapSource? value)
        {
            OnPropertyChanged(nameof(ImageWidth));
            OnPropertyChanged(nameof(ImageHeight));
            
            // 이미지 로드 후 FiducialMarks 바인딩 갱신 (컨버터가 이미지 크기에 의존하므로)
            if (value != null)
            {
                RefreshFiducialMarksBinding();
            }
        }
        
        /// <summary>
        /// FiducialMarks 컬렉션의 바인딩을 갱신하여 영역이 다시 그려지도록 함
        /// </summary>
        private void RefreshFiducialMarksBinding()
        {
            // 컬렉션 변경 알림을 통해 ItemsControl 갱신
            var tempMarks = FiducialMarks.ToList();
            var selectedMarkIndex = SelectedMark != null ? FiducialMarks.IndexOf(SelectedMark) : -1;
            
            FiducialMarks.Clear();
            foreach (var mark in tempMarks)
            {
                FiducialMarks.Add(mark);
            }
            
            // 선택 상태 복원
            if (selectedMarkIndex >= 0 && selectedMarkIndex < FiducialMarks.Count)
            {
                SelectedMark = FiducialMarks[selectedMarkIndex];
            }
            else if (FiducialMarks.Count > 0)
            {
                SelectedMark = FiducialMarks[0];
            }
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasMark))]
        [NotifyPropertyChangedFor(nameof(MarkStatusText))]
        [NotifyPropertyChangedFor(nameof(CurrentMark))]
        private ObservableCollection<AlignmentItem> _fiducialMarks = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSelectedMark))]
        private AlignmentItem? _selectedMark;

        // 단일 기준점 관련 속성
        public bool HasMark => FiducialMarks.Count > 0;
        public string MarkStatusText => HasMark ? "✓ 기준점이 설정되었습니다" : "기준점을 설정하세요 (이미지에서 드래그)";
        public FiducialMark? CurrentMark => FiducialMarks.FirstOrDefault()?.Mark;
        
        public string TotalMarksCount => $"기준점: {FiducialMarks.Count}개";
        public bool HasSelectedMark => SelectedMark != null;

        // ===================== 편집 모드 =====================
        [ObservableProperty]
        private bool _isEditingTemplate = true;  // 템플릿 영역 편집

        [ObservableProperty]
        private bool _isEditingSearch = false;   // 검색 영역 편집

        partial void OnIsEditingTemplateChanged(bool value)
        {
            if (value) IsEditingSearch = false;
        }

        partial void OnIsEditingSearchChanged(bool value)
        {
            if (value) IsEditingTemplate = false;
        }

        // ===================== 테스트 결과 =====================
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasTestResult))]
        private string _testResult = "";

        public bool HasTestResult => !string.IsNullOrEmpty(TestResult);

        [ObservableProperty]
        private double _resultDx;

        [ObservableProperty]
        private double _resultDy;

        [ObservableProperty]
        private double _resultRotation;

        [ObservableProperty]
        private double _resultConfidence;

        // ===================== 생성자 =====================
        public ImageAlignmentViewModel()
        {
        }

        // ===================== 이미지 불러오기 =====================

        [RelayCommand]
        private void LoadImage()
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp|모든 파일|*.*"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(openFileDialog.FileName);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    DisplayImage = bitmap;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"이미지 로드 실패: {ex.Message}");
                }
            }
        }

        [RelayCommand]
        private async Task LoadReferenceImage()
        {
            if (_currentInfo == null)
            {
                MessageBox.Show("Info 정보가 없습니다.");
                return;
            }

            try
            {
                string? serverPath = null;
                string? localPath = null;

                // 1. workList에서 "image" 타입의 Info 찾기 (기준 이미지)
                Info? refImageStep = null;
                
                System.Diagnostics.Debug.WriteLine($"[LoadReferenceImage] workList count: {_workList?.Count ?? 0}");
                
                if (_workList != null && _workList.Count > 0)
                {
                    // 기준 이미지는 InspectionType == "image"로 저장됨
                    refImageStep = _workList.FirstOrDefault(i => i.InspectionType == "image");
                    System.Diagnostics.Debug.WriteLine($"[LoadReferenceImage] image 타입 찾음: {refImageStep != null}");
                }

                // 2. 기준 이미지를 못 찾으면 에러 메시지
                if (refImageStep == null)
                {
                    System.Diagnostics.Debug.WriteLine("[LoadReferenceImage] image 타입을 찾지 못함");
                    MessageBox.Show("기준 이미지가 설정되지 않았습니다.\n작업 순서에서 '기준 이미지' 항목을 먼저 설정해주세요.");
                    return;
                }

                // 3. 기준 이미지의 Parameters에서 경로 추출
                if (refImageStep.Parameters is JObject obj)
                {
                    if (obj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var sToken))
                        serverPath = sToken.ToString();
                    if (obj.TryGetValue("TemplateImageLocalPath", StringComparison.OrdinalIgnoreCase, out var lToken))
                        localPath = lToken.ToString();
                        
                    System.Diagnostics.Debug.WriteLine($"[LoadReferenceImage] serverPath: {serverPath}, localPath: {localPath}");
                }

                if (string.IsNullOrWhiteSpace(serverPath) && string.IsNullOrWhiteSpace(localPath))
                {
                    MessageBox.Show("기준 이미지 경로가 설정되지 않았습니다.\n'기준 이미지' 항목에서 이미지를 먼저 업로드해주세요.");
                    return;
                }

                // 기준 이미지 서버 경로 저장 (테스트 실행 시 사용)
                _templateImageServerPath = serverPath;

                // 4. 이미지 로드
                BitmapImage? loadedImage = null;
                if (!string.IsNullOrWhiteSpace(localPath) && File.Exists(localPath))
                {
                    System.Diagnostics.Debug.WriteLine($"[LoadReferenceImage] 로컬 파일에서 로드: {localPath}");
                    loadedImage = LoadBitmapFromPath(localPath);
                }
                else if (!string.IsNullOrWhiteSpace(serverPath))
                {
                    System.Diagnostics.Debug.WriteLine($"[LoadReferenceImage] 서버에서 다운로드: {serverPath}");
                    var imageBytes = await _imageUploadService.DownloadImageAsync(serverPath);
                    if (imageBytes != null)
                    {
                        loadedImage = LoadBitmapFromBytes(imageBytes);
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine("[LoadReferenceImage] 서버에서 다운로드 실패");
                    }
                }

                if (loadedImage != null)
                {
                    DisplayImage = loadedImage;
                    System.Diagnostics.Debug.WriteLine("[LoadReferenceImage] 이미지 로드 성공");
                }
                else
                {
                    MessageBox.Show("기준 이미지를 불러올 수 없습니다.");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[LoadReferenceImage] 예외: {ex.Message}");
                MessageBox.Show($"기준 이미지 로드 실패: {ex.Message}");
            }
        }

        // ===================== 데이터 로드/저장 =====================

        public void LoadData(Info info, List<Info>? workList = null)
        {
            _currentInfo = info;
            _workList = workList;
            
            System.Diagnostics.Debug.WriteLine($"[LoadData] Info Parameters 원본: {info.Parameters}");

            var p = info.GetParams<ImageAlignmentParams>();
            if (p == null)
            {
                p = new ImageAlignmentParams();
            }
            
            System.Diagnostics.Debug.WriteLine($"[LoadData] 파싱된 FiducialMarks 개수: {p.FiducialMarks?.Count ?? 0}");

            FiducialMarks.Clear();
            
            // 단일 기준점만 사용 - 첫 번째 마크만 로드
            if (p.FiducialMarks != null && p.FiducialMarks.Count > 0)
            {
                var mark = p.FiducialMarks[0];
                System.Diagnostics.Debug.WriteLine($"[LoadData] 로드된 Mark: {mark.Name}, Template({mark.TemplateX},{mark.TemplateY},{mark.TemplateW},{mark.TemplateH}), Search({mark.SearchX},{mark.SearchY},{mark.SearchW},{mark.SearchH})");
                
                mark.Id = "mark_1";
                mark.Name = "기준점";
                FiducialMarks.Add(new AlignmentItem { Mark = mark });
                SelectedMark = FiducialMarks[0];
            }
            
            System.Diagnostics.Debug.WriteLine($"[LoadData] FiducialMarks에 추가된 개수: {FiducialMarks.Count}");

            // UI 업데이트
            OnPropertyChanged(nameof(HasMark));
            OnPropertyChanged(nameof(MarkStatusText));
            OnPropertyChanged(nameof(CurrentMark));

            // UI 스레드에서 기준 이미지 로드
            _ = Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                await LoadReferenceImage();
            });
        }

        // ===================== 기준점 관리 =====================

        /// <summary>
        /// 마우스 드래그로 영역 설정 (단일 기준점)
        /// </summary>
        public void AddOrUpdateMarkFromDrag(int x, int y, int w, int h)
        {
            if (w <= 0 || h <= 0) return;

            // 단일 기준점만 유지 - 기존 마크가 없으면 생성
            if (FiducialMarks.Count == 0)
            {
                var newMark = new AlignmentItem
                {
                    Mark = new FiducialMark
                    {
                        Id = "mark_1",
                        Name = "기준점"
                    }
                };
                FiducialMarks.Add(newMark);
                SelectedMark = newMark;
                
                // UI 업데이트
                OnPropertyChanged(nameof(HasMark));
                OnPropertyChanged(nameof(MarkStatusText));
                OnPropertyChanged(nameof(CurrentMark));
            }

            var mark = FiducialMarks[0];

            if (IsEditingTemplate)
            {
                // 템플릿 영역 설정
                mark.Mark.TemplateX = x;
                mark.Mark.TemplateY = y;
                mark.Mark.TemplateW = w;
                mark.Mark.TemplateH = h;

                // 검색 영역 자동 설정 (템플릿 영역이 새로 설정될 때)
                int margin = Math.Max(w, h);
                mark.Mark.SearchX = Math.Max(0, x - margin);
                mark.Mark.SearchY = Math.Max(0, y - margin);
                mark.Mark.SearchW = w + margin * 2;
                mark.Mark.SearchH = h + margin * 2;
            }
            else if (IsEditingSearch)
            {
                // 검색 영역만 설정
                mark.Mark.SearchX = x;
                mark.Mark.SearchY = y;
                mark.Mark.SearchW = w;
                mark.Mark.SearchH = h;
            }
            
            // CurrentMark 바인딩 갱신
            OnPropertyChanged(nameof(CurrentMark));
        }

        /// <summary>
        /// 기준점 초기화
        /// </summary>
        [RelayCommand]
        private void ResetMark()
        {
            FiducialMarks.Clear();
            SelectedMark = null;
            OnPropertyChanged(nameof(HasMark));
            OnPropertyChanged(nameof(MarkStatusText));
            OnPropertyChanged(nameof(CurrentMark));
        }

        [RelayCommand]
        private void AddMark()
        {
            var newMark = new AlignmentItem
            {
                Mark = new FiducialMark
                {
                    Id = GetNextMarkId(),
                    Name = GetNextMarkName(),
                    TemplateX = 100, TemplateY = 100, TemplateW = 80, TemplateH = 80,
                    SearchX = 50, SearchY = 50, SearchW = 200, SearchH = 200
                }
            };
            FiducialMarks.Add(newMark);
            SelectedMark = newMark;
        }

        [RelayCommand]
        private void RemoveMark()
        {
            if (SelectedMark != null)
            {
                FiducialMarks.Remove(SelectedMark);
                SelectedMark = FiducialMarks.FirstOrDefault();
            }
        }

        private string GetNextMarkId()
        {
            int max = 0;
            foreach (var item in FiducialMarks)
            {
                var id = item.Mark?.Id ?? "";
                if (string.IsNullOrEmpty(id)) continue;
                var digits = new string(id.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out int n) && n > max) max = n;
            }
            return $"fm_{max + 1:00}";
        }

        private string GetNextMarkName()
        {
            int max = 0;
            foreach (var item in FiducialMarks)
            {
                var name = item.Mark?.Name ?? "";
                if (string.IsNullOrEmpty(name)) continue;
                var digits = new string(name.Where(char.IsDigit).ToArray());
                if (int.TryParse(digits, out int n) && n > max) max = n;
            }
            return $"기준점 {max + 1}";
        }

        // ===================== 테스트 실행 =====================

        [RelayCommand]
        private async Task Test()
        {
            System.Diagnostics.Debug.WriteLine("=== [Test] 테스트 시작 ===");
            
            if (FiducialMarks.Count == 0)
            {
                MessageBox.Show("기준점을 먼저 설정해주세요.");
                return;
            }
            
            System.Diagnostics.Debug.WriteLine($"[Test] FiducialMarks 개수: {FiducialMarks.Count}");
            foreach (var mark in FiducialMarks)
            {
                System.Diagnostics.Debug.WriteLine($"[Test] 기준점: {mark.Mark.Name}");
                System.Diagnostics.Debug.WriteLine($"  - 템플릿: X={mark.Mark.TemplateX}, Y={mark.Mark.TemplateY}, W={mark.Mark.TemplateW}, H={mark.Mark.TemplateH}");
                System.Diagnostics.Debug.WriteLine($"  - 검색영역: X={mark.Mark.SearchX}, Y={mark.Mark.SearchY}, W={mark.Mark.SearchW}, H={mark.Mark.SearchH}");
            }

            // 기준 이미지 경로 확인
            System.Diagnostics.Debug.WriteLine($"[Test] _templateImageServerPath: {_templateImageServerPath ?? "null"}");
            
            if (string.IsNullOrWhiteSpace(_templateImageServerPath))
            {
                // workList에서 다시 찾기
                System.Diagnostics.Debug.WriteLine($"[Test] workList에서 기준 이미지 경로 찾기...");
                if (_workList != null)
                {
                    System.Diagnostics.Debug.WriteLine($"[Test] workList 개수: {_workList.Count}");
                    foreach (var info in _workList)
                    {
                        System.Diagnostics.Debug.WriteLine($"[Test] - InspectionType: {info.InspectionType}, Name: {info.Name}");
                    }
                    
                    var refImageStep = _workList.FirstOrDefault(i => i.InspectionType == "image");
                    if (refImageStep?.Parameters is JObject obj)
                    {
                        System.Diagnostics.Debug.WriteLine($"[Test] reference_image Parameters: {obj}");
                        if (obj.TryGetValue("TemplateImagePath", StringComparison.OrdinalIgnoreCase, out var token))
                            _templateImageServerPath = token.ToString();
                    }
                }

                if (string.IsNullOrWhiteSpace(_templateImageServerPath))
                {
                    MessageBox.Show("기준 이미지 경로를 찾을 수 없습니다.\n기준 이미지를 먼저 설정해주세요.");
                    return;
                }
            }
            
            System.Diagnostics.Debug.WriteLine($"[Test] 최종 템플릿 경로: {_templateImageServerPath}");

            // 테스트 이미지 선택
            var openFileDialog = new OpenFileDialog
            {
                Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp|모든 파일|*.*",
                Title = "테스트 이미지 선택"
            };

            if (openFileDialog.ShowDialog() != true) return;
            
            System.Diagnostics.Debug.WriteLine($"[Test] 선택된 테스트 이미지: {openFileDialog.FileName}");

            try
            {
                TestResult = "테스트 실행 중...";

                // 테스트 이미지 업로드
                System.Diagnostics.Debug.WriteLine("[Test] 테스트 이미지 업로드 중...");
                var testUploadResult = await _imageUploadService.UploadImageAsync(openFileDialog.FileName);
                if (testUploadResult == null || !testUploadResult.Success)
                {
                    System.Diagnostics.Debug.WriteLine("[Test] 테스트 이미지 업로드 실패!");
                    TestResult = "❌ 테스트 이미지 업로드 실패";
                    return;
                }
                System.Diagnostics.Debug.WriteLine($"[Test] 업로드 성공: {testUploadResult.FilePath}");

                // 위치보정 API 호출
                var request = new
                {
                    template_image_path = _templateImageServerPath,
                    test_image_path = testUploadResult.FilePath,
                    fiducial_marks = FiducialMarks.Select(m => new
                    {
                        name = m.Mark.Name,
                        template_x = m.Mark.TemplateX,
                        template_y = m.Mark.TemplateY,
                        template_w = m.Mark.TemplateW,
                        template_h = m.Mark.TemplateH,
                        search_x = m.Mark.SearchX,
                        search_y = m.Mark.SearchY,
                        search_w = m.Mark.SearchW,
                        search_h = m.Mark.SearchH
                    }).ToList()
                };

                var json = JsonConvert.SerializeObject(request, Formatting.Indented);
                System.Diagnostics.Debug.WriteLine($"[Test] API 요청 JSON:\n{json}");
                
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var apiUrl = $"{Constants.ApiBaseUrl}/inspections/alignment/align";
                System.Diagnostics.Debug.WriteLine($"[Test] API URL: {apiUrl}");
                
                var response = await _httpClient.PostAsync(apiUrl, content);
                var resultJson = await response.Content.ReadAsStringAsync();
                System.Diagnostics.Debug.WriteLine($"[Test] API 응답 ({response.StatusCode}):\n{resultJson}");

                if (response.IsSuccessStatusCode)
                {
                    var result = JsonConvert.DeserializeObject<AlignmentResult>(resultJson);

                    if (result != null && result.Success)
                    {
                        ResultDx = result.Dx;
                        ResultDy = result.Dy;
                        ResultRotation = result.RotationDeg;
                        ResultConfidence = result.Confidence;
                        TestResult = $"✅ 성공! dx={result.Dx:F1}, dy={result.Dy:F1}, 회전={result.RotationDeg:F2}°, 신뢰도={result.Confidence:F3}";
                    }
                    else
                    {
                        TestResult = $"❌ 실패: {result?.Message ?? "기준점을 찾을 수 없습니다."}";
                    }
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    TestResult = $"❌ API 오류: {response.StatusCode}\n{errorContent}";
                }
            }
            catch (Exception ex)
            {
                TestResult = $"❌ 오류: {ex.Message}";
            }
        }

        // ===================== 저장/닫기 =====================

        [RelayCommand]
        private Task Save(Window window)
        {
            if (_currentInfo == null) return Task.CompletedTask;

            JObject existingParams = _currentInfo.Parameters as JObject ?? new JObject();

            var alignmentParams = new ImageAlignmentParams
            {
                FiducialMarks = FiducialMarks.Select(m => m.Mark).ToList(),
                Enabled = true
            };
            
            System.Diagnostics.Debug.WriteLine($"[Save] 저장할 FiducialMarks 개수: {alignmentParams.FiducialMarks.Count}");
            foreach (var mark in alignmentParams.FiducialMarks)
            {
                System.Diagnostics.Debug.WriteLine($"[Save] Mark: {mark.Name}, Template({mark.TemplateX},{mark.TemplateY},{mark.TemplateW},{mark.TemplateH}), Search({mark.SearchX},{mark.SearchY},{mark.SearchW},{mark.SearchH})");
            }

            var newJson = JObject.FromObject(alignmentParams);
            System.Diagnostics.Debug.WriteLine($"[Save] 저장할 JSON: {newJson}");
            
            foreach (var prop in newJson.Properties())
            {
                existingParams[prop.Name] = prop.Value;
            }

            _currentInfo.Parameters = existingParams;
            WeakReferenceMessenger.Default.Send(new CloseWindowMessage(true));
            return Task.CompletedTask;
        }

        [RelayCommand]
        private void Close(Window window)
        {
            WeakReferenceMessenger.Default.Send(new CloseWindowMessage(false));
        }

        // ===================== 헬퍼 =====================

        private BitmapImage? LoadBitmapFromPath(string path)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(path);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch { return null; }
        }

        private BitmapImage? LoadBitmapFromBytes(byte[] bytes)
        {
            try
            {
                var bitmap = new BitmapImage();
                using (var stream = new MemoryStream(bytes))
                {
                    bitmap.BeginInit();
                    bitmap.StreamSource = stream;
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();
                }
                return bitmap;
            }
            catch { return null; }
        }
    }
}
