namespace playground_aspire.ApiService.Contracts;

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