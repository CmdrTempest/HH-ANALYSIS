namespace hh_analysis.Dtos;

public sealed record RegisterRequest(string Email, string Password);

public sealed record LoginRequest(string Email, string Password);

public sealed record AuthResponse(
    Guid UserId,
    string Email,
    string AccessToken,
    DateTimeOffset ExpiresAt,
    string TokenType = "Bearer");


