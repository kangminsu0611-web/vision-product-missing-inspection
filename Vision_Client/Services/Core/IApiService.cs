using System.Collections.Generic;
using System.Threading.Tasks;

namespace Vision_Client.Services.Core
{
    /// <summary>
    /// 공통 API 서비스 인터페이스
    /// 모든 도메인 서비스가 구현해야 하는 기본 CRUD 작업 정의
    /// </summary>
    /// <typeparam name="T">도메인 엔티티 타입</typeparam>
    public interface IApiService<T> where T : class
    {
        /// <summary>
        /// 모든 항목 조회
        /// </summary>
        Task<List<T>> GetAllAsync();

        /// <summary>
        /// ID로 특정 항목 조회
        /// </summary>
        Task<T?> GetByIdAsync(int id);

        /// <summary>
        /// 새 항목 생성
        /// </summary>
        Task<bool> CreateAsync(T item);

        /// <summary>
        /// 기존 항목 수정
        /// </summary>
        Task<bool> UpdateAsync(T item);

        /// <summary>
        /// 항목 삭제
        /// </summary>
        Task<bool> DeleteAsync(int id);
    }
}
