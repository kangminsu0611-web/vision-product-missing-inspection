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
}

    
