namespace LOGICA.Exceptions;

public class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(string message) : base(message) { }
}

public class InsufficientFundsException : Exception
{
    public InsufficientFundsException(string message) : base(message) { }
}

public class WalletLockedException : Exception
{
    public WalletLockedException(string message) : base(message) { }
}

public class IdempotencyPayloadMismatchException : Exception
{
    public IdempotencyPayloadMismatchException(string message) : base(message) { }
}
