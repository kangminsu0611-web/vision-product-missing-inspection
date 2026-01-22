using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace Vision_Client.Models
{
    /// <summary>
    /// 폴리곤 포인트 (이미지 좌표)
    /// </summary>
    public partial class PolygonPoint : ObservableObject
    {
        [ObservableProperty] private int _x;
        [ObservableProperty] private int _y;

        public PolygonPoint() { }
        public PolygonPoint(int x, int y)
        {
            X = x;
            Y = y;
        }
    }

    /// <summary>
    /// 슬라이딩 윈도우 검사용 ROI 데이터
    /// 검색 영역(Search) + 패턴 영역(Pattern) 2개의 영역을 가짐
    /// </summary>
    public partial class SlidingRoiData : ObservableObject
    {
        [ObservableProperty] private string _id = "";
        [ObservableProperty] private string _name = "";

        // 검색 영역 (테스트 이미지에서 패턴을 찾을 범위)
        [ObservableProperty] private int _searchX;
        [ObservableProperty] private int _searchY;
        [ObservableProperty] private int _searchW;
        [ObservableProperty] private int _searchH;

        // 패턴 영역 (템플릿 이미지에서 찾을 패턴)
        // 바운딩 박스 (호환성 유지 및 바운딩 박스 계산용)
        [ObservableProperty] private int _patternX;
        [ObservableProperty] private int _patternY;
        [ObservableProperty] private int _patternW;
        [ObservableProperty] private int _patternH;

        // 패턴 영역 폴리곤 포인트 리스트
        [ObservableProperty] private ObservableCollection<PolygonPoint> _patternPolygonPoints = new();
        
        // 폴리곤이 저장되었는지 여부 (저장되면 영역이 채워져서 표시됨)
        [ObservableProperty] private bool _isPolygonSaved = false;

        /// <summary>
        /// 폴리곤 포인트가 있으면 폴리곤 사용, 없으면 바운딩 박스 사용
        /// </summary>
        public bool HasPolygon => PatternPolygonPoints != null && PatternPolygonPoints.Count >= 3;

        /// <summary>
        /// 폴리곤 포인트가 2개 이상이면 표시 (미완성 폴리곤)
        /// </summary>
        public bool HasIncompletePolygon => PatternPolygonPoints != null && PatternPolygonPoints.Count >= 2;

        /// <summary>
        /// 폴리곤 포인트로부터 바운딩 박스 계산
        /// </summary>
        public void UpdateBoundingBoxFromPolygon()
        {
            if (!HasPolygon) return;

            var minX = PatternPolygonPoints.Min(p => p.X);
            var minY = PatternPolygonPoints.Min(p => p.Y);
            var maxX = PatternPolygonPoints.Max(p => p.X);
            var maxY = PatternPolygonPoints.Max(p => p.Y);

            PatternX = minX;
            PatternY = minY;
            PatternW = maxX - minX;
            PatternH = maxY - minY;
        }
    }

    /// <summary>
    /// 슬라이딩 윈도우 검사 아이템
    /// </summary>
    public partial class SlidingItem : ObservableObject
    {
        [ObservableProperty] private SlidingRoiData _roi = new SlidingRoiData();

        // 판정 기준값
        [ObservableProperty] private double _minScore = 0.0;
        [ObservableProperty] private double _maxScore = 100.0;
        [ObservableProperty] private double _threshold = 80.0;

        // 추가 옵션
        [ObservableProperty] private bool _useMultiScale = false;
    }

    /// <summary>
    /// 슬라이딩 윈도우 검사용 파라미터 형식
    /// </summary>
    public class SlidingParams
    {
        public List<SlidingItem> RoiList { get; set; } = new List<SlidingItem>();
    }
}
