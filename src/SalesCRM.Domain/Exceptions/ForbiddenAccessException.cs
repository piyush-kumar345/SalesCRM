namespace SalesCRM.Domain.Exceptions;

/// <summary>
/// Represents an authorization failure for an authenticated user lacking required permissions.
/// </summary>
public sealed class ForbiddenAccessException(string message = "You do not have permission to perform this action.")
    : Exception(message);
