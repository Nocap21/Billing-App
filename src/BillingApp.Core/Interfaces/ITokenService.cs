using BillingApp.Core.Entities;

namespace BillingApp.Core.Interfaces;

public interface ITokenService
{
    (string Token, DateTime Expiry) CreateToken(ApplicationUser user, string role);
}
