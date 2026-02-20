using Basler.Pylon;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows; // Int32Rect 등 사용
using System.Windows.Media;
using System.Windows.Media.Imaging;
using VisionSystem.Models;
using VisionSystem.Models.Frame;
using System.Threading;

namespace Vision_Client.Services.Cameras
{
    public class BaslerCameraService : ICameraService
    {
        // 로그 헬퍼 메서드 (콘솔 + Output 창 둘 다 출력)
        private static void Log(string message)
        {
            Console.WriteLine(message);
            System.Diagnostics.Debug.WriteLine(message);
        }

        private Camera _camera;
        private PixelDataConverter _converter = new PixelDataConverter();
        private TaskCompletionSource<bool>? _captureCompletionSource;

        // 동시성 보호
        private readonly object _captureLock = new object();
        private bool _isCapturing = false;

        // 이미지 변환 버퍼 캐싱
        private byte[]? _bufferCache = null;
        private int _bufferCacheSize = 0;
        private readonly object _bufferLock = new object();

        public event EventHandler<VisionFrame> FrameCaptured;

        public bool IsConnected => _camera != null && _camera.IsOpen;

        public List<string> EnumerateCameras()
        {
            return CameraFinder.Enumerate()
                .Select(c => $"{c[CameraInfoKey.FriendlyName]} ({c[CameraInfoKey.SerialNumber]})")
                .ToList();
        }

        public bool Connect(string serialNumber)
        {
            try
            {
                Log("=== [Connect] 카메라 연결 시작 ===");
                
                var cameras = CameraFinder.Enumerate();
                Log($"[Connect] 발견된 카메라 수: {cameras.Count}");
                
                if (cameras.Count == 0)
                {
                    Log("[Connect] 카메라가 발견되지 않음");
                    return false;
                }

                _camera = new Camera(cameras[0]);
                _camera.Open();
                Log("[Connect] 카메라 열기 성공");

                // ⭐ 카메라 최대 해상도로 설정
                try
                {
                    // 카메라 최대 Width/Height 확인
                    var maxWidth = _camera.Parameters[PLCamera.WidthMax].GetValue();
                    var maxHeight = _camera.Parameters[PLCamera.HeightMax].GetValue();
                    
                    Log($"[Connect] 카메라 최대 해상도: {maxWidth}x{maxHeight}");
                    
                    // 최대 해상도로 설정 (전체 센서 사용)
                    _camera.Parameters[PLCamera.Width].SetValue(maxWidth);
                    _camera.Parameters[PLCamera.Height].SetValue(maxHeight);
                    
                    // 오프셋 0으로 설정 (전체 센서 영역 사용
                    _camera.Parameters[PLCamera.OffsetX].SetValue(0);
                    _camera.Parameters[PLCamera.OffsetY].SetValue(0);
                    
                    var currentWidth = _camera.Parameters[PLCamera.Width].GetValue();
                    var currentHeight = _camera.Parameters[PLCamera.Height].GetValue();
                    
                    Log($"[Connect] 현재 해상도: {currentWidth}x{currentHeight}");
                }
                catch (Exception ex)
                {
                    Log($"[Connect] 해상도 설정 경고: {ex.Message}");
                }

                // 기본 모드: 검사 중심으로 SingleFrame + Software Trigger
                try { _camera.Parameters[PLCamera.AcquisitionMode].SetValue(PLCamera.AcquisitionMode.SingleFrame); } catch { }
                try { _camera.Parameters[PLCamera.TriggerMode].SetValue(PLCamera.TriggerMode.On); } catch { }
                try { _camera.Parameters[PLCamera.TriggerSource].SetValue(PLCamera.TriggerSource.Software); } catch { }
                Log("[Connect] 카메라 모드 설정: SingleFrame + TriggerMode On + Software");

                // 그랩 콜백 등록
                _camera.StreamGrabber.ImageGrabbed -= OnImageGrabbed;
                _camera.StreamGrabber.ImageGrabbed += OnImageGrabbed;
                Log("[Connect] OnImageGrabbed 이벤트 등록 완료");
                Log("=== [Connect] 카메라 연결 완료 ===\n");

                return true;
            }
            catch (Exception ex)
            {
                Log($"[Connect] 실패: {ex.Message}");
                return false;
            }
        }

