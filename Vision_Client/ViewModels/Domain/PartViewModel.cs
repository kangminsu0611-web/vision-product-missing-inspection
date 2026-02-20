using CommunityToolkit.Mvvm.Messaging;
using Vision_Client.Common.Messages;
using Vision_Client.Models.Domain;
using Vision_Client.Services.Domain;

namespace Vision_Client.ViewModels.Domain
{
    public partial class PartViewModel : BaseCrudViewModel<Part>
    {
        // [역할]
        // - 부품(Part) CRUD 관리
        // - 모델 선택 메시지 수신(ModelSelectedMessage)
        // *** 현재 미사용중임 ***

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
