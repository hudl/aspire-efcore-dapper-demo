namespace playground_aspire.Web;

public class WeatherApiClient(HttpClient httpClient)
{
    public async Task<WeatherForecast[]> GetWeatherAsync(int maxItems = 10,
        CancellationToken cancellationToken = default)
    {
        List<WeatherForecast>? forecasts = null;

        await foreach (var forecast in httpClient.GetFromJsonAsAsyncEnumerable<WeatherForecast>("/weatherforecast",
                           cancellationToken))
        {
            if (forecasts?.Count >= maxItems)
            {
                break;
            }

            if (forecast is not null)
            {
                forecasts ??= [];
                forecasts.Add(forecast);
            }
        }

        return forecasts?.ToArray() ?? [];
    }

    public async Task<IReadOnlyList<WeatherSqlRow>> GetDapperRawSqlAsync(
        int minTemperatureC,
        int take,
        CancellationToken cancellationToken = default)
    {
        var rows = await httpClient.GetFromJsonAsync<List<WeatherSqlRow>>(
            $"/api/dapper-demo/raw-sql?minTemperatureC={minTemperatureC}&take={take}",
            cancellationToken);

        return rows ?? [];
    }

    public async Task<IReadOnlyList<WeatherSqlRow>> GetEfRawSqlAsync(
        int minTemperatureC,
        int take,
        CancellationToken cancellationToken = default)
    {
        var rows = await httpClient.GetFromJsonAsync<List<WeatherSqlRow>>(
            $"/api/efcore-demo/raw-sql?minTemperatureC={minTemperatureC}&take={take}",
            cancellationToken);

        return rows ?? [];
    }

    public async Task<IReadOnlyList<WeatherSqlRow>> GetEfAsNoTrackingAsync(
        int minTemperatureC,
        int take,
        CancellationToken cancellationToken = default)
    {
        var rows = await httpClient.GetFromJsonAsync<List<WeatherSqlRow>>(
            $"/api/efcore-demo/as-no-tracking?minTemperatureC={minTemperatureC}&take={take}",
            cancellationToken);

        return rows ?? [];
    }

    public async Task<WeatherSqlRow?> InsertWithDapperAsync(
        DateOnly recordedOn, int temperatureC, string summary,
        CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsJsonAsync("/api/dapper-demo",
            new InsertReadingRequest(recordedOn, temperatureC, summary), cancellationToken);

        return await response.Content.ReadFromJsonAsync<WeatherSqlRow>(cancellationToken);
    }

    public async Task<WeatherSqlRow?> InsertWithEfCoreAsync(
        DateOnly recordedOn, int temperatureC, string summary,
        CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsJsonAsync("/api/efcore-demo",
            new InsertReadingRequest(recordedOn, temperatureC, summary), cancellationToken);

        return await response.Content.ReadFromJsonAsync<WeatherSqlRow>(cancellationToken);
    }

    public async Task<AtomicUpdateResult?> UpdateSummaryWithDapperAsync(
        int id,
        string summary,
        CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PutAsJsonAsync($"/api/dapper-demo/{id}/summary",
            new UpdateSummaryRequest(summary), cancellationToken);

        return await response.Content.ReadFromJsonAsync<AtomicUpdateResult>(cancellationToken);
    }

    public async Task<AtomicUpdateResult?> UpdateSummaryWithEfCoreAsync(
        int id,
        string summary,
        CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PutAsJsonAsync($"/api/efcore-demo/{id}/summary",
            new UpdateSummaryRequest(summary), cancellationToken);

        return await response.Content.ReadFromJsonAsync<AtomicUpdateResult>(cancellationToken);
    }
}

public record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}

public sealed class WeatherSqlRow
{
    public int Id { get; set; }
    public DateOnly RecordedOn { get; set; }
    public int TemperatureC { get; set; }
    public string Summary { get; set; } = string.Empty;
}

public sealed record InsertReadingRequest(DateOnly RecordedOn, int TemperatureC, string Summary);

public sealed record UpdateSummaryRequest(string Summary);

public sealed record AtomicUpdateResult(int RowsAffected, bool Updated);