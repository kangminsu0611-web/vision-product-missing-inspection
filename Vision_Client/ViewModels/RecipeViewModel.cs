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
    public partial class RecipeViewModel : BaseCrudViewModel<Recipe>
    {
        private readonly RecipeService _recipeService = new RecipeService();

        private int _currentModelId = 0;
        private ProductModel _currentModel = null;  // 현재 선택된 모델 정보 저장

        public RecipeViewModel()
        {
            // 모델 선택도착 메시지 수신 등록
            WeakReferenceMessenger.Default.Register<ModelSelectedMessage>(this, async (r, m) =>
            {
                if (m.Value != null)
                {
                    _currentModelId = m.Value.Id;   // 선택된 모델 아이디 저장
                    _currentModel = m.Value;        // 선택된 모델 정보 저장

                    await LoadDataAsync();    // 해당 모델의 레시피 조회 시작
                }
            });
        }

        public async Task LoadDataAsync()
        {
            var items = await FetchFromApi();
            if (items != null)
            {
                Items = new ObservableCollection<Recipe>(items);
            }
            else
            {
                Items.Clear();
            }
        }

        protected override void OnItemSelected(Recipe item)
        {
            base.OnItemSelected(item);

            if (item != null)
            {
                WeakReferenceMessenger.Default.Send(new RecipeSelectedMessage(item, _currentModel));
            }
        }

        protected override async Task<List<Recipe>> FetchFromApi()
        {
            if (_currentModelId == -1) return new List<Recipe>();

            return await _recipeService.GetRecipesByModelIdAsync(_currentModelId);
        }
        
        protected override async Task<bool> CreateToApi(Recipe item)
        {
            if (_currentModelId == -1)
            {
                System.Windows.MessageBox.Show("모델이 선택되지 않았습니다. 레시피를 생성할 수 없습니다.");
                return false;
            }

            item.ModelId = _currentModelId;
            return await _recipeService.CreateRecipeAsync(item);
        }

        protected override async Task<bool> UpdateToApi(Recipe item)
        {
            return await _recipeService.UpdateRecipeAsync(item);
        }

        protected override async Task<bool> DeleteToApi(int id)
        {
            return await _recipeService.DeleteRecipeAsync(id);
        }

    }
}
