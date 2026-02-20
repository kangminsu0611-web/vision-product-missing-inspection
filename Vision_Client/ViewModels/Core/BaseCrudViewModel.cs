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
using Vision_Client.Models.Domain;

namespace Vision_Client.ViewModels
{
    public abstract partial class BaseCrudViewModel<T> : ObservableObject where T : class, IModel, new()
    {
        // ========== 공통 속성 ==========
        [ObservableProperty] private ObservableCollection<T> _items = new ObservableCollection<T>();    // 데이터 리스트
        [ObservableProperty] private T _selectedItem;                                                   // 선택된 아이템
        [ObservableProperty] private int _idInput;                                                      // 입력창 : ID
        [ObservableProperty] private string _nameInput;                                                 // 입력창 : 이름

        partial void OnSelectedItemChanged(T value)
        {
            OnItemSelected(value);
        }

        protected virtual void OnItemSelected(T item)
        {
            if (item != null)
            {
                IdInput = item.Id;
                NameInput = item.Name;
            }
        }

        public virtual void Cleanup()
        {
            WeakReferenceMessenger.Default.UnregisterAll(this);
        }

        // ========== 추상 메서드 (자식이 구현) ==========
        protected abstract Task<System.Collections.Generic.List<T>> FetchFromApi();             // API 조회
        protected virtual Task<bool> CreateToApi(T item) { return Task.FromResult(false); }     // API 생성
        protected virtual Task<bool> UpdateToApi(T item) { return Task.FromResult(false); }     // API 수정
        protected virtual Task<bool> DeleteToApi(int id) { return Task.FromResult(false); }     // API 삭제

        // 생성
        [RelayCommand]
        private async Task Create()
        {
            var newItem = new T { Name = NameInput };
            if (await CreateToApi(newItem))
            {
                MessageBox.Show("생성되었습니다.");
                await Search(); // 성공하면 새로고침
                ClearInput();   // 입력창 비우기
            }
        }

        // 조회
        [RelayCommand]
        private async Task Search()
        {
            var list = await FetchFromApi(); // 자식한테 "야 데이터 가져와봐" 시킴
            Items.Clear();
            foreach (var item in list) Items.Add(item);
        }

        // 수정
        [RelayCommand]
        private async Task Update()
        {
            if (SelectedItem == null) return;

            var updateItem = new T
            {
                Id = SelectedItem.Id,
                Name = NameInput
            };

            if (await UpdateToApi(updateItem))
            {
                MessageBox.Show("수정되었습니다.");
                await Search(); // 성공하면 새로고침
                ClearInput();   // 입력창 비우기
            }
        }

        // 삭제
        [RelayCommand]
        private async Task Delete()
        {
            if (SelectedItem == null) return;
           
            if (MessageBox.Show("삭제하시겠습니까?", "경고", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            {
                if (await DeleteToApi(SelectedItem.Id))
                {
                    MessageBox.Show("삭제되었습니다.");
                    await Search(); // 성공하면 새로고침
                    ClearInput();   // 입력창 비우기
                }
                else
                {
                    MessageBox.Show("삭제에 실패했습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        protected virtual void ClearInput()
        {
            SelectedItem = null;
            IdInput = 0;
            NameInput = "";
        }
    }
}
