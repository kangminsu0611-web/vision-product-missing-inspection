using CommunityToolkit.Mvvm.ComponentModel;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Models;

namespace Vision_Client.Models
{
    // 검사 파라미터 형식 모음
    // 관심영역(ROI) 데이터 형식
    public partial class RoiData : ObservableObject
    {
        [ObservableProperty] private string _id;
        [ObservableProperty] private string _name;

        [ObservableProperty] private int _x;
        [ObservableProperty] private int _y;
        [ObservableProperty] private int _w;
        [ObservableProperty] private int _h;
    }

    public partial class PatternItem : ObservableObject
    {
        // 기존 방식 호환성: 단일 ROI (하위 호환성 유지)
        [ObservableProperty] private RoiData _roi = new RoiData();

        // 2단계 ROI 방식: 검색 ROI (첫 번째 ROI - 제품을 찾을 영역)
        [ObservableProperty] private RoiData? _searchRoi;

        // 2단계 ROI 방식: 템플릿 ROI (두 번째 ROI - 검색 ROI 내부 상대 좌표, 제품 형상)
        [ObservableProperty] private RoiData? _templateRoi;

        // 패턴 매칭 옵션값
        [ObservableProperty] private double _minScore = 0.0;
        [ObservableProperty] private double _maxScore = 100.0;
        [ObservableProperty] private double _maxAngle = 10.0;
        [ObservableProperty] private int _maxCount = 0;

        [ObservableProperty] private bool _isGrayScale = false;
        [ObservableProperty] private bool _isBinarize = false;
        [ObservableProperty] private double _threshold = 128.0;
    }

    // 패턴검사용 파라미터 형식
    public class PatternParams
    {
        public List<PatternItem> RoiList { get; set; } = new List<PatternItem>();

    }

    public partial class BrightnessItem : ObservableObject
    {
        [ObservableProperty] private RoiData _roi = new RoiData();

        // 명암 검사 옵션값 (RGB 범위)
        [ObservableProperty] private double _rgbMin = 0.0;
        [ObservableProperty] private double _rgbMax = 60.0;
    }

    // 명암검사용 파라미터 형식
    public class BrightnessParams
    {
        public List<BrightnessItem> RoiList { get; set; } = new List<BrightnessItem>();
    }


    public partial class SaturationItem : ObservableObject
    {
        [ObservableProperty] private RoiData _roi = new RoiData();

        // 명암 검사 옵션값 (RGB 범위)
        [ObservableProperty] private double _SatMin = 0.0;
        [ObservableProperty] private double _SatMax = 60.0;
    }

    public class SaturationParams
    {
        public List<SaturationItem> RoiList { get; set; } = new List<SaturationItem>();
    }


    // 기준 이미지 설정용 파라미터 형식
    public class ReferenceImageParams
    {
        // 도커 컨테이너(서버) 기준 이미지 경로 (예: /app/images/xxx.jpg)
        public string TemplateImagePath { get; set; } = string.Empty;

        // 클라이언트 로컬 경로 (미리보기용) - 서버에서는 사용하지 않음
        public string TemplateImageLocalPath { get; set; } = string.Empty;
    }

    // 결과 저장용 파라미터 형식
    public class SaveParams
    {
        public string SavePath { get; set; } = "";
    }

    // 검사 실행용 파라미터 형식
    public class TestParams
    {
        // 검사 실행은 현재 특별한 파라미터가 없지만, 향후 확장 가능성을 위해 클래스 유지
        // 예: 자동/수동 모드, 저장 여부 등
        public bool AutoMode { get; set; } = true;
        public bool SaveResultImage { get; set; } = true;
    }
}

    
