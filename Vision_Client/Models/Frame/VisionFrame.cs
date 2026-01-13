using System;
using System.Windows.Media.Imaging;

namespace VisionSystem.Models.Frame
{
    public class VisionFrame : IDisposable
    {
        public DateTime Timestamp { get; set; }     // 촬영 시간
        public BitmapSource DisplayImage { get; set; } // UI 표시용 이미지
        public byte[] RawData { get; set; }         // 검사 서버 전송용 Raw 데이터 (나중에 추가)
        public int Width { get; set; }
        public int Height { get; set; }

        public VisionFrame()
        {
            Timestamp = DateTime.Now;
        }

        public void Dispose()
        {
            // 나중에 메모리 풀 반납 로직이 여기에 들어갑니다.
            DisplayImage = null;
            RawData = null;
        }
    }
}