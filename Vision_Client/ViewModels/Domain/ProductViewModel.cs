using CommunityToolkit.Mvvm.Messaging;
using System.Collections.ObjectModel;
using Vision_Client.Common.Messages;
using Vision_Client.Models.Domain;
using Vision_Client.Services.Domain;

namespace Vision_Client.ViewModels.Domain
{
    public partial class ProductViewModel : BaseCrudViewModel<ProductModel>
    {
        // [역할]
        // - 모델(ProductModel) CRUD 관리
        // - 모델 선택 시 메시지 발송(ModelSelectedMessage)
        // - RecipeViewModel이 모델 선택 메시지를 받아 해당 모델의 레시피 로드

        private readonly ProductModelService _productService = new ProductModelService();

        // 원본 모델 리스트 저장용
        private List<ProductModel> _allItems;

        public async Task LoadDataAsync()
        {
            
            var items = await FetchFromApi();
            
            if (items != null)
            {
                _allItems = items; // 원본 저장
                Items = new ObservableCollection<ProductModel>(items); // 화면 표시용
            }
        }

        protected override void OnItemSelected(ProductModel value)
        {
            base.OnItemSelected(value);

            // 선태된 모델이 있다면
            if (value != null)
            {
                WeakReferenceMessenger.Default.Send(new ModelSelectedMessage(value));
            }

        }

        protected override async Task<List<ProductModel>> FetchFromApi()
        {
            return await _productService.GetModelsAsync();
        }

        protected override async Task<bool> CreateToApi(ProductModel item)
        {                                                     
            return await _productService.CreateModelAsync(item);
        }

        protected override async Task<bool> UpdateToApi(ProductModel item)
        {
            return await _productService.UpdateModelAsync(item);
        }

        protected override async Task<bool> DeleteToApi(int id)
        {
            return await _productService.DeleteModelAsync(id);
        }
    }
}