        public void Disconnect()
        {
            if (_camera != null)
            {
                try { if (_camera.StreamGrabber.IsGrabbing) _camera.StreamGrabber.Stop(); } catch { }
                try { _camera.StreamGrabber.ImageGrabbed -= OnImageGrabbed; } catch { }
                try { _camera.Close(); } catch { }
                try { _camera.Dispose(); } catch { }
                _camera = null;
            }

            // 버퍼 캐시 정리
            lock (_bufferLock)
            {
                _bufferCache = null;
                _bufferCacheSize = 0;
            }

            Log("[Disconnect] 버퍼 캐시 정리 완료");
        }

        // 단일 촬영 요청: 소프트웨어 트리거 실행
        public async Task TriggerOnceAsync()
        {
            Log("\n=== [TriggerOnceAsync] 단일 촬영 시작 ===");
            
            if (!IsConnected)
            {
                Log("[TriggerOnceAsync] 카메라 미연결 상태");
                return;
            }

            // 동시 호출 방지
            lock (_captureLock)
            {
                if (_isCapturing)
                {
                    Log("[TriggerOnceAsync] ⚠️ 이미 촬영 중입니다. 요청 무시됨.");
                    return;
                }
                _isCapturing = true;
            }

            var captureCompletionSource = new TaskCompletionSource<bool>();

            try
            {
                // ✅ Task.Run 제거, 직접 실행

                // 현재 그랩 상태 확인
                bool wasGrabbing = false;
                try { wasGrabbing = _camera.StreamGrabber.IsGrabbing; } catch { }
                Log($"[TriggerOnceAsync] 현재 그랩 상태: {wasGrabbing}");

                bool startedHere = false;

                // SingleFrame + Software Trigger 모드 설정
                Log("[TriggerOnceAsync] 카메라 모드 설정: SingleFrame + Trigger On");
                try { _camera.Parameters[PLCamera.AcquisitionMode].SetValue(PLCamera.AcquisitionMode.SingleFrame); } catch { }
                try { _camera.Parameters[PLCamera.TriggerMode].SetValue(PLCamera.TriggerMode.On); } catch { }
                try { _camera.Parameters[PLCamera.TriggerSource].SetValue(PLCamera.TriggerSource.Software); } catch { }

                // ✅ 필드에 할당 (OnImageGrabbed 콜백에서 접근용)
                _captureCompletionSource = captureCompletionSource;

                // StreamGrabber 시작 (아직 실행 중이 아니면)
                try
                {
                    if (!_camera.StreamGrabber.IsGrabbing)
                    {
                        _camera.StreamGrabber.Start(GrabStrategy.OneByOne, GrabLoop.ProvidedByStreamGrabber);
                        startedHere = true;
                        Log("[TriggerOnceAsync] StreamGrabber 시작함 (OneByOne)");
                    }
                    else
                    {
                        Log("[TriggerOnceAsync] StreamGrabber 이미 실행 중");
                    }
                }
                catch (Exception ex)
                {
                    Log($"[TriggerOnceAsync] StreamGrabber 시작 오류: {ex.Message}");
                    return;
                }

                // 소프트웨어 트리거 실행
                Log("[TriggerOnceAsync] ExecuteSoftwareTrigger 호출");
                try
                {
                    _camera.ExecuteSoftwareTrigger();
                    Log("[TriggerOnceAsync] ExecuteSoftwareTrigger 완료");
                }
                catch (Exception ex)
                {
                    Log($"[TriggerOnceAsync] ExecuteSoftwareTrigger 오류: {ex.Message}");
                    return;
                }

                // ✅ WaitAsync + CancellationToken 사용 (타임아웃 개선)
                Log("[TriggerOnceAsync] 프레임 수신 대기 중 (최대 5000ms)...");

                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                {
                    try
                    {
                        await captureCompletionSource.Task.WaitAsync(cts.Token);
                        Log("[TriggerOnceAsync] ✓ 프레임 수신 완료!");
                    }
                    catch (OperationCanceledException)
                    {
                        Log($"[TriggerOnceAsync] ⚠️ 타임아웃: 5초 내에 프레임을 받지 못함");
                        Log($"[TriggerOnceAsync] StreamGrabber.IsGrabbing={_camera.StreamGrabber.IsGrabbing}");
                    }
                    catch (Exception ex)
                    {
                        Log($"[TriggerOnceAsync] 대기 중 예외: {ex.Message}");
                    }
                }

                // ✅ Task.Delay 사용 (비동기 일관성)
                await Task.Delay(200);

                // StreamGrabber 중지 (이 메서드에서 시작했으면)
                if (startedHere)
                {
                    try
                    {
                        if (_camera.StreamGrabber.IsGrabbing)
                        {
                            _camera.StreamGrabber.Stop();
                            Log("[TriggerOnceAsync] StreamGrabber 중지함");
                        }
                    }
                    catch (Exception ex)
                    {
                        Log($"[TriggerOnceAsync] StreamGrabber 중지 오류: {ex.Message}");
                    }
                }

                // 카메라 상태 복원
                try { _camera.Parameters[PLCamera.AcquisitionMode].SetValue(PLCamera.AcquisitionMode.SingleFrame); } catch { }
                try { _camera.Parameters[PLCamera.TriggerMode].SetValue(PLCamera.TriggerMode.On); } catch { }
                try { _camera.Parameters[PLCamera.TriggerSource].SetValue(PLCamera.TriggerSource.Software); } catch { }
                Log("[TriggerOnceAsync] 카메라 상태 복원: SingleFrame + Trigger On");
                Log("=== [TriggerOnceAsync] 단일 촬영 완료 ===\n");
            }
            catch (Exception ex)
            {
                Log($"[TriggerOnceAsync] 예외: {ex.Message}");
                Log($"[TriggerOnceAsync] StackTrace: {ex.StackTrace}");
            }
            finally
            {
                // ✅ 리소스 정리
                _captureCompletionSource = null;

                // ✅ 촬영 플래그 해제 (중요!)
                lock (_captureLock)
                {
                    _isCapturing = false;
                }

                Log("[TriggerOnceAsync] 리소스 정리 완료");
            }
        }

