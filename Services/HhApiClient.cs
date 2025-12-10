using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;

namespace hh_analysis.Services;

public class HhApiClient
{
    private readonly HttpClient _httpClient;
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public HhApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _jsonOptions.Converters.Add(new NullableDateTimeOffsetConverter());
    }

    public async Task<VacancySearchResult> SearchVacanciesAsync(VacancySearchRequest request, CancellationToken cancellationToken = default)
    {
        var query = new Dictionary<string, string?>();
        if (!string.IsNullOrWhiteSpace(request.Text)) query["text"] = request.Text;
        if (!string.IsNullOrWhiteSpace(request.Area)) query["area"] = request.Area;
        query["page"] = request.Page.ToString(CultureInfo.InvariantCulture);
        query["per_page"] = request.PerPage.ToString(CultureInfo.InvariantCulture);

        var url = QueryHelpers.AddQueryString("vacancies", query);
        var response = await _httpClient.GetAsync(url, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var problem = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new HttpRequestException($"HH search failed {(int)response.StatusCode}: {problem}", null, response.StatusCode);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonSerializer.DeserializeAsync<VacancySearchResult>(stream, _jsonOptions, cancellationToken)
               ?? new VacancySearchResult();
    }

    public async Task<HhVacancy?> GetVacancyAsync(string vacancyId, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"vacancies/{vacancyId}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            var problem = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new HttpRequestException($"HH API returned {(int)response.StatusCode}: {problem}", null, response.StatusCode);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonSerializer.DeserializeAsync<HhVacancy>(stream, _jsonOptions, cancellationToken);
    }
}

public class VacancySearchRequest
{
    public string Text { get; init; } = string.Empty;
    public string Area { get; init; } = "1";
    public int Page { get; init; } = 0;
    public int PerPage { get; init; } = 20;
}

public class VacancySearchResult
{
    [JsonPropertyName("items")]
    public IReadOnlyList<VacancySearchItem> Items { get; init; } = Array.Empty<VacancySearchItem>();

    [JsonPropertyName("found")]
    public int? Found { get; init; }

    [JsonPropertyName("pages")]
    public int? Pages { get; init; }

    [JsonPropertyName("page")]
    public int? Page { get; init; }
}

public class VacancySearchItem
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("alternate_url")]
    public string? AlternateUrl { get; init; }

    [JsonPropertyName("published_at")]
    [JsonConverter(typeof(NullableDateTimeOffsetConverter))]
    public DateTimeOffset? PublishedAt { get; init; }
}

public class HhVacancy
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("alternate_url")]
    public string? AlternateUrl { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }

    [JsonPropertyName("published_at")]
    [JsonConverter(typeof(NullableDateTimeOffsetConverter))]
    public DateTimeOffset? PublishedAt { get; init; }

    [JsonPropertyName("key_skills")]
    public IReadOnlyList<KeySkill>? KeySkills { get; init; }

    [JsonPropertyName("experience")]
    public Experience? Experience { get; init; }

    [JsonPropertyName("employment")]
    public Employment? Employment { get; init; }

    [JsonPropertyName("schedule")]
    public Schedule? Schedule { get; init; }

    [JsonPropertyName("employer")]
    public Employer? Employer { get; init; }

    [JsonPropertyName("salary")]
    public Salary? Salary { get; init; }

    [JsonPropertyName("area")]
    public Area? Area { get; init; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? Extra { get; init; }
}

public record KeySkill(
    [property: JsonPropertyName("name")] string? Name);

public record Experience(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name);

public record Employment(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name);

public record Schedule(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name);

/// <summary>
/// HH publishes timestamps like "2025-12-09T09:31:37+0300" (no colon in offset).
/// This converter tolerates both standard ISO and the HH offset format.
/// </summary>
public sealed class NullableDateTimeOffsetConverter : JsonConverter<DateTimeOffset?>
{
    public override DateTimeOffset? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        var raw = reader.GetString();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        // Try default parsing first.
        if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
        {
            return dto;
        }

        // Handle offsets without colon, e.g. +0300 -> +03:00
        if (raw is { Length: >= 5 })
        {
            var last5 = raw[^5..];
            if (last5[0] is '+' or '-' && char.IsDigit(last5[1]) && char.IsDigit(last5[2]) && char.IsDigit(last5[3]) && char.IsDigit(last5[4]))
            {
                var fixedOffset = $"{last5[0]}{last5[1]}{last5[2]}:{last5[3]}{last5[4]}";
                var repaired = raw[..^5] + fixedOffset;
                if (DateTimeOffset.TryParse(repaired, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out dto))
                {
                    return dto;
                }
            }
        }

        throw new JsonException($"Unable to parse DateTimeOffset from '{raw}'.");
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStringValue(value.Value.ToString("o"));
    }
}

public record Employer(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name);

public record Salary(
    [property: JsonPropertyName("from")] decimal? From,
    [property: JsonPropertyName("to")] decimal? To,
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("gross")] bool? Gross);

public record Area(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name);

