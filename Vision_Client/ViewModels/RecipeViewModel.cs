using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Vision_Client.Common;
using Vision_Client.Common.Messages;
using Vision_Client.Models;
using Vision_Client.Services;
using Vision_Client.Views;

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
            // "선택 적용" 버튼을 눌러 메인 화면에 반영
        }

        [RelayCommand]
        private async void OpenEditor()
        {
            if (SelectedItem == null)
            {
                MessageBox.Show("수정할 레시피를 선택해주세요.", "알림");
                return;
            }

            try
            {
                // 편집용 뷰모델 생성
                var workEditVM = new WorkEditViewModel();

                // [핵심] 데이터 주입! (선택된 레시피를 넘겨줌)
                // 여기서 DB 조회 등을 수행하고, 다 될 때까지 기다립니다.
                await workEditVM.LoadDataAsync(_currentModel, SelectedItem);

                // 뷰 생성 및 연결
                var workEditWindow = new WorkEditView();
                workEditWindow.DataContext = workEditVM; // 뷰모델 꽂아주기

                // 창 띄우기
                workEditWindow.Show();

                // (선택 사항) 창이 닫힌 후, 변경사항이 있으면 목록 새로고침?
                // await FetchFromApi(); 
            }
            catch (Exception ex)
            {
                MessageBox.Show($"편집 창을 여는 중 오류 발생: {ex.Message}");
            }
        }

        [RelayCommand]
        private void ApplyRecipe(Window window)
        {
            if (SelectedItem == null)
            {
                MessageBox.Show("적용할 레시피를 선택해주세요.");
                return;
            }

            // "선택 적용" 버튼 클릭 시 메인 화면에 레시피 적용
            WeakReferenceMessenger.Default.Send(new RecipeSelectedMessage(this.SelectedItem, _currentModel));

            window?.Close();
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
            var (success, errorMessage) = await _recipeService.DeleteRecipeAsync(id);
            if (!success && !string.IsNullOrWhiteSpace(errorMessage))
            {
                MessageBox.Show(errorMessage, "삭제 실패", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            return success;
        }

    }
}