        public void StartLive()
        {
            Log("\n=== [StartLive] 스트리밍 시작 ===");
            
            if (!IsConnected)
            {
                Log("[StartLive] 카메라 미연결 상태");
                return;
            }
            
            try
            {
                // 연속 모드 + 트리거 Off
                Log("[StartLive] 카메라 모드 설정: Continuous + Trigger Off");
                try { _camera.Parameters[PLCamera.TriggerMode].SetValue(PLCamera.TriggerMode.Off); } catch { }
                try { _camera.Parameters[PLCamera.AcquisitionMode].SetValue(PLCamera.AcquisitionMode.Continuous); } catch { }

                if (!_camera.StreamGrabber.IsGrabbing)
                {
                    _camera.StreamGrabber.Start(GrabStrategy.OneByOne, GrabLoop.ProvidedByStreamGrabber);
                    Log("[StartLive] StreamGrabber 시작함");
                }
                else
                {
                    Log("[StartLive] StreamGrabber 이미 실행 중");
                }
                
                Log("=== [StartLive] 스트리밍 시작 완료 ===\n");
            }
            catch (Exception ex)
            {
                Log($"[StartLive] 예외: {ex.Message}");
            }
        }

        public void StopLive()
        {
            Log("\n=== [StopLive] 스트리밍 중지 ===");
            
            if (!IsConnected)
            {
                Log("[StopLive] 카메라 미연결 상태");
                return;
            }
            
            try
            {
                if (_camera.StreamGrabber.IsGrabbing)
                {
                    _camera.StreamGrabber.Stop();
                    Log("[StopLive] StreamGrabber 중지함");
                }
                else
                {
                    Log("[StopLive] StreamGrabber 이미 중지 상태");
                }

                // 스트리밍 중지 후 검사용 기본 상태로 복원
                Log("[StopLive] 카메라 상태 복원: SingleFrame + Trigger On");
                try { _camera.Parameters[PLCamera.AcquisitionMode].SetValue(PLCamera.AcquisitionMode.SingleFrame); } catch { }
                try { _camera.Parameters[PLCamera.TriggerMode].SetValue(PLCamera.TriggerMode.On); } catch { }
                try { _camera.Parameters[PLCamera.TriggerSource].SetValue(PLCamera.TriggerSource.Software); } catch { }
                
                Log("=== [StopLive] 스트리밍 중지 완료 ===\n");
            }
            catch (Exception ex)
            {
                Log($"[StopLive] 예외: {ex.Message}");
            }
        }

