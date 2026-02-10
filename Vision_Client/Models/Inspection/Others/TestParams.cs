
namespace Vision_Client.Models.Inspection.Others
{
    public class TestParams
    {
        // 검사 실행은 현재 특별한 파라미터가 없지만, 향후 확장 가능성을 위해 클래스 유지
        // 예: 자동/수동 모드, 저장 여부 등
        public bool AutoMode { get; set; } = true;
        public bool SaveResultImage { get; set; } = true;
    }
}
