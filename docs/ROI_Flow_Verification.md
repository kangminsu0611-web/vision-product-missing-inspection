# 검색 ROI / 템플릿 ROI 전체 흐름 검증 문서

## 📋 개요
검색 ROI와 템플릿 ROI가 DB 저장부터 서버 전송까지 올바르게 처리되는지 검증한 내용입니다.

## 🔄 전체 데이터 흐름

### 1. UI에서 ROI 설정
```
SearchRoi: 절대 좌표 (이미지 전체 기준)
  - X, Y, W, H: 이미지 내 절대 좌표
  
TemplateRoi: 상대 좌표 (SearchRoi 내부 기준)
  - X, Y, W, H: SearchRoi 내부에서의 상대 좌표
```

### 2. DB 저장 (PatternParams)
```json
{
  "RoiList": [
    {
      "Roi": { "X": 100, "Y": 200, "W": 300, "H": 400 },
      "SearchRoi": { "X": 100, "Y": 200, "W": 300, "H": 400 },  // 절대 좌표
      "TemplateRoi": { "X": 50, "Y": 50, "W": 100, "H": 100 },  // 상대 좌표
      "MinScore": 0.8,
      "MaxScore": 1.0
    }
  ]
}
```

**검증 완료 사항:**
- ✅ `PatternItem.SearchRoi`와 `PatternItem.TemplateRoi`가 JSON으로 직렬화됨
- ✅ `ObservableProperty`로 인해 public property로 생성되어 직렬화 문제 없음
- ✅ 저장 시 디버깅 로그로 확인 가능 (`[Save]` 로그)

### 3. DB 로드
```csharp
// PatternInspectionViewModel.cs - LoadFromInfo 메서드
var p = info.GetParams<PatternParams>();
// PatternParams.RoiList에서 PatternItem 로드
// 각 PatternItem의 SearchRoi, TemplateRoi가 자동 역직렬화됨
```

**검증 완료 사항:**
- ✅ JSON에서 `PatternItem` 객체로 역직렬화됨
- ✅ `SearchRoi`, `TemplateRoi` 필드가 올바르게 로드됨
- ✅ 로드 시 디버깅 로그로 확인 가능 (`[Load]` 로그)

### 4. 검사 실행 시 서버로 전송

#### 4-1. PatternItem → ROISetting 변환
```csharp
// PatternInspectionViewModel.cs - RunInspectionAsync 메서드
var roiSetting = new ROISetting
{
    // 기존 필드 (하위 호환성)
    X = patternItem.SearchRoi.X,      // 절대 좌표
    Y = patternItem.SearchRoi.Y,
    Width = patternItem.SearchRoi.W,
    Height = patternItem.SearchRoi.H,
    
    // 2단계 ROI 필드
    SearchRoiX = patternItem.SearchRoi.X,        // 절대 좌표
    SearchRoiY = patternItem.SearchRoi.Y,
    SearchRoiWidth = patternItem.SearchRoi.W,
    SearchRoiHeight = patternItem.SearchRoi.H,
    
    TemplateRoiX = patternItem.TemplateRoi.X,    // 상대 좌표 (중요!)
    TemplateRoiY = patternItem.TemplateRoi.Y,
    TemplateRoiWidth = patternItem.TemplateRoi.W,
    TemplateRoiHeight = patternItem.TemplateRoi.H
};
```

**검증 완료 사항:**
- ✅ `SearchRoi` 절대 좌표가 `SearchRoiX/Y/Width/Height`로 변환
- ✅ `TemplateRoi` 상대 좌표가 `TemplateRoiX/Y/Width/Height`로 변환 (상대 좌표 유지)
- ✅ 변환 시 디버깅 로그로 확인 가능 (`[RunInspection]` 로그)

#### 4-2. ROISetting → ROISettingApi 변환 (JSON 직렬화)
```csharp
// InspectionService.cs - ConvertROISetting 메서드
public class ROISettingApi
{
    [JsonProperty("search_roi_x")]
    public int? SearchRoiX { get; set; }
    
    [JsonProperty("template_roi_x")]
    public int? TemplateRoiX { get; set; }
    // ... 기타 필드
}
```

