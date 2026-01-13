using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Basler.Pylon; // SDK 필수
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

namespace VisionSystem
{
    // 메인 윈도우: 카메라 초기화, 오픈, 트리거 촬영, 이미지 표시 등을 담당
    public partial class MainWindow : Window
    {
        // 현재 사용 중인 카메라 객체
        private Camera camera = null;

        // 연결된 카메라 목록 정보
        private IList<ICameraInfo> availableCameras = new List<ICameraInfo>();

        // XAML에서 찾는 UI 컨트롤(빌드 설정에 따라 자동 필드가 생성되지 않을 수 있어 런타임에 찾아 사용)
        private ComboBox _cmbCameras;
        private TextBox _txtLog;

        // 생성자: UI 초기화 후 카메라 목록을 조회한다
        public MainWindow()
        {
            InitializeComponent();

            // XAML에서 이름으로 컨트롤을 찾아 필드에 연결
            try
            {
                _cmbCameras = this.FindName("cmbCameras") as ComboBox;
                _txtLog = this.FindName("txtLog") as TextBox;
            }
            catch { }

            // 카메라 목록 초기화
            InitCamera();
        }

        // 로그를 출력하고 UI의 텍스트 박스에도 추가한다
        private void Log(string message)
        {
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}";
            Debug.WriteLine(line);
            try
            {
                // UI 스레드에서 텍스트 박스에 로그를 추가
                Dispatcher.Invoke(() =>
                {
                    if (_txtLog != null)
                    {
                        _txtLog.AppendText(line + Environment.NewLine);
                        _txtLog.ScrollToEnd();
                    }
                });
            }
            catch { }
        }

        // 카메라 목록을 찾아 ComboBox에 반영한다
        private void InitCamera()
        {
            try
            {
                // 연결된 카메라를 열거
                availableCameras = CameraFinder.Enumerate();
                if (availableCameras == null || availableCameras.Count == 0)
                {
                    MessageBox.Show("카메라를 찾을 수 없습니다. 카메라가 연결되어 있고 Pylon 드라이버가 설치되어 있는지 확인하세요.");
                    Log("No cameras found.");
                    return;
                }

                // ComboBox에 표시할 문자열 리스트 생성
                var items = availableCameras.Select(ci =>
                {
                    string friendly = ci.ContainsKey(CameraInfoKey.FriendlyName) ? ci[CameraInfoKey.FriendlyName] : "Unknown";
                    string serial = ci.ContainsKey(CameraInfoKey.SerialNumber) ? ci[CameraInfoKey.SerialNumber] : "-";
                    return $"{friendly} (S/N: {serial})";
                }).ToList();

                // ComboBox에 바인딩 및 첫 항목 선택
                if (_cmbCameras != null)
                {
                    _cmbCameras.ItemsSource = items;
                    _cmbCameras.SelectedIndex = 0; // 첫 카메라 자동 선택
                }

                Log($"Found {availableCameras.Count} camera(s).");
            }
            catch (Exception ex)
            {
                MessageBox.Show("카메라 초기화 중 오류: " + ex.Message);
                Log("InitCamera error: " + ex.ToString());
            }
        }

