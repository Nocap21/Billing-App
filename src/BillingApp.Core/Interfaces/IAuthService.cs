using BillingApp.Core.DTOs.Auth;

namespace BillingApp.Core.Interfaces;

public interface IAuthService
{
    Task<LoginResponseDto?> LoginAsync(LoginRequestDto request);
}
