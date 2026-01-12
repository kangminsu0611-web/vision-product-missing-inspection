using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Vision_Client.Models;
using Vision_Client.Services;

namespace Vision_Client.ViewModels.InspectionSettings
{
    /// <summary>
    /// 기준 이미지 설정용 뷰모델
    /// - 로컬 이미지 선택
    /// - 서버 업로드
    /// - Info.Parameters 에 서버 경로 저장
    /// </summary>
    public partial class ReferenceImageViewModel : ObservableObject
    {
        private Info _currentInfo;
        private string _modelName = "";
        private string _recipeName = "";

        private readonly ImageUploadService _imageUploadService = new ImageUploadService();
        private readonly InfoService _infoService = new InfoService();
        [ObservableProperty]
        private string _localImagePath = string.Empty;

        [ObservableProperty]
        private string _serverImagePath = string.Empty;

        [ObservableProperty]
        private BitmapImage _previewImage;

        public async void LoadData(Info info, string modelName = "", string recipeName = "")
        {
            _currentInfo = info;
            _modelName = modelName;
            _recipeName = recipeName;

            // 기존에 저장된 값이 있으면 불러오기
            var p = info.GetParams<ReferenceImageParams>();
            if (p != null)
            {
                ServerImagePath = p.TemplateImagePath ?? string.Empty;
                LocalImagePath = p.TemplateImageLocalPath ?? string.Empty;

                if (!string.IsNullOrWhiteSpace(LocalImagePath) && File.Exists(LocalImagePath))
                {
                    LoadPreview(LocalImagePath);
                }
                else if (!string.IsNullOrWhiteSpace(ServerImagePath))
                {
                    var imageBytes = await _imageUploadService.DownloadImageAsync(ServerImagePath, _modelName, _recipeName);
                    if (imageBytes != null)
                    {
                        LoadPreviewFromBytes(imageBytes); // 바이트 배열로 이미지 띄우는 메서드 필요
                    }
                }
            }
        }

        private void LoadPreview(string path)
        {
            try
            {
                if (!File.Exists(path)) return;

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();

                PreviewImage = bitmap;
            }
            catch
            {
                // 미리보기 실패는 치명적이지 않으므로 무시
            }
        }

        [RelayCommand]
        private void SelectImage()
        {
            var dialog = new OpenFileDialog
            {
                Title = "기준 이미지 선택",
                Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp;*.tiff|모든 파일|*.*",
                FilterIndex = 1
            };

            if (dialog.ShowDialog() == true)
            {
                LocalImagePath = dialog.FileName;
                LoadPreview(LocalImagePath);
            }
        }

        [RelayCommand]
        private async Task Save(Window window)
        {
            if (_currentInfo == null)
            {
                MessageBox.Show("검사 정보가 없습니다.");
                return;
            }

            if (string.IsNullOrWhiteSpace(LocalImagePath) || !File.Exists(LocalImagePath))
            {
                MessageBox.Show("기준 이미지를 선택해 주세요.");
                return;
            }

            if (string.IsNullOrWhiteSpace(_modelName) || string.IsNullOrWhiteSpace(_recipeName))
            {
                MessageBox.Show("모델명과 레시피명이 필요합니다.");
                return;
            }

            try
            {
                // 기존 기준 이미지가 있으면 삭제 (선택적 - 서버에서 자동으로 덮어쓰기)
                // 서버에 업로드 (레시피별 폴더에 저장)
                // 기존 이미지 수정 시에도 같은 폴더에 저장됨
                var uploadResult = await _imageUploadService.UploadReferenceImageAsync(LocalImagePath, _modelName, _recipeName);
                if (uploadResult == null || !uploadResult.Success || string.IsNullOrWhiteSpace(uploadResult.FilePath))
                {
                    MessageBox.Show("기준 이미지 업로드에 실패했습니다.");
                    return;
                }

                ServerImagePath = uploadResult.FilePath;

                // 파라미터 객체 생성 및 저장
                var param = new ReferenceImageParams
                {
                    TemplateImagePath = ServerImagePath,
                    TemplateImageLocalPath = LocalImagePath
                };

                _currentInfo.SetParams(param);

                // 로컬 메모리에만 저장 (DB 저장은 WorkEditViewModel의 "최종 저장"에서 일괄 처리)
                MessageBox.Show("기준 이미지가 설정되었습니다.\n작업 순서 창에서 '저장' 버튼을 눌러야 DB에 저장됩니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
                window.DialogResult = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"기준 이미지 설정 중 오류가 발생했습니다: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private void Close(Window window)
        {
            window.DialogResult = false;
        }

        private void LoadPreviewFromBytes(byte[] bytes)
        {
            try
            {
                using (var stream = new MemoryStream(bytes))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = stream;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    PreviewImage = bitmap;
                }
            }
            catch { /* 로깅 */ }
        }
    }
}


