using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LOGICA.Data;
using LOGICA.DTOs.Transfers;
using LOGICA.Exceptions;
using LOGICA.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LOGICA.Services;

public interface ITransferService
{
    Task<TransferResponseDto> ExecuteTransferAsync(string idempotencyKey, TransferRequestDto request, string requestPath, CancellationToken ct = default);
}

public class TransferService : ITransferService
{
    private readonly AppDbContext _context;
    private readonly ILogger<TransferService> _logger;

    public TransferService(AppDbContext context, ILogger<TransferService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<TransferResponseDto> ExecuteTransferAsync(
        string idempotencyKey, 
        TransferRequestDto request, 
        string requestPath, 
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new ArgumentException("El encabezado 'Idempotency-Key' es obligatorio para procesar transferencias.", nameof(idempotencyKey));

        var requestJson = JsonSerializer.Serialize(request);
        var requestHash = ComputeSha256(requestJson);

        // 1. REGLA SENIOR DE IDEMPOTENCIA: Verificar si la clave ya fue procesada
        var existingKey = await _context.IdempotencyKeys
            .AsNoTracking()
            .FirstOrDefaultAsync(k => k.Key == idempotencyKey, ct);

        if (existingKey != null)
        {
            if (existingKey.ExpiresAtUtc < DateTime.UtcNow)
            {
                _logger.LogWarning("Clave de idempotencia {Key} expirada.", idempotencyKey);
            }
            else
            {
                if (existingKey.RequestHash != requestHash)
                {
                    throw new IdempotencyPayloadMismatchException(
                        "La clave 'Idempotency-Key' ya fue utilizada previamente con un cuerpo de solicitud diferente.");
                }

                _logger.LogInformation("Petición idempotente detectada para clave {Key}. Devolviendo respuesta previa.", idempotencyKey);
                var cachedResponse = JsonSerializer.Deserialize<TransferResponseDto>(existingKey.ResponseBody);
                if (cachedResponse != null)
                    return cachedResponse;
            }
        }

        // 2. ESTRATEGIA DE EJECUCIÓN RESILIENTE PARA SQL SERVER
        var strategy = _context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _context.Database.BeginTransactionAsync(ct);

            try
            {
                // 3. Cargar ambas billeteras (AsTracking para permitir mutación)
                var sourceWallet = await _context.Wallets
                    .FirstOrDefaultAsync(w => w.Id == request.SourceWalletId, ct);

                if (sourceWallet == null)
                    throw new KeyNotFoundException($"Billetera de origen '{request.SourceWalletId}' no encontrada.");

                var destWallet = await _context.Wallets
                    .FirstOrDefaultAsync(w => w.Id == request.DestinationWalletId, ct);

                if (destWallet == null)
                    throw new KeyNotFoundException($"Billetera de destino '{request.DestinationWalletId}' no encontrada.");

                // 4. Validaciones de Negocio Financiero
                if (sourceWallet.IsLocked)
                    throw new WalletLockedException("La billetera de origen está bloqueada temporalmente.");

                if (destWallet.IsLocked)
                    throw new WalletLockedException("La billetera de destino está bloqueada temporalmente.");

                if (sourceWallet.Currency != destWallet.Currency)
                    throw new InvalidOperationException($"Incompatibilidad de divisas: Origen ({sourceWallet.Currency}) vs Destino ({destWallet.Currency}).");

                if (sourceWallet.Balance < request.Amount)
                    throw new InsufficientFundsException($"Fondos insuficientes. Saldo actual: {sourceWallet.Balance:F4} {sourceWallet.Currency}, Requerido: {request.Amount:F4}.");

                // 5. Aplicar Débito y Crédito
                sourceWallet.Balance -= request.Amount;
                sourceWallet.UpdatedAtUtc = DateTime.UtcNow;

                destWallet.Balance += request.Amount;
                destWallet.UpdatedAtUtc = DateTime.UtcNow;

                // 6. Registrar Cabecera de Transacción
                var reference = $"TRF-{Guid.NewGuid():N}"[..18].ToUpper();
                var transaction = new Transaction
                {
                    TransactionReference = reference,
                    SourceWalletId = sourceWallet.Id,
                    DestinationWalletId = destWallet.Id,
                    Amount = request.Amount,
                    Currency = sourceWallet.Currency,
                    TransactionType = "TRANSFER",
                    Status = "COMPLETED",
                    CreatedAtUtc = DateTime.UtcNow
                };

                _context.Transactions.Add(transaction);
                await _context.SaveChangesAsync(ct);

                // 7. Partida Doble en Libro Mayor (Double-Entry Ledger)
                var debitEntry = new LedgerEntry
                {
                    TransactionId = transaction.Id,
                    WalletId = sourceWallet.Id,
                    EntryType = "DEBIT",
                    Amount = request.Amount,
                    BalanceAfter = sourceWallet.Balance,
                    Description = $"Transferencia enviada a {destWallet.Id}: {request.Description}",
                    CreatedAtUtc = DateTime.UtcNow
                };

                var creditEntry = new LedgerEntry
                {
                    TransactionId = transaction.Id,
                    WalletId = destWallet.Id,
                    EntryType = "CREDIT",
                    Amount = request.Amount,
                    BalanceAfter = destWallet.Balance,
                    Description = $"Transferencia recibida de {sourceWallet.Id}: {request.Description}",
                    CreatedAtUtc = DateTime.UtcNow
                };

                _context.LedgerEntries.AddRange(debitEntry, creditEntry);

                // 8. Construir respuesta final
                var responseDto = new TransferResponseDto(
                    transaction.Id,
                    reference,
                    sourceWallet.Id,
                    destWallet.Id,
                    request.Amount,
                    sourceWallet.Currency,
                    sourceWallet.Balance,
                    transaction.Status,
                    transaction.CreatedAtUtc
                );

                // 9. Registrar Clave de Idempotencia dentro de la misma transacción
                var idempotencyRecord = new IdempotencyKey
                {
                    Key = idempotencyKey,
                    RequestPath = requestPath,
                    RequestHash = requestHash,
                    StatusCode = 200,
                    ResponseBody = JsonSerializer.Serialize(responseDto),
                    CreatedAtUtc = DateTime.UtcNow,
                    ExpiresAtUtc = DateTime.UtcNow.AddHours(2)
                };

                _context.IdempotencyKeys.Add(idempotencyRecord);

                // 10. Persistir y confirmar atómicamente
                await _context.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);

                _logger.LogInformation("Transferencia exitosa {Ref}. {Amount} {Currency} de {Src} a {Dst}",
                    reference, request.Amount, sourceWallet.Currency, sourceWallet.Id, destWallet.Id);

                return responseDto;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                await tx.RollbackAsync(ct);
                _logger.LogWarning(ex, "Conflicto de concurrencia optimista al procesar transferencia entre {Src} y {Dst}",
                    request.SourceWalletId, request.DestinationWalletId);
                throw new ConcurrencyConflictException("Conflicto de concurrencia: una de las billeteras fue modificada en paralelo. Reintente la operación.");
            }
            catch (Exception)
            {
                await tx.RollbackAsync(ct);
                throw;
            }
        });
    }

    private static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
