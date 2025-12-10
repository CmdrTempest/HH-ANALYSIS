namespace hh_analysis.Dtos;

public record JobOfferDto(
    Guid JobOfferId,
    string? HhId,
    string Title,
    string? Url,
    DateTime? PublishedAt,
    DateTime? ParsedAt,
    string? Description,
    int? SalaryFrom,
    int? SalaryTo,
    string? SalaryCurrency,
    string? EmployerName,
    string? EmployerId,
    string? AreaName,
    string? Experience,
    string? Employment,
    string? Schedule,
    string? Skills);

