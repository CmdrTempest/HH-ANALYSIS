namespace hh_analysis.Models;

public class CrawlerState
{
    public int Id { get; set; } = 1;
    public int LastPage { get; set; }
    public int LastVacancyIndex { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