**전송되는 JSON 형식:**
```json
{
  "inspection_id": 1,
  "template_image_path": "/app/images/template.jpg",
  "test_image_path": "/app/images/test.jpg",
  "roi_settings": [
    {
      "name": "Search ROI 1",
      "x": 100,
      "y": 200,
      "width": 300,
      "height": 400,
      "search_roi_x": 100,      // 절대 좌표
      "search_roi_y": 200,
      "search_roi_width": 300,
      "search_roi_height": 400,
      "template_roi_x": 50,     // 상대 좌표 (중요!)
      "template_roi_y": 50,
      "template_roi_width": 100,
      "template_roi_height": 100,
      "ok_min": 0.8,
      "ok_max": 1.0
    }
  ]
}
```

**검증 완료 사항:**
- ✅ JSON 속성명이 서버 요구 형식과 일치 (`search_roi_x`, `template_roi_x` 등)
- ✅ 직렬화 시 디버깅 로그로 확인 가능 (`[InspectionService]` 로그)

### 5. 서버 처리 (pattern_checker/main.py)

```python
# 서버에서 수신한 ROISetting 처리
is_two_stage_roi = (
    roi_setting.search_roi_x is not None and
    roi_setting.template_roi_x is not None  # 상대 좌표로 받음
)

if is_two_stage_roi:
    # 검색 ROI 추출 (절대 좌표)
    search_x = roi_setting.search_roi_x
    search_y = roi_setting.search_roi_y
    template_search_area = template_image[search_y:search_y+search_h, search_x:search_x+search_w]
    
    # 템플릿 ROI 추출 (상대 좌표 사용)
    template_rel_x = roi_setting.template_roi_x  # 상대 좌표
    template_rel_y = roi_setting.template_roi_y  # 상대 좌표
    template_roi = template_search_area[
        template_rel_y:template_rel_y+template_h,
        template_rel_x:template_rel_x+template_w
    ]
```

**검증 완료 사항:**
- ✅ 서버가 `template_roi_x/y`를 상대 좌표로 올바르게 처리
- ✅ `template_search_area` 내에서 상대 좌표로 템플릿 ROI 추출
- ✅ 검색 영역 내에서 템플릿 매칭 수행

## ✅ 검증 결과

### 모든 단계에서 올바르게 처리됨

1. **DB 저장** ✅
   - `SearchRoi`: 절대 좌표 저장
   - `TemplateRoi`: 상대 좌표 저장
   - JSON 직렬화 정상

2. **DB 로드** ✅
   - `SearchRoi`, `TemplateRoi` 역직렬화 정상
   - 데이터 무결성 유지

3. **서버 전송** ✅
   - 절대 좌표와 상대 좌표 구분 유지
   - JSON 속성명 일치
   - 서버 요구 형식과 일치

4. **서버 처리** ✅
   - 상대 좌표를 올바르게 해석
   - 검색 영역 내 템플릿 매칭 정상 동작

## 🔍 디버깅 로그

다음 위치에서 디버깅 로그를 확인할 수 있습니다:

1. **저장 시**: `[Save]` 로그 - DB에 저장되는 ROI 데이터 확인
2. **로드 시**: `[Load]` 로그 - DB에서 로드된 ROI 데이터 확인
3. **검사 실행 시**: 
   - `[RunInspection]` 로그 - ROISetting 변환 확인
   - `[InspectionService]` 로그 - 서버로 전송되는 JSON 확인

## 📝 주의사항

1. **TemplateRoi는 항상 상대 좌표**로 저장/전송되어야 함
2. **SearchRoi는 항상 절대 좌표**로 저장/전송되어야 함
3. DB 저장 시 `PatternItem.TemplateRoi`가 null이 아닌지 확인
4. 검사 실행 시 `SearchRoi`와 `TemplateRoi`가 모두 존재하는지 확인

## 🎯 결론

**DB 저장 방식과 서버 요구 방식이 완벽하게 일치합니다!**

- DB 저장: 절대 좌표(SearchRoi) + 상대 좌표(TemplateRoi) ✅
- 서버 전송: 절대 좌표(SearchRoi) + 상대 좌표(TemplateRoi) ✅
- 서버 처리: 상대 좌표를 올바르게 해석하여 템플릿 매칭 수행 ✅