        // 콜백: 그랩된 이미지를 VisionFrame으로 변환하여 전달
        private void OnImageGrabbed(object sender, ImageGrabbedEventArgs e)
        {
            try
            {
                Log($"\n>>> [OnImageGrabbed] ★★★ 콜백 호출됨! ★★★");
                
                IGrabResult grabResult = e.GrabResult;

                if (grabResult.GrabSucceeded)
                {
                    try
                    {
                        Log($"[OnImageGrabbed] 프레임 수신 성공: Width={grabResult.Width}, Height={grabResult.Height}, PixelType={grabResult.PixelTypeValue}");

                        var bitmap = ConvertToBitmap(grabResult);   // BitmapSource로 변환
                        Log($"[OnImageGrabbed] Bitmap 변환 완료");

                        var frame = new VisionFrame             // VisionFrame 생성 : UI에 바로 표시 가능한 형태
                        {
                            DisplayImage = bitmap,
                            Width = grabResult.Width,
                            Height = grabResult.Height
                        };

                        Log("[OnImageGrabbed] FrameCaptured 이벤트 발행 시작");
                        FrameCaptured?.Invoke(this, frame);     // 이벤트 발행
                        Log("[OnImageGrabbed] FrameCaptured 이벤트 발행 완료");

                        // TaskCompletionSource 완료 신호
                        if (_captureCompletionSource != null)
                        {
                            _captureCompletionSource.TrySetResult(true);
                            Log("[OnImageGrabbed] TaskCompletionSource 완료 신호 전송");
                        }
                    }
                    catch (Exception ex)
                    {
                        Log($"[OnImageGrabbed] 처리 오류: {ex.Message}");
                        Log($"[OnImageGrabbed] StackTrace: {ex.StackTrace}");
                        _captureCompletionSource?.TrySetException(ex);
                    }
                }
                else
                {
                    Log($"[OnImageGrabbed] ⚠️ 프레임 수신 실패: ErrorCode={grabResult.ErrorCode}, ErrorDescription={grabResult.ErrorDescription}");
                    _captureCompletionSource?.TrySetResult(false);
                }

                grabResult.Dispose();       // 메모리 해제 - 리소스 정리 : 반드시 호출 필요
                Log("[OnImageGrabbed] GrabResult Dispose 완료\n");
            }
            catch (Exception ex)
            {
                Log($"[OnImageGrabbed] 최상위 예외: {ex.Message}");
                Log($"[OnImageGrabbed] StackTrace: {ex.StackTrace}");
            }
        }

        private BitmapSource ConvertToBitmap(IGrabResult result)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();

            _converter.OutputPixelFormat = PixelType.BGR8packed;

            int requiredSize = result.Width * result.Height * 3;
            byte[] buffer;

            // ✅ 버퍼 재사용 (스레드 안전)
            lock (_bufferLock)
            {
                // 기존 버퍼가 없거나 크기가 부족하면 재할당
                if (_bufferCache == null || _bufferCacheSize < requiredSize)
                {
                    _bufferCache = new byte[requiredSize];
                    _bufferCacheSize = requiredSize;
                    Log($"[ConvertToBitmap] 버퍼 할당: {requiredSize:N0} bytes ({requiredSize / 1024.0 / 1024.0:F2}MB)");
                }
                buffer = _bufferCache;
            }

            // 카메라 데이터 → 버퍼 복사
            _converter.Convert(buffer, result);

            // WriteableBitmap 생성
            var wb = new WriteableBitmap(
                result.Width,
                result.Height,
                96, 96,
                PixelFormats.Bgr24,
                null
            );

            // 버퍼 → WriteableBitmap 복사
            wb.WritePixels(
                new Int32Rect(0, 0, result.Width, result.Height),
                buffer,
                result.Width * 3,
                0
            );

            wb.Freeze();

            sw.Stop();
            Log($"[ConvertToBitmap] 변환 시간: {sw.ElapsedMilliseconds}ms");

            return wb;
        }
    }
}