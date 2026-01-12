using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Vision_Client.Models;

namespace Vision_Client.Services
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
        /// <param name="runResult">검사 실행 결과</param>
        /// <param name="testImagePath">테스트 이미지 로컬 경로</param>
        /// <returns>저장 성공 여부</returns>
        public async Task<bool> SaveResultImageIfNeededAsync(
            int recipeId,
            string modelName,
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

                // 4. 모델명 확인
                string actualModelName = string.IsNullOrWhiteSpace(modelName) ? "UnknownModel" : modelName;
                DateTime inspectionTime = DateTime.Now;
                
                string modelFolder = $"{actualModelName}_result image";
                // 폴더 저장 방식 strftime('%Y'), strftime('%m'), strftime('%d'), strftime('%H')
                string year = inspectionTime.ToString("yyyy");  // 4자리 연도
                string month = inspectionTime.ToString("MM");     // 2자리 월 (01-12)
                string day = inspectionTime.ToString("dd");       // 2자리 일 (01-31)
                string hour = inspectionTime.ToString("HH");      // 2자리 시간 (00-23)
                string resultFolder = runResult.OverallResult == true ? "OK" : "NG";

                string rootFolder = Path.Combine(savePath, modelFolder);
                string normalFolder = Path.Combine(rootFolder, "normal", year, month, day);
                string resultImageFolder = Path.Combine(rootFolder, year, month, day, hour, resultFolder);

                Directory.CreateDirectory(normalFolder);
                Directory.CreateDirectory(resultImageFolder);

                bool success = true;

                // 6. 원본 이미지 복사 (normal 폴더)
                if (!string.IsNullOrEmpty(testImagePath) && File.Exists(testImagePath))
                {
                    try
                    {
                        string originalFileName = Path.GetFileName(testImagePath);
                        string originalDestPath = Path.Combine(normalFolder, originalFileName);
                        
                        // 파일명 중복 처리
                        int counter = 1;
                        string baseName = Path.GetFileNameWithoutExtension(originalFileName);
                        string ext = Path.GetExtension(originalFileName);
                        while (File.Exists(originalDestPath))
                        {
                            originalDestPath = Path.Combine(normalFolder, $"{baseName}_{counter}{ext}");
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

                // 7. 결과 이미지 저장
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