        // 선택한 인덱스의 카메라를 오픈하고 파라미터를 설정한다
        private void OpenCameraByIndex(int index)
        {
            if (index < 0 || index >= availableCameras.Count) return;

            try
            {
                // 이미 같은 카메라가 열려있으면 재오픈하지 않음
                try
                {
                    if (camera != null && camera.IsOpen)
                    {
                        var currentSerial = camera.CameraInfo.ContainsKey(CameraInfoKey.SerialNumber) ? camera.CameraInfo[CameraInfoKey.SerialNumber] : null;
                        var newSerial = availableCameras[index].ContainsKey(CameraInfoKey.SerialNumber) ? availableCameras[index][CameraInfoKey.SerialNumber] : null;
                        if (!string.IsNullOrEmpty(currentSerial) && currentSerial == newSerial)
                        {
                            Log("Selected camera already open: " + newSerial);
                            return;
                        }
                    }
                }
                catch { }

                // 기존 카메라가 열려있다면 정리
                try
                {
                    if (camera != null)
                    {
                        if (camera.StreamGrabber.IsGrabbing) camera.StreamGrabber.Stop();
                        if (camera.IsOpen) camera.Close();
                        camera.Dispose();
                        camera = null;
                    }
                }
                catch (Exception ex)
                {
                    Log("Error closing previous camera: " + ex.Message);
                }

                // 새로운 카메라 객체 생성 및 오픈
                var camInfo = availableCameras[index];
                camera = new Camera(camInfo);
                camera.Open();

                // 기본 파라미터 설정 (노출 시간 등)
                if (camera.Parameters.Contains(PLCamera.ExposureTimeAbs))
                    camera.Parameters[PLCamera.ExposureTimeAbs].SetValue(30000);
                else if (camera.Parameters.Contains(PLCamera.ExposureTime))
                    camera.Parameters[PLCamera.ExposureTime].SetValue(30000);

                // AcquisitionMode 설정(가능한 경우)
                if (camera.Parameters.Contains(PLCamera.AcquisitionMode))
                {
                    try { camera.Parameters[PLCamera.AcquisitionMode].SetValue(PLCamera.AcquisitionMode.SingleFrame); }
                    catch { }
                }

                // 소프트웨어 트리거로 설정
                if (camera.Parameters.Contains(PLCamera.TriggerMode) && camera.Parameters.Contains(PLCamera.TriggerSource))
                {
                    try
                    {
                        // 트리거 모드를 끈 뒤 트리거 소스를 소프트웨어로 설정하고 다시 켠다
                        camera.Parameters[PLCamera.TriggerMode].SetValue(PLCamera.TriggerMode.Off);
                        camera.Parameters[PLCamera.TriggerSource].SetValue(PLCamera.TriggerSource.Software);
                        camera.Parameters[PLCamera.TriggerMode].SetValue(PLCamera.TriggerMode.On);
                    }
                    catch (Exception ex)
                    {
                        Log("Trigger setup warning: " + ex.Message);
                        MessageBox.Show("트리거 설정 중 경고: " + ex.Message);
                    }
                }
                else
                {
                    MessageBox.Show("카메라가 트리거 파라미터를 지원하지 않습니다.");
                    Log("Selected camera does not support trigger parameters.");
                }

                // StreamGrabber 시작
                try
                {
                    if (!camera.StreamGrabber.IsGrabbing) camera.StreamGrabber.Start();
                    Log($"Camera opened and StreamGrabber started: {camInfo[CameraInfoKey.FriendlyName]}");
                }
                catch (Exception ex)
                {
                    Log("StreamGrabber start error: " + ex.ToString());
                    MessageBox.Show("Stream start 실패: " + ex.Message);
                }
            }
            catch (Exception ex)
            {
                Log("OpenCamera error: " + ex.ToString());
                MessageBox.Show("카메라 열기 실패: " + ex.Message);
            }
        }

        // Refresh 버튼 클릭: 카메라 목록 재조회
        private void btnRefresh_Click(object sender, RoutedEventArgs e)
        {
            InitCamera();
        }

