using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace Vision_Client.Helpers.Media
{
    /// <summary>
    /// 이미지 변환 유틸리티 (BitmapSource ↔ 파일/바이트)
    /// </summary>
    public static class ImageConversionHelper
    {
        /// <summary>
        /// BitmapSource를 JPEG 바이트 배열로 변환
        /// </summary>
        public static byte[] ConvertToJpegBytes(BitmapSource source, int quality = 95)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            using (var memoryStream = new MemoryStream())
            {
                var encoder = new JpegBitmapEncoder();
                encoder.QualityLevel = quality;
                encoder.Frames.Add(BitmapFrame.Create(source));
                encoder.Save(memoryStream);
                return memoryStream.ToArray();
            }
        }

        /// <summary>
        /// BitmapSource를 임시 파일로 저장하고 경로 반환
        /// </summary>
        public static string SaveToTempFile(BitmapSource source, string prefix = "inspection")
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            string tempPath = Path.Combine(
                Path.GetTempPath(),
                $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.jpg"
            );

            using (var fileStream = new FileStream(tempPath, FileMode.Create))
            {
                var encoder = new JpegBitmapEncoder();
                encoder.QualityLevel = 95;
                encoder.Frames.Add(BitmapFrame.Create(source));
                encoder.Save(fileStream);
            }

            return tempPath;
        }

        /// <summary>
        /// 파일 경로에서 BitmapImage 로드
        /// </summary>
        public static BitmapImage? LoadFromFile(string path)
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
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Base64 문자열에서 BitmapImage 로드
        /// </summary>
        public static BitmapImage? LoadFromBase64(string base64String)
        {
            try
            {
                var imageBytes = Convert.FromBase64String(base64String);
                using (var stream = new MemoryStream(imageBytes))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.StreamSource = stream;
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    return bitmap;
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
