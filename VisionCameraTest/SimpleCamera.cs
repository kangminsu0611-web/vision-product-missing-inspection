using Basler.Pylon;
using System;
using System.Diagnostics;

// 심플한 카메라 제어 클래스
public class SimpleCamera
{
    private Camera camera = null;

    // 1. 카메라 연결
    public void Connect()
    {
        try
        {
            // 연결된 첫 번째 카메라를 찾아서 가져옴
            camera = new Camera();
            camera.Open(); // 카메라 오픈 (전원 켜기 개념)

            // 아키텍트 팁: 여기서 미리 파라미터 세팅하면 좋습니다.
            // camera.Parameters[PLCamera.ExposureTime].SetValue(30000); // 노출 30ms

            Debug.WriteLine("카메라 연결 성공!");
        }
        catch (Exception e)
        {
            Debug.WriteLine($"연결 실패: {e.Message}");
        }
    }

    // 2. 사진 한 장 찍기 (One Shot)
    public void Snap()
    {
        if (camera == null || !camera.IsOpen) return;

        try
        {
            // 그랩 시작 (한 장만 찍고 멈춤 전략: GrabStrategy.OneByOne)
            camera.StreamGrabber.Start(1, GrabStrategy.OneByOne, GrabLoop.ProvidedByStreamGrabber);

            // 결과 기다리기 (타임아웃 5초)
            IGrabResult grabResult = camera.StreamGrabber.RetrieveResult(5000, TimeoutHandling.ThrowException);

            using (grabResult)
            {
                if (grabResult.GrabSucceeded)
                {
                    // 성공! 여기서 이미지 처리를 합니다.
                    Debug.WriteLine($"촬영 성공! 크기: {grabResult.Width} x {grabResult.Height}");

                    // 일단 파일로 저장해보기 (테스트용)
                    ImagePersistence.Save(ImageFileFormat.Bmp, "TestImage.bmp", grabResult);
                }
                else
                {
                    Debug.WriteLine($"촬영 실패: {grabResult.ErrorCode} {grabResult.ErrorDescription}");
                }
            }
        }
        catch (Exception e)
        {
            Debug.WriteLine($"에러 발생: {e.Message}");
        }
    }

    // 3. 연결 해제
    public void Disconnect()
    {
        if (camera != null)
        {
            camera.Close();
            camera.Dispose();
            camera = null;
        }
    }
}