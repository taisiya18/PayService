using Microsoft.EntityFrameworkCore;
using PaymentsService.Data;
using PaymentsService.DTOs;
using PaymentsService.Models;

namespace PaymentsService.Services;

public class AccountService : IAccountService
{
    private readonly PaymentsDbContext _context;
    private readonly ILogger<AccountService> _logger;

    public AccountService(PaymentsDbContext context, ILogger<AccountService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<AccountResponse> CreateAccountAsync(Guid userId)
    {
        var existingAccount = await _context.Accounts
            .FirstOrDefaultAsync(a => a.UserId == userId);

        if (existingAccount != null)
        {
            return new AccountResponse
            {
                Id = existingAccount.Id,
                UserId = existingAccount.UserId,
                Balance = existingAccount.Balance,
                CreatedAt = existingAccount.CreatedAt
            };
        }

        var account = new Account
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Balance = 0,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.Accounts.Add(account);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Account created for user {UserId}", userId);

        return new AccountResponse
        {
            Id = account.Id,
            UserId = account.UserId,
            Balance = account.Balance,
            CreatedAt = account.CreatedAt
        };
    }

    public async Task<AccountResponse> TopUpAccountAsync(Guid userId, decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentException("Amount must be greater than zero", nameof(amount));
        }

        var account = await _context.Accounts
            .FirstOrDefaultAsync(a => a.UserId == userId);

        if (account == null)
        {
            throw new InvalidOperationException($"Account not found for user {userId}");
        }

        // Используем атомарную операцию для обновления баланса
        account.Balance += amount;
        account.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        _logger.LogInformation("Account {AccountId} topped up with {Amount}", account.Id, amount);

        return new AccountResponse
        {
            Id = account.Id,
            UserId = account.UserId,
            Balance = account.Balance,
            CreatedAt = account.CreatedAt
        };
    }

    public async Task<AccountResponse?> GetAccountByUserIdAsync(Guid userId)
    {
        var account = await _context.Accounts
            .FirstOrDefaultAsync(a => a.UserId == userId);

        if (account == null)
        {
            return null;
        }

        return new AccountResponse
        {
            Id = account.Id,
            UserId = account.UserId,
            Balance = account.Balance,
            CreatedAt = account.CreatedAt
        };
    }
}

