using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Vision_Client.Models.Inspection.Others;
using Vision_Client.Models.Domain;
using Vision_Client.Services.Domain;

namespace Vision_Client.Services.Media
{
    public class ResultImageSaveService
    {
        private readonly InfoService _infoService = new InfoService();

        /// <summary>
        /// 결과 이미지를 클라이언트에 저장합니다.
        /// Save 타입 InspectionInfo가 있고 SavePath가 설정된 경우에만 저장합니다.
        /// </summary>
        /// <param name="recipeId">레시피 ID</param>
        /// <param name="modelName">모델명</param>
        /// <param name="recipeName">레시피명</param>
        /// <param name="runResult">검사 실행 결과</param>
        /// <param name="testImagePath">테스트 이미지 로컬 경로</param>
        /// <returns>저장 성공 여부</returns>
        public async Task<bool> SaveResultImageIfNeededAsync(
            int recipeId,
            string modelName,
            string recipeName,
            Run runResult,
            string testImagePath)
        {
            try
            {
                if (string.IsNullOrEmpty(runResult.ResultImageData))
                    return false;

                // 1. Recipe의 Info 목록에서 Save 타입 찾기
                var recipeInfos = await _infoService.GetInfosByRecipeIdAsync(recipeId);
                var saveInfo = recipeInfos?.FirstOrDefault(info => info.InspectionType == "Save");

                if (saveInfo == null)
                    return false;

                // 2. SaveParams에서 SavePath 추출
                var saveParams = saveInfo.GetParams<SaveParams>();
                if (saveParams == null || string.IsNullOrWhiteSpace(saveParams.SavePath))
                    return false;

                string savePath = saveParams.SavePath;

                // 3. 경로 확인 및 생성
                if (!Directory.Exists(savePath))
                {
                    try
                    {
                        Directory.CreateDirectory(savePath);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"저장 경로 생성 실패: {savePath}, 오류: {ex.Message}");
                        return false;
                    }
                }

                // 4. 모델명 및 레시피명 확인
                string actualModelName = string.IsNullOrWhiteSpace(modelName) ? "UnknownModel" : modelName;
                string actualRecipeName = string.IsNullOrWhiteSpace(recipeName) ? "UnknownRecipe" : recipeName;
                
                // 파일명에 사용할 수 없는 문자 제거
                System.Text.RegularExpressions.Regex invalidChars = new System.Text.RegularExpressions.Regex(@"[<>:""/\\|?*]");
                actualModelName = invalidChars.Replace(actualModelName, "_");
                actualRecipeName = invalidChars.Replace(actualRecipeName, "_");
                
                // 서버에서 받은 시간이 UTC일 수 있으므로 로컬 시간으로 변환
                DateTime inspectionTime;
                if (runResult.InspectionTime != default)
                {
                    // DateTime.Kind가 Unspecified이면 UTC로 간주하고 로컬 시간으로 변환
                    if (runResult.InspectionTime.Kind == DateTimeKind.Unspecified)
                    {
                        inspectionTime = DateTime.SpecifyKind(runResult.InspectionTime, DateTimeKind.Utc).ToLocalTime();
                    }
                    else if (runResult.InspectionTime.Kind == DateTimeKind.Utc)
                    {
                        inspectionTime = runResult.InspectionTime.ToLocalTime();
                    }
                    else
                    {
                        inspectionTime = runResult.InspectionTime;
                    }
                }
                else
                {
                    inspectionTime = DateTime.Now;
                }
                
                // 날짜/시간 폴더 구조
                string year = inspectionTime.ToString("yyyy");   // 4자리 연도
                string month = inspectionTime.ToString("MM");   // 2자리 월 (01-12)
                string day = inspectionTime.ToString("dd");      // 2자리 일 (01-31)
                string hour = inspectionTime.ToString("HH");     // 2자리 시간 (00-23)
                
                bool isOk = runResult.OverallResult == true;
                string resultFolder = isOk ? "OK" : "NG";

                // 폴더 경로 구성: {모델명}/{레시피명}/{OK|NG}/{원본|결과}/{년}/{월}/{일}/{시}
                string modelRecipeFolder = Path.Combine(savePath, actualModelName, actualRecipeName);
                string resultTypeFolder = Path.Combine(modelRecipeFolder, resultFolder);
                
                // OK/NG 상관없이 원본과 결과 폴더 모두 생성
                string originalFolder = Path.Combine(resultTypeFolder, "원본", year, month, day, hour);
                string resultImageFolder = Path.Combine(resultTypeFolder, "결과", year, month, day, hour);

                // 폴더 생성
                Directory.CreateDirectory(originalFolder);
                Directory.CreateDirectory(resultImageFolder);

                bool success = true;

                // 5. 원본 이미지 복사 (OK/NG 상관없이 무조건 저장)
                if (!string.IsNullOrEmpty(testImagePath) && File.Exists(testImagePath))
                {
                    try
                    {
                        string originalFileName = Path.GetFileName(testImagePath);
                        string originalDestPath = Path.Combine(originalFolder, originalFileName);
                        
                        // 파일명 중복 처리
                        int counter = 1;
                        string baseName = Path.GetFileNameWithoutExtension(originalFileName);
                        string ext = Path.GetExtension(originalFileName);
                        while (File.Exists(originalDestPath))
                        {
                            originalDestPath = Path.Combine(originalFolder, $"{baseName}_{counter}{ext}");
                            counter++;
                        }
                        
                        File.Copy(testImagePath, originalDestPath, false);
                        System.Diagnostics.Debug.WriteLine($"원본 이미지 저장 완료: {originalDestPath}");
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"원본 이미지 저장 오류: {ex.Message}");
                        success = false;
                    }
                }

                // 6. 결과 이미지 저장
                try
                {
                    string timestamp = inspectionTime.ToString("yyyyMMdd_HHmmss");
                    string uniqueId = Guid.NewGuid().ToString("N").Substring(0, 8);
                    string resultFileName = $"{timestamp}_{uniqueId}.jpg";
                    string resultDestPath = Path.Combine(resultImageFolder, resultFileName);

                    byte[] imageBytes = Convert.FromBase64String(runResult.ResultImageData);
                    await File.WriteAllBytesAsync(resultDestPath, imageBytes);
                    
                    System.Diagnostics.Debug.WriteLine($"결과 이미지 저장 완료: {resultDestPath}");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"결과 이미지 저장 오류: {ex.Message}");
                    success = false;
                }

                return success;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"결과 이미지 저장 처리 중 오류: {ex.Message}");
                return false;
            }
        }
    }
}

