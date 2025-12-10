namespace hh_analysis.Options;

public class HhCrawlerSettings
{
    public string BaseUrl { get; set; } = "https://api.hh.ru/";
    public string Query { get; set; } = "developer";
    public string Area { get; set; } = "1";
    public int PerPage { get; set; } = 20;
    public int MaxDegreeOfParallelism { get; set; } = 4;
    public string? ProxyUrl { get; set; }
    public int DelayBetweenRequestsMs { get; set; } = 1200;
}

