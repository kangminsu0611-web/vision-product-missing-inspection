using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Vision_Client.Models;
using Vision_Client.Services;
using Vision_Client.Common;
using Vision_Client.Common.Messages;
using Vision_Client.Views.Windows;

namespace Vision_Client.ViewModels
{
    public partial class ProductViewModel : BaseCrudViewModel<ProductModel>
    {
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