        // ComboBox 선택 변경 이벤트: 선택된 인덱스의 카메라 오픈
        private void cmbCameras_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (_cmbCameras != null && _cmbCameras.SelectedIndex >= 0)
            {
                OpenCameraByIndex(_cmbCameras.SelectedIndex);
            }
        }

        // 촬영 버튼 클릭: 소프트웨어 트리거를 전송하고 결과 이미지를 받아서 화면에 표시
        private void btnCapture_Click(object sender, RoutedEventArgs e)
        {
            if (camera == null || !camera.IsOpen)
            {
                MessageBox.Show("카메라가 열려있지 않습니다. 카메라를 선택하고 다시 시도하세요.");
                return;
            }

            // 전체 경과 시간 측정 시작 (버튼 클릭 시점)
            var swTotal = Stopwatch.StartNew();
            long last = 0; // 마지막 체크포인트 시간(밀리초)

            try
            {
                Log("Capture: 시작");

                // StreamGrabber가 실행 중인지 확인, 아니면 시작
                if (!camera.StreamGrabber.IsGrabbing)
                {
                    try { camera.StreamGrabber.Start(); } catch { }
                }
                Log($"Capture: StreamGrabber ensure - elapsed {swTotal.ElapsedMilliseconds} ms (delta {swTotal.ElapsedMilliseconds - last} ms)"); last = swTotal.ElapsedMilliseconds;

                bool triggered = false;

                // 트리거 준비 상태 대기 (타임아웃 처리: Return 사용하여 예외 방지)
                bool ready = false;
                try
                {
                    // 두 번 호출되어 있는 부분은 원래 재시도 로직 의도
                    Log($"Capture: WaitForFrameTriggerReady #1 start - {swTotal.ElapsedMilliseconds} ms");
                    ready = camera.WaitForFrameTriggerReady(10, TimeoutHandling.Return);
                    Log($"Capture: WaitForFrameTriggerReady #1 end - {swTotal.ElapsedMilliseconds} ms (result={ready})"); last = swTotal.ElapsedMilliseconds;

                    // 추가 대기 호출(기존 코드 보존)
                    Log($"Capture: WaitForFrameTriggerReady #2 start - {swTotal.ElapsedMilliseconds} ms");
                    ready = camera.WaitForFrameTriggerReady(20, TimeoutHandling.Return);
                    Log($"Capture: WaitForFrameTriggerReady #2 end - {swTotal.ElapsedMilliseconds} ms (result={ready})"); last = swTotal.ElapsedMilliseconds;
                }
                catch (Exception ex) { ready = false; Log("Capture: WaitForFrameTriggerReady exception: " + ex.Message); }

                if (!ready)
                {
                    Log($"Capture: Trigger not ready after initial waits - {swTotal.ElapsedMilliseconds} ms");

                    // 준비가 안되면 StreamGrabber를 재시작 후 재시도
                    try
                    {
                        if (camera.StreamGrabber.IsGrabbing)
                        {
                            camera.StreamGrabber.Stop();
                        }
                    }
                    catch { }

                    try
                    {
                        camera.StreamGrabber.Start();
                    }
                    catch { }

                    try
                    {
                        Log($"Capture: WaitForFrameTriggerReady retry #1 start - {swTotal.ElapsedMilliseconds} ms");
                        // 재시도 대기 (기존 값 유지)
                        ready = camera.WaitForFrameTriggerReady(3000, TimeoutHandling.Return);
                        Log($"Capture: WaitForFrameTriggerReady retry #1 end - {swTotal.ElapsedMilliseconds} ms (result={ready})"); last = swTotal.ElapsedMilliseconds;

                        Log($"Capture: WaitForFrameTriggerReady retry #2 start - {swTotal.ElapsedMilliseconds} ms");
                        ready = camera.WaitForFrameTriggerReady(500, TimeoutHandling.Return);
                        Log($"Capture: WaitForFrameTriggerReady retry #2 end - {swTotal.ElapsedMilliseconds} ms (result={ready})"); last = swTotal.ElapsedMilliseconds;
                    }
                    catch (Exception ex) { ready = false; Log("Capture: WaitForFrameTriggerReady retry exception: " + ex.Message); }
                }

                if (!ready)
                {
                    MessageBox.Show("카메라가 트리거 준비 상태가 아닙니다. 잠시 후 다시 시도하세요.");
                    Log("Trigger not ready when capturing.");
                    return;
                }

                Log($"Capture: Before ExecuteSoftwareTrigger - {swTotal.ElapsedMilliseconds} ms");

                // 소프트웨어 트리거 실행
                try
                {
                    camera.ExecuteSoftwareTrigger();
                    triggered = true;
                }
                catch (Exception ex)
                {
                    MessageBox.Show("소프트웨어 트리거 실행 실패: " + ex.Message);
                    Log("ExecuteSoftwareTrigger error: " + ex.ToString());
                    return;
                }

                Log($"Capture: After ExecuteSoftwareTrigger - {swTotal.ElapsedMilliseconds} ms (delta {swTotal.ElapsedMilliseconds - last} ms)"); last = swTotal.ElapsedMilliseconds;

                if (!triggered)
                {
                    MessageBox.Show("트리거를 실행하지 못했습니다.");
                    Log("Trigger not executed.");
                    return;
                }

                // StreamGrabber에서 결과를 가져온다 (타임아웃 설정 있음)
                IGrabResult result = null;
                try
                {
                    Log($"Capture: RetrieveResult start - {swTotal.ElapsedMilliseconds} ms");
                    result = camera.StreamGrabber.RetrieveResult(5000, TimeoutHandling.Return);
                    Log($"Capture: RetrieveResult end - {swTotal.ElapsedMilliseconds} ms (result null? {result==null})"); last = swTotal.ElapsedMilliseconds;
                }
                catch (Exception ex)
                {
                    MessageBox.Show("이미지 수신 중 오류: " + ex.Message);
                    Log("RetrieveResult error: " + ex.ToString());
                    return;
                }

                if (result == null)
                {
                    MessageBox.Show("이미지를 가져오지 못했습니다 (타임아웃). 잠시 후 다시 시도하세요.");
                    Log("RetrieveResult returned null (timeout).");
                    return;
                }

                // 이미지를 정상적으로 받았으므로 측정 종료 및 로그 출력
                swTotal.Stop();
                Log($"Capture elapsed (click -> image ready): {swTotal.ElapsedMilliseconds} ms");

                using (result)
                {
                    if (result.GrabSucceeded)
                    {
                        var swConvert = Stopwatch.StartNew();
                        // 화면에 표시할 BitmapImage로 변환
                        imgDisplay.Source = ConvertToBitmapImage(result);
                        swConvert.Stop();
                        Log($"Capture: ConvertToBitmapImage elapsed: {swConvert.ElapsedMilliseconds} ms");

                        Log("Image displayed.");
                    }
                    else
                    {
                        MessageBox.Show("촬영 실패: " + result.ErrorCode + " " + result.ErrorDescription);
                        Log("Grab failed: " + result.ErrorCode + " " + result.ErrorDescription);
                    }
                }
            }
            catch (Exception ex)
            {
                // 예외 발생 시 측정 중지 및 로그
                swTotal.Stop();
                Log($"Capture failed after {swTotal.ElapsedMilliseconds} ms: {ex}");
                MessageBox.Show("촬영 에러: " + ex.ToString());
            }
        }

        // 이미지 변환 함수: GrabResult의 이미지를 메모리에서 변환하여 BitmapSource로 반환
        // - 디스크 I/O와 PNG 인코딩을 제거하고 WriteableBitmap으로 직접 픽셀을 써서 성능 개선
        private BitmapSource ConvertToBitmapImage(IGrabResult grabResult)
        {
            // 결과가 유효하지 않으면 null 반환
            if (grabResult == null || !grabResult.GrabSucceeded) return null;

            try
            {
                // PixelDataConverter를 사용하여 픽셀 데이터를 변환
                var converter = new PixelDataConverter();
                converter.OutputPixelFormat = PixelType.BGR8packed; // 3바이트 B,G,R

                int width = (int)grabResult.Width;
                int height = (int)grabResult.Height;
                int stride = width * 3; // BGR8 = 3 bytes per pixel
                byte[] buffer = new byte[stride * height];

                // grabResult의 이미지 데이터를 buffer로 변환
                converter.Convert(buffer, grabResult);

                // WriteableBitmap에 직접 픽셀을 씀
                var wb = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr24, null);
                wb.WritePixels(new Int32Rect(0, 0, width, height), buffer, stride, 0);
                wb.Freeze();

                return wb;
            }
            catch
            {
                // 변환 실패 시 null 반환
                return null;
            }
        }

        // 프로그램 종료 시 카메라 및 스트리머 정리
        protected override void OnClosed(EventArgs e)
        {
            try
            {
                if (camera != null)
                {
                    // 스트리머가 동작 중이면 중지
                    try
                    {
                        if (camera.StreamGrabber.IsGrabbing)
                        {
                            camera.StreamGrabber.Stop(); // 엔진 끄기
                        }
                    }
                    catch { }

                    try { if (camera.IsOpen) camera.Close(); } catch { }
                    try { camera.Dispose(); } catch { }
                }
            }
            catch { }
            base.OnClosed(e);
        }
    }
}