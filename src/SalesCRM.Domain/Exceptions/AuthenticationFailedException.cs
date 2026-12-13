namespace SalesCRM.Domain.Exceptions;

/// <summary>
/// Represents an authentication failure without exposing sensitive internal reasons.
/// </summary>
public sealed class AuthenticationFailedException(string message = "Invalid credentials or authentication token.")
    : Exception(message);
