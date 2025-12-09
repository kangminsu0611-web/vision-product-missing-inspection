using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Vision_Client.Models;
using Vision_Client.Services;

namespace Vision_Client.ViewModels.InspectionSettings
{
    public partial class PatternInspectionViewModel : ObservableObject
    {
        private Info _currentInfo; // 원본 정보 (저장할 때 씀)
        private readonly InfoService _infoService = new InfoService();

        // [화면 바인딩용 속성들]
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(TotalRoisCount))] 
        private ObservableCollection<PatternItem> _rois = new();

        [ObservableProperty] private PatternItem _selectedRoi;

        public string TotalRoisCount => $"Total: {Rois.Count}";


        public void LoadData(Info info)
        {
            _currentInfo = info;

            // Info에 저장된 JSON을 객체로 변환 (없으면 기본값)
            var p = info.GetParams<PatternParams>();    // 패턴 검사의 파라미터 객체 형태로 변환 (DB에서 불러온 JSON 문자열)

            Console.WriteLine("로드된 PatternParams JSON: " + info.Parameters.ToString(Formatting.None));


            // 만약 GetParams가 null을 반환하거나 Parameters가 배열(JArray)로 들어와 있으면 처리
            if (p == null)
            {
                if (info.Parameters != null && info.Parameters.Type == JTokenType.Array)
                {
                    var list = info.Parameters.ToObject<List<PatternItem>>() ?? new List<PatternItem>();
                    p = new PatternParams { RoiList = list };
                }
                else
                {
                    p = new PatternParams();
                }
            }
            else if (p.RoiList == null)
            {
                // 안전장치: null이면 empty list로 초기화
                p.RoiList = new List<PatternItem>();
            }


            Rois.Clear();
            if (p.RoiList != null && p.RoiList.Count > 0)
            {
                int RoiIndex = 1;
                foreach (var pattern in p.RoiList)
                {
                    if (pattern.Roi == null) pattern.Roi = new RoiData();

                    // 로드된 데이터에 ID가 없으면 자동 부여 (일관성 유지)
                    if (string.IsNullOrWhiteSpace(pattern.Roi?.Id))
                    {
                        pattern.Roi.Id = GetNextRoiId();
                    }

                    // 로드된 데이터에 Name이 없으면 기본 이름 부여
                    if (string.IsNullOrWhiteSpace(pattern.Roi?.Name))
                    {
                        pattern.Roi.Name = GetNextRoiName();
                    }

                    Rois.Add(pattern);
                }
            } 

            if (Rois.Count > 0) SelectedRoi = Rois[0];
            else SelectedRoi = null;
        }

        private string GetNextRoiId()
        {
            int max = 0;
            foreach (var item in Rois)
            {
                var id = item?.Roi?.Id;
                if (string.IsNullOrEmpty(id)) continue;

                // 끝에 숫자 추출 (e.g., ROI12 -> 12), 없는 경우 건너뜀
                int n = 0;
                // 숫자만 따로 추출
                var digits = new string(id.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
                if (!string.IsNullOrEmpty(digits) && int.TryParse(digits, out n))
                {
                    if (n > max) max = n;
                }
            }

            return $"ROI{max + 1}";
        }

        // 자동으로 ROI 아이디 생성 (ROI1, ROI2, ...)
        private string GetNextRoiName()
        {
            int max = 0;
            foreach (var item in Rois)
            {
                var id = item?.Roi?.Id;
                if (string.IsNullOrEmpty(id)) continue;

                // 끝에 숫자 추출 (e.g., ROI12 -> 12), 없는 경우 건너뜀
                int n = 0;
                // 숫자만 따로 추출
                var digits = new string(id.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
                if (!string.IsNullOrEmpty(digits) && int.TryParse(digits, out n))
                {
                    if (n > max) max = n;
                }
            }

            return $"Pattern ROI{max + 1}";
        }

        // 저장 및 닫기
        [RelayCommand]
        private async Task Save(Window window)
        {
            if (_currentInfo == null) return;

            // 화면 값들을 객체로 뭉침
            var p = new PatternParams
            {
                RoiList = Rois.ToList(),
            };

            // 객체 -> JSON 문자열 변환 후 Info에 저장
            _currentInfo.SetParams(p);
            
            Console.WriteLine("현재 선택된 레시피, 검사 정보" + _currentInfo.RecipeId + ", " + _currentInfo.Id);
            Console.WriteLine("저장할 PatternParams JSON: " + _currentInfo.Parameters);

            // DB 업데이트 (Service 메서드가 있다면 호출)
            //await _infoService.UpdateInfoAsync(_currentInfo); 

            MessageBox.Show("설정이 저장되었습니다.");
            window.DialogResult = true; // 창 닫기
        }

        [RelayCommand]
        private void AddRoi()
        {
            var nextId = GetNextRoiId();
            var nextName = GetNextRoiName();

            var newRoi = new PatternItem
            {
                Roi = new RoiData
                {
                    Id = $"pm_{Rois.Count + 1:00}",
                    Name = $"Pattern ROI {Rois.Count + 1:00}",
                    X = 0,
                    Y = 0,
                    W = 100,
                    H = 100
                },
                MinScore = 0.0,
                IsGrayScale = false
            };

            Rois.Add(newRoi);
            SelectedRoi = newRoi;
        }

        [RelayCommand]
        private void RemoveRoi()
        {
            if (SelectedRoi != null)
            {
                Rois.Remove(SelectedRoi);
                SelectedRoi = Rois.FirstOrDefault();
            }
        }

        // 닫기 (저장 안 함)
        [RelayCommand]
        private void Close(Window window)
        {
            window.DialogResult = false; // 창 닫기
        }

        // TODO : 테스트 실행

        // ====================

    }
}
