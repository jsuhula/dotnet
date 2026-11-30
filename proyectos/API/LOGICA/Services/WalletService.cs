using LOGICA.Data;
using LOGICA.DTOs.Common;
using LOGICA.DTOs.Deposits;
using LOGICA.DTOs.Statements;
using LOGICA.DTOs.Wallets;
using LOGICA.Exceptions;
using LOGICA.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LOGICA.Services;

public interface IWalletService
{
    Task<WalletSummaryDto> GetWalletByIdAsync(Guid walletId, CancellationToken ct = default);
    Task<DepositResponseDto> DepositAsync(Guid walletId, DepositRequestDto request, CancellationToken ct = default);
    Task<PagedResult<StatementItemDto>> GetStatementAsync(Guid walletId, StatementQueryDto query, CancellationToken ct = default);
}

public class WalletService : IWalletService
{
    private readonly AppDbContext _context;
    private readonly ILogger<WalletService> _logger;

    public WalletService(AppDbContext context, ILogger<WalletService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<WalletSummaryDto> GetWalletByIdAsync(Guid walletId, CancellationToken ct = default)
    {
        var wallet = await _context.Wallets
            .AsNoTracking()
            .Include(w => w.User)
            .Where(w => w.Id == walletId)
            .Select(w => new WalletSummaryDto(
                w.Id,
                w.UserId,
                w.User.Email,
                w.Currency,
                w.Balance,
                w.IsLocked,
                w.CreatedAtUtc
            ))
            .FirstOrDefaultAsync(ct);

        if (wallet == null)
            throw new KeyNotFoundException($"La billetera con ID '{walletId}' no existe.");

        return wallet;
    }

    public async Task<DepositResponseDto> DepositAsync(Guid walletId, DepositRequestDto request, CancellationToken ct = default)
    {
        var strategy = _context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _context.Database.BeginTransactionAsync(ct);

            try
            {
                var wallet = await _context.Wallets
                    .FirstOrDefaultAsync(w => w.Id == walletId, ct);

                if (wallet == null)
                    throw new KeyNotFoundException($"La billetera con ID '{walletId}' no fue encontrada.");

                if (wallet.IsLocked)
                    throw new WalletLockedException($"La billetera '{walletId}' se encuentra bloqueada.");

                // Actualizar saldo
                wallet.Balance += request.Amount;
                wallet.UpdatedAtUtc = DateTime.UtcNow;

                // Crear transacción de depósito
                var reference = $"DEP-{Guid.NewGuid():N}"[..18].ToUpper();
                var transaction = new Transaction
                {
                    TransactionReference = reference,
                    SourceWalletId = null,
                    DestinationWalletId = wallet.Id,
                    Amount = request.Amount,
                    Currency = wallet.Currency,
                    TransactionType = "DEPOSIT",
                    Status = "COMPLETED",
                    CreatedAtUtc = DateTime.UtcNow
                };

                _context.Transactions.Add(transaction);
                await _context.SaveChangesAsync(ct);

                // Crear asiento en el libro mayor (CREDIT)
                var ledgerEntry = new LedgerEntry
                {
                    TransactionId = transaction.Id,
                    WalletId = wallet.Id,
                    EntryType = "CREDIT",
                    Amount = request.Amount,
                    BalanceAfter = wallet.Balance,
                    Description = request.Description,
                    CreatedAtUtc = DateTime.UtcNow
                };

                _context.LedgerEntries.Add(ledgerEntry);
                await _context.SaveChangesAsync(ct);

                await tx.CommitAsync(ct);

                _logger.LogInformation("Depósito exitoso de {Amount} {Currency} en billetera {WalletId}", 
                    request.Amount, wallet.Currency, wallet.Id);

                return new DepositResponseDto(
                    wallet.Id,
                    wallet.Balance,
                    transaction.Id,
                    reference,
                    transaction.CreatedAtUtc
                );
            }
            catch (DbUpdateConcurrencyException ex)
            {
                await tx.RollbackAsync(ct);
                _logger.LogWarning(ex, "Conflicto de concurrencia al procesar depósito en {WalletId}", walletId);
                throw new ConcurrencyConflictException("La billetera fue modificada simultáneamente por otro proceso. Por favor reintente.");
            }
            catch (Exception)
            {
                await tx.RollbackAsync(ct);
                throw;
            }
        });
    }

    public async Task<PagedResult<StatementItemDto>> GetStatementAsync(Guid walletId, StatementQueryDto query, CancellationToken ct = default)
    {
        var exists = await _context.Wallets
            .AsNoTracking()
            .AnyAsync(w => w.Id == walletId, ct);

        if (!exists)
            throw new KeyNotFoundException($"La billetera con ID '{walletId}' no existe.");

        var pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
        var pageSize = query.PageSize is < 1 or > 100 ? 10 : query.PageSize;

        // CONSULTA DE ALTO RENDIMIENTO (AsNoTracking + Proyección + Paginación Server-Side)
        var dbQuery = _context.LedgerEntries
            .AsNoTracking()
            .Where(x => x.WalletId == walletId);

        if (query.FromDate.HasValue)
            dbQuery = dbQuery.Where(x => x.CreatedAtUtc >= query.FromDate.Value);

        if (query.ToDate.HasValue)
            dbQuery = dbQuery.Where(x => x.CreatedAtUtc <= query.ToDate.Value);

        var totalCount = await dbQuery.CountAsync(ct);

        var items = await dbQuery
            .OrderByDescending(x => x.CreatedAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new StatementItemDto(
                x.Id,
                x.TransactionId,
                x.EntryType,
                x.Amount,
                x.BalanceAfter,
                x.Description,
                x.CreatedAtUtc
            ))
            .ToListAsync(ct);

        var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);

        return new PagedResult<StatementItemDto>(
            items,
            totalCount,
            pageNumber,
            pageSize,
            totalPages,
            HasPreviousPage: pageNumber > 1,
            HasNextPage: pageNumber < totalPages
        );
    }
}
