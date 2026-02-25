using Dapper;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using playground_aspire.ApiService.Contracts;

namespace playground_aspire.ApiService.Controllers;

[ApiController]
[Route("api/dapper-demo")]
public sealed class DapperDemoController(NpgsqlDataSource dataSource) : ControllerBase
{
    [HttpGet("raw-sql")]
    public async Task<IReadOnlyList<WeatherSqlRow>> GetWithRawSql(
        [FromQuery] int minTemperatureC = 0,
        [FromQuery] int take = 25,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take, 1, 100);

        const string sql = """
                           SELECT id,
                                  recorded_on AS RecordedOn,
                                  temperature_c AS TemperatureC,
                                  summary
                           FROM weather_readings
                           WHERE temperature_c >= @minTemperatureC
                           ORDER BY recorded_on, id
                           LIMIT @take;
                           """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<WeatherSqlRow>(
            new CommandDefinition(sql, new { minTemperatureC, take }, cancellationToken: cancellationToken));

        return rows.ToList();
    }

    [HttpPost]
    public async Task<ActionResult<WeatherSqlRow>> Insert(
        [FromBody] InsertReadingRequest request,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
                           INSERT INTO weather_readings (recorded_on, temperature_c, summary)
                           VALUES (@recordedOn, @temperatureC, @summary)
                           RETURNING id, recorded_on AS RecordedOn, temperature_c AS TemperatureC, summary;
                           """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleAsync<WeatherSqlRow>(
            new CommandDefinition(sql,
                new { recordedOn = request.RecordedOn, temperatureC = request.TemperatureC, summary = request.Summary },
                cancellationToken: cancellationToken));

        return CreatedAtAction(nameof(GetWithRawSql), row);
    }

    [HttpPut("{id:int}/summary")]
    public async Task<ActionResult<AtomicUpdateResult>> AtomicUpdateSummary(
        int id,
        [FromBody] UpdateSummaryRequest request,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
                           UPDATE weather_readings
                           SET summary = @summary
                           WHERE id = @id;
                           """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rowsAffected = await connection.ExecuteAsync(
            new CommandDefinition(sql, new { id, summary = request.Summary }, cancellationToken: cancellationToken));

        if (rowsAffected == 0)
        {
            return NotFound(new AtomicUpdateResult(rowsAffected, Updated: false));
        }

        return Ok(new AtomicUpdateResult(rowsAffected, Updated: true));
    }
}