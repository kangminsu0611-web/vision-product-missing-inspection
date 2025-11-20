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

        public RecipeViewModel()
        {
            WeakReferenceMessenger.Default.Register<ModelSelectedMessage>(this, (r, m) =>
            {
                if (m.Value != null)
                {
                    _currentModelId = m.Value.Id;

                    System.Windows.MessageBox.Show($"[수신] 모델 ID {_currentModelId}번 받음! 레시피 조회를 시작합니다.");

                    SearchCommand.Execute(null);
                }
            });
        }

        protected override void OnItemSelected(Recipe item)
        {
            base.OnItemSelected(item);

            if (item != null)
            {
                WeakReferenceMessenger.Default.Send(new RecipeSelectedMessage(item));
            }
        }

        protected override async Task<List<Recipe>> FetchFromApi()
        {
            if (_currentModelId == 0) return new List<Recipe>();

            return await _recipeService.GetRecipesByModelIdAsync(_currentModelId);
        }

        protected override async Task<bool> CreateToApi(Recipe item)
        {
            if (_currentModelId == 0)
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
