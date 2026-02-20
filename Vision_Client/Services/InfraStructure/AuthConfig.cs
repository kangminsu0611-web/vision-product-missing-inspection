using System;
using System.Collections.Generic;

namespace Vision_Client.Services.InfraStructure
{
    /// <summary>
    /// 하드코딩된 사용자 정보 및 권한 관리 클래스
    /// </summary>
    public static class AuthConfig
    {
        // 하드코딩된 사용자 정보
        private static readonly Dictionary<string, (string password, UserRole role)> Users = new()
        {
            { "user", ("user123", UserRole.User) },
            { "admin", ("admin123", UserRole.Admin) }
        };

        /// <summary>
        /// 로그인 검증
        /// </summary>
        /// <param name="username">사용자 이름</param>
        /// <param name="password">비밀번호</param>
        /// <returns>로그인 성공 시 역할, 실패 시 null</returns>
        public static UserRole? VerifyLogin(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
                return null;

            username = username.Trim().ToLower();

            if (Users.TryGetValue(username, out var userInfo))
            {
                if (userInfo.password == password)
                {
                    return userInfo.role;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// 사용자 권한 역할
    /// </summary>
    public enum UserRole
    {
        User,    // 일반 사용자 - 일부 기능 비활성화
        Admin    // 관리자 - 모든 기능 활성화
    }

    /// <summary>
    /// 전역 로그인 상태 관리 클래스
    /// </summary>
    public static class LoginManager
    {
        /// <summary>
        /// 현재 로그인된 사용자 이름
        /// </summary>
        public static string? CurrentUsername { get; private set; }

        /// <summary>
        /// 현재 사용자의 권한 역할
        /// </summary>
        public static UserRole? CurrentRole { get; private set; }

        /// <summary>
        /// 로그인 상태 여부
        /// </summary>
        public static bool IsLoggedIn => CurrentRole != null;

        /// <summary>
        /// 관리자 권한 여부
        /// </summary>
        public static bool IsAdmin => CurrentRole == UserRole.Admin;

        /// <summary>
        /// 로그인 수행
        /// </summary>
        public static void Login(string username, UserRole role)
        {
            CurrentUsername = username;
            CurrentRole = role;
        }

        /// <summary>
        /// 로그아웃 수행
        /// </summary>
        public static void Logout()
        {
            CurrentUsername = null;
            CurrentRole = null;
        }
    }
}



