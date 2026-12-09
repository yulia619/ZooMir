
using System;

namespace ZooMir
{
    public static class Session
    {
        public static int UserID { get; set; }
        public static string FullName { get; set; }
        public static string Login { get; set; }
        public static string Role { get; set; }
        public static string Token { get; set; }
        public static DateTime TokenExpiresAt { get; set; }

        public static bool IsAdmin
        {
            get
            {
                return UserID > 0 &&
                    string.Equals(
                        Role,
                        "Администратор",
                        StringComparison.OrdinalIgnoreCase);
            }
        }

        public static bool IsCustomer
        {
            get
            {
                return UserID > 0 &&
                    string.Equals(
                        Role,
                        "Покупатель",
                        StringComparison.OrdinalIgnoreCase);
            }
        }

        public static bool IsAuthorized
        {
            get
            {
                return (IsAdmin || IsCustomer) &&
                    !string.IsNullOrWhiteSpace(Token) &&
                    TokenExpiresAt > DateTime.UtcNow;
            }
        }

        public static void Clear()
        {
            UserID = 0;
            FullName = null;
            Login = null;
            Role = null;
            Token = null;
            TokenExpiresAt = DateTime.MinValue;
        }
    }
}
