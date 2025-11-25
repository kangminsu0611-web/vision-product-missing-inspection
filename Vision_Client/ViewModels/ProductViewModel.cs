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

namespace Vision_Client.ViewModels
{
    public partial class ProductViewModel : BaseCrudViewModel<ProductModel>
    {
        private readonly ProductModelService _productService = new ProductModelService();

        protected override void OnItemSelected(ProductModel value)
        {
            base.OnItemSelected(value);

            if (value != null)
            {
                WeakReferenceMessenger.Default.Send(new ModelSelectedMessage(value));
                
                // 레시피, 부품 정보 가져왔다는 통합 메시지 표시
                System.Windows.MessageBox.Show($"[{value.Name}]의 레시피와 부품 조회를 성공했습니다.", "정보", MessageBoxButton.OK, MessageBoxImage.Information);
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
