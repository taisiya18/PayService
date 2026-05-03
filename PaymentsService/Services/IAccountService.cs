using PaymentsService.DTOs;

namespace PaymentsService.Services;

public interface IAccountService
{
    Task<AccountResponse> CreateAccountAsync(Guid userId);
    Task<AccountResponse> TopUpAccountAsync(Guid userId, decimal amount);
    Task<AccountResponse?> GetAccountByUserIdAsync(Guid userId);
}

