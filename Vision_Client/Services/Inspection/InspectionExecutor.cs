// Services/Inspection/InspectionExecutor.cs
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Vision_Client.Helpers.Media;
using Vision_Client.Models;
using Vision_Client.Models.Domain;
using Vision_Client.Services;
using Vision_Client.Services.Domain;
using Vision_Client.Services.Media;

namespace Vision_Client.Services.Inspection
{
    /// <summary>
    /// 검사 실행 결과 모델
    /// </summary>
    public class InspectionResult
    {
        public bool IsSuccess { get; set; }
        public bool IsOk { get; set; }
        public string Result { get; set; } = "OK";
        public BitmapImage? ResultImage { get; set; }
        public int ProcessTimeMs { get; set; }
        public string? ErrorMessage { get; set; }
    }

    /// <summary>
    /// 검사 실행을 담당하는 서비스
    /// MainInspectionViewModel에서 분리됨
    /// </summary>
    public class InspectionExecutor
    {
        private readonly InfoService _infoService;
        private readonly ImageUploadService _imageUploadService;
        private readonly RunService _runService;
        private readonly ResultImageSaveService _resultImageSaveService;

        public InspectionExecutor(
            InfoService? infoService = null,
            ImageUploadService? imageUploadService = null,
            RunService? runService = null,
            ResultImageSaveService? resultImageSaveService = null)
        {
            _infoService = infoService ?? new InfoService();
            _imageUploadService = imageUploadService ?? new ImageUploadService();
            _runService = runService ?? new RunService();
            _resultImageSaveService = resultImageSaveService ?? new ResultImageSaveService();
        }

        /// <summary>
        /// 검사 실행 메인 메서드
        /// </summary>
        public async Task<InspectionResult> ExecuteAsync(
            Recipe recipe,
            ProductModel model,
            string testImagePath)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                // 1. 레시피 검증
                LogService.Instance.Info($"검사 대상: 모델={model.Name}, 레시피={recipe.Name}");
                await ValidateRecipeAsync(recipe);

                // 2. 테스트 이미지 업로드
                LogService.Instance.Info("테스트 이미지 서버 업로드 중...");
                var serverPath = await UploadTestImageAsync(testImagePath);

                // 3. 검사 실행 (testOnly=false로 명시 → DB 저장/통계 업데이트)
                LogService.Instance.Info("검사 실행 중...");
                var runResult = await _runService.RunInspectionAsync(recipe.Id, serverPath, testOnly: false);

                if (runResult == null)
                {
                    throw new Exception("검사 실행 결과가 null입니다.");
                }

                // 4. 결과 이미지 로드
                BitmapImage? resultImage = null;
                if (!string.IsNullOrEmpty(runResult.ResultImageData))
                {
                    LogService.Instance.Info("결과 이미지 처리 중...");
                    resultImage = ImageConversionHelper.LoadFromBase64(runResult.ResultImageData);
                }

                // 5. 결과 저장 (백그라운드 작업)
                _ = SaveResultImageAsync(recipe, model, runResult, testImagePath);

                sw.Stop();

                var result = new InspectionResult
                {
                    IsSuccess = true,
                    IsOk = runResult.OverallResult == true,
                    Result = runResult.OverallResult == true ? "OK" : "NG",
                    ResultImage = resultImage,
                    ProcessTimeMs = (int)sw.ElapsedMilliseconds
                };

                LogService.Instance.Success($"검사 완료: {result.Result} ({result.ProcessTimeMs}ms)");

                return result;
            }
            catch (Exception ex)
            {
                sw.Stop();
                LogService.Instance.Error($"검사 실행 중 오류 발생: {ex.Message}");

                return new InspectionResult
                {
                    IsSuccess = false,
                    IsOk = false,
                    Result = "ERROR",
                    ProcessTimeMs = (int)sw.ElapsedMilliseconds,
                    ErrorMessage = ex.Message
                };
            }
            finally
            {
                // 임시 파일 정리
                CleanupTempFile(testImagePath);
            }
        }

        /// <summary>
        /// 레시피 검증 (검사 항목 존재 여부 확인)
        /// </summary>
        private async Task ValidateRecipeAsync(Recipe recipe)
        {
            LogService.Instance.Info("레시피 검사 항목 조회 중...");
            var recipeInfos = await _infoService.GetInfosByRecipeIdAsync(recipe.Id);

            if (recipeInfos == null || recipeInfos.Count == 0)
            {
                throw new InvalidOperationException("레시피에 검사 항목이 없습니다.\n[모델 수정] 메뉴에서 검사 항목을 추가해주세요.");
            }

            LogService.Instance.Info($"검사 항목 {recipeInfos.Count}개 발견");

            // 기준 이미지 항목 확인
            var referenceImageInfo = recipeInfos.FirstOrDefault(i => i.InspectionType == "image");
            if (referenceImageInfo == null)
            {
                throw new InvalidOperationException("레시피에 기준 이미지 항목이 없습니다.\n[모델 수정] 메뉴에서 기준 이미지를 설정해주세요.");
            }

            // Pattern/Brightness/Sliding 항목 확인
            var hasInspectionItem = recipeInfos.Any(i =>
                i.InspectionType == "Pattern" ||
                i.InspectionType == "Brightness" ||
                i.InspectionType == "brightness" ||
                i.InspectionType == "Sliding");

            if (!hasInspectionItem)
            {
                throw new InvalidOperationException("레시피에 검사 항목(Pattern, Brightness, Sliding)이 없습니다.\n[모델 수정] 메뉴에서 검사 항목을 추가해주세요.");
            }

            LogService.Instance.Success("레시피 검증 완료");
        }

        /// <summary>
        /// 테스트 이미지 서버 업로드
        /// </summary>
        private async Task<string> UploadTestImageAsync(string localPath)
        {
            var uploadResult = await _imageUploadService.UploadImageAsync(localPath);

            if (uploadResult == null || !uploadResult.Success)
            {
                throw new Exception("테스트 이미지 업로드에 실패했습니다.");
            }

            LogService.Instance.Success("이미지 업로드 완료");
            return uploadResult.FilePath;
        }

        /// <summary>
        /// 결과 이미지 저장 (백그라운드)
        /// </summary>
        private async Task SaveResultImageAsync(Recipe recipe, ProductModel model, Run runResult, string testImagePath)
        {
            try
            {
                await _resultImageSaveService.SaveResultImageIfNeededAsync(
                    recipe.Id,
                    model.Name,
                    recipe.Name,
                    runResult,
                    testImagePath);
            }
            catch (Exception ex)
            {
                LogService.Instance.Error($"결과 이미지 저장 오류: {ex.Message}");
            }
        }

        /// <summary>
        /// 임시 파일 정리
        /// </summary>
        private void CleanupTempFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) return;
            if (!filePath.StartsWith(Path.GetTempPath())) return;

            try
            {
                File.Delete(filePath);
                System.Diagnostics.Debug.WriteLine($"[InspectionExecutor] 임시 파일 삭제: {filePath}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[InspectionExecutor] 임시 파일 삭제 오류: {ex.Message}");
            }
        }
    }
}