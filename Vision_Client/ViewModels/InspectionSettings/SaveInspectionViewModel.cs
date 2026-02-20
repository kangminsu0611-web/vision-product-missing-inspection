using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using Vision_Client.Models.Inspection.Others;
using CommunityToolkit.Mvvm.Messaging;
using Vision_Client.Common.Messages;
using Vision_Client.Models.Domain;
using Vision_Client.Services.Domain;

namespace Vision_Client.ViewModels.InspectionSettings
{
    public partial class SaveInspectionViewModel : ObservableObject
    {
        private Info _currentInfo;
        private readonly InfoService _infoService = new InfoService();

        [ObservableProperty]
        private string _savePath = "";

        // Windows API 상수 및 구조체
        private const uint BIF_NEWDIALOGSTYLE = 0x00000040;
        private const uint BIF_RETURNONLYFSDIRS = 0x00000001;

        [DllImport("shell32.dll")]
        private static extern IntPtr SHBrowseForFolder(ref BROWSEINFO lpbi);

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        private static extern bool SHGetPathFromIDList(IntPtr hwnd, [MarshalAs(UnmanagedType.LPTStr)] StringBuilder pszPath, int cch);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct BROWSEINFO
        {
            public IntPtr hwndOwner;
            public IntPtr pidlRoot;
            public string pszDisplayName;
            [MarshalAs(UnmanagedType.LPTStr)]
            public string lpszTitle;
            public uint ulFlags;
            public IntPtr lpfn;
            public IntPtr lParam;
            public int iImage;
        }

        public SaveInspectionViewModel()
        {
        }

        // 데이터 로드 (DB -> ViewModel)
        public void LoadData(Info info)
        {
            _currentInfo = info;

            // JSON 파싱
            var p = info.GetParams<SaveParams>();
            
            if (p == null)
            {
                p = new SaveParams();
            }

            SavePath = p.SavePath ?? "";
        }

        // 폴더 선택 다이얼로그 (WPF 네이티브 - Windows API 직접 호출)
        [RelayCommand]
        private void SelectFolder()
        {
            var window = Application.Current.MainWindow;
            IntPtr ownerHandle = IntPtr.Zero;
            if (window != null)
            {
                ownerHandle = new WindowInteropHelper(window).Handle;
            }

            BROWSEINFO browseInfo = new BROWSEINFO
            {
                hwndOwner = ownerHandle,
                lpszTitle = "결과를 저장할 폴더를 선택하세요",
                ulFlags = BIF_NEWDIALOGSTYLE | BIF_RETURNONLYFSDIRS
            };

            IntPtr pidl = SHBrowseForFolder(ref browseInfo);

            if (pidl != IntPtr.Zero)
            {
                StringBuilder path = new StringBuilder(260);
                if (SHGetPathFromIDList(pidl, path, path.Capacity))
                {
                    SavePath = path.ToString();
                }
                Marshal.FreeCoTaskMem(pidl);
            }
        }

        // 저장 및 닫기
        [RelayCommand]
        private async Task Save(Window window)
        {
            if (_currentInfo == null) return;

            // SavePath 유효성 검사
            if (string.IsNullOrWhiteSpace(SavePath))
            {
                MessageBox.Show("저장 경로를 선택해주세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 경로 존재 여부 확인 (선택적)
            if (!System.IO.Directory.Exists(SavePath))
            {
                var result = MessageBox.Show(
                    $"선택한 경로가 존재하지 않습니다:\n{SavePath}\n\n경로를 생성하시겠습니까?",
                    "경로 확인",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                
                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        System.IO.Directory.CreateDirectory(SavePath);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"경로 생성에 실패했습니다:\n{ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }
                }
                else
                {
                    return;
                }
            }

            JObject existingParams = _currentInfo.Parameters as JObject ?? new JObject();

            // SaveParams 저장
            var saveParams = new SaveParams
            {
                SavePath = SavePath
            };

            var newJson = JObject.FromObject(saveParams);

            // 기존 데이터와 병합
            existingParams.Merge(newJson, new JsonMergeSettings
            {
                MergeArrayHandling = MergeArrayHandling.Replace
            });

            _currentInfo.Parameters = existingParams;

            // Id가 0 이하면 새로 생성, 그 외에는 업데이트
            Info? resultInfo = null;
            string? errorMessage = null;

            if (_currentInfo.Id <= 0)
            {
                // 새로 생성
                resultInfo = await _infoService.CreateInfoAsync(_currentInfo);
                if (resultInfo == null)
                {
                    errorMessage = "새 항목 생성에 실패했습니다.";
                }
            }
            else
            {
                // 업데이트
                (resultInfo, errorMessage) = await _infoService.UpdateInfoAsync(_currentInfo);
            }

            if (resultInfo == null)
            {
                string errorMsg = !string.IsNullOrWhiteSpace(errorMessage) 
                    ? errorMessage 
                    : "저장 중 오류가 발생했습니다.";
                MessageBox.Show(errorMsg, "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // 생성된 경우 Id를 업데이트
            if (_currentInfo.Id <= 0 && resultInfo.Id > 0)
            {
                _currentInfo.Id = resultInfo.Id;
            }

            MessageBox.Show("설정이 저장되었습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
            WeakReferenceMessenger.Default.Send(new CloseWindowMessage(true));
        }

        [RelayCommand]
        private void Close(Window window)
        {
            WeakReferenceMessenger.Default.Send(new CloseWindowMessage(false));
        }
    }
}
