
namespace Vision_Client.Models.Inspection.Others
{
    public class ReferenceImageParams
    {
        // 도커 컨테이너(서버) 기준 이미지 경로 (예: /app/images/xxx.jpg)
        public string TemplateImagePath { get; set; } = string.Empty;

        // 클라이언트 로컬 경로 (미리보기용) - 서버에서는 사용하지 않음
        public string TemplateImageLocalPath { get; set; } = string.Empty;
    }
}
