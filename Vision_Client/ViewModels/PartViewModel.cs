using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Common;
using Vision_Client.Common.Messages;
using Vision_Client.Models;
using Vision_Client.Services;

namespace Vision_Client.ViewModels
{
    public partial class PartViewModel : BaseCrudViewModel<Part>
    {
        private readonly PartService _partService = new PartService();

        private int _currentModelId = 0;

        public PartViewModel()
        {
            WeakReferenceMessenger.Default.Register<ModelSelectedMessage>(this, (r, m) =>
            {
                if (m.Value != null)
                {
                    _currentModelId = m.Value.Id;
                    SearchCommand.Execute(null);
                }
            });
        }
        protected override void OnItemSelected(Part item)
        {
            base.OnItemSelected(item);
        }

        protected override async Task<List<Part>> FetchFromApi()
        {
            if (_currentModelId == 0) return new List<Part>();

            return await _partService.GetPartsByModelIdAsync(_currentModelId);
        }
        protected override async Task<bool> CreateToApi(Part item)
        {
            if (_currentModelId == 0)
            {
                System.Windows.MessageBox.Show("모델이 선택되지 않았습니다. 부품을 생성할 수 없습니다.");
                return false;
            }

            item.ModelId = _currentModelId;
            return await _partService.CreatePartAsync(item);
        }
        protected override async Task<bool> UpdateToApi(Part item)
        {
            return await _partService.UpdatePartAsync(item);
        }
        protected override async Task<bool> DeleteToApi(int id)
        {
            return await _partService.DeletePartAsync(id);
        }
    }
}
