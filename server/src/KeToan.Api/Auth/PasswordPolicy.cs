using KeToan.Domain.Common;

namespace KeToan.Api.Auth;

public static class PasswordPolicy
{
    public static void Validate(string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 8)
            throw new DomainException("Mật khẩu phải có ít nhất 8 ký tự.", "weak_password");
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new DomainException("Mật khẩu phải có cả chữ và số.", "weak_password");
    }
}
