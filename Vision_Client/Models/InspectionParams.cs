using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Models;

namespace Vision_Client.Models
{
    // 관심영역(ROI) 데이터 형식
    public class RoiData
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
    }

    public partial class PatternItem : ObservableObject
    {
        public RoiData Roi { get; set; } = new RoiData();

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
        // 최소 구조 - 나중에 기능 추가 예정
        public string SavePath { get; set; } = "";
        public string FileFormat { get; set; } = "JSON";
    }
}

    
