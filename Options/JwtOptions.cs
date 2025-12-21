using System.ComponentModel.DataAnnotations;

namespace hh_analysis.Options;

public sealed class JwtOptions
{
    [Required]
    public string Issuer { get; init; } = default!;

    [Required]
    public string Audience { get; init; } = default!;

    [Required]
    [MinLength(32)]
    public string SigningKey { get; init; } = default!;

    [Range(1, 24 * 60)]
    public int AccessTokenLifetimeMinutes { get; init; } = 60;
}


