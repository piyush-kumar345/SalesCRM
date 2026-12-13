using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Options;

namespace SalesCRM.Infrastructure.Identity.Options;

/// <summary>
/// JWT configuration bound from configuration / .NET User Secrets.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    [Required]
    public string SigningKey { get; set; } = string.Empty;

    [Range(1, 60)]
    public int AccessTokenExpirationMinutes { get; set; } = 15;

    [Range(1, 90)]
    public int RefreshTokenExpirationDays { get; set; } = 7;
}

public sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Issuer))
        {
            return ValidateOptionsResult.Fail("Jwt:Issuer must be configured.");
        }

        if (string.IsNullOrWhiteSpace(options.Audience))
        {
            return ValidateOptionsResult.Fail("Jwt:Audience must be configured.");
        }

        if (string.IsNullOrWhiteSpace(options.SigningKey) ||
            Encoding.UTF8.GetByteCount(options.SigningKey) < 32)
        {
            return ValidateOptionsResult.Fail("Jwt:SigningKey must be configured and at least 32 bytes long.");
        }

        if (options.AccessTokenExpirationMinutes is < 1 or > 60)
        {
            return ValidateOptionsResult.Fail("Jwt:AccessTokenExpirationMinutes must be between 1 and 60.");
        }

        if (options.RefreshTokenExpirationDays is < 1 or > 90)
        {
            return ValidateOptionsResult.Fail("Jwt:RefreshTokenExpirationDays must be between 1 and 90.");
        }

        return ValidateOptionsResult.Success;
    }
}
