using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Common;
using Vision_Client.Models;
using Vision_Client.Services;

namespace Vision_Client.ViewModels
{
    public partial class InfoViewModel : BaseCrudViewModel<Info>
    {
        private readonly InfoService _infoService = new InfoService();

        [ObservableProperty] private string _inspectionTypeInput = "Blob"; // 기본값
        [ObservableProperty] private int _cameraIdInput = 0;
        [ObservableProperty] private ObservableCollection<ParameterItem> _inputParameters = new ObservableCollection<ParameterItem>();

        private int _currentRecipeId = 0;
        
        public InfoViewModel()
        {
            InputParameters = new ObservableCollection<ParameterItem>();

            WeakReferenceMessenger.Default.Register<RecipeSelectedMessage>(this, async(r, m) =>
            {
                if (m.Value != null)
                {
                    _currentRecipeId = m.Value.Id;

                    System.Windows.MessageBox.Show($"[수신] 레시피 ID {_currentRecipeId}번 받음! 정보 조회를 시작합니다.");

                    await SearchCommand.ExecuteAsync(null);
                }
            });
        }

        protected override void OnItemSelected(Info item)
        {
            base.OnItemSelected(item);

            if (item != null)
            {
                InspectionTypeInput = item.InspectionType;
                CameraIdInput = item.CameraId;

                InputParameters.Clear();
                foreach (var p in item.ParameterList)
                {
                    InputParameters.Add(new ParameterItem { Name = p.Name, Value = p.Value });
                }
            }
        }

        protected override async Task<List<Info>> FetchFromApi()
        {
            if (_currentRecipeId == 0)
            {
                return new List<Info>();
            }

            var list = await _infoService.GetInfosByRecipeIdAsync(_currentRecipeId);

            foreach (var info in list)
            {
                info.SyncJsonToList();
            }
            return list;
        }

        protected override async Task<bool> CreateToApi(Info item)
        {
            if (_currentRecipeId == 0)
            {
                System.Windows.MessageBox.Show("레시피를 먼저 선택해주세요!");
                return false;
            }

            item.RecipeId = _currentRecipeId;
            item.InspectionType = InspectionTypeInput;
            item.CameraId = CameraIdInput;

            item.ParameterList = new List<ParameterItem>(InputParameters);
            item.SyncListToJson();

            return await _infoService.CreateInfoAsync(item);
        }

        protected override async Task<bool> UpdateToApi(Info item)
        {
            item.InspectionType = InspectionTypeInput;
            item.CameraId = CameraIdInput;

            item.ParameterList = new List<ParameterItem>(SelectedItem.ParameterList);
            item.SyncListToJson();

            return await _infoService.UpdateInfoAsync(item);
        }

        protected override async Task<bool> DeleteToApi(int id)
        {
            return await _infoService.DeleteInfoAsync(id);
        }

    }
}
