using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using playground_aspire.ApiService.Contracts;

namespace playground_aspire.ApiService.Controllers;

[ApiController]
[Route("api/efcore-demo")]
public sealed class EfCoreDemoController(AppDbContext dbContext) : ControllerBase
{
    [HttpGet("raw-sql")]
    public async Task<IReadOnlyList<WeatherSqlRow>> GetWithRawSql(
        [FromQuery] int minTemperatureC = 0,
        [FromQuery] int take = 25,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take, 1, 100);

        FormattableString sql = $"""
                                 SELECT * FROM weather_readings
                                 WHERE temperature_c >= {minTemperatureC}
                                 ORDER BY recorded_on, id
                                 LIMIT {take}
                                 """;

        var rows = await dbContext.WeatherReadings
            .FromSql(sql)
            .ToListAsync(cancellationToken);

        return rows.Select(it => new WeatherSqlRow
        {
            Id = it.Id,
            RecordedOn = it.RecordedOn,
            TemperatureC = it.TemperatureC,
            Summary = it.Summary
        }).ToList();
    }

    [HttpGet("as-no-tracking")]
    public async Task<IReadOnlyList<WeatherSqlRow>> GetWithAsNoTracking(
        [FromQuery] int minTemperatureC = 0,
        [FromQuery] int take = 25,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take, 1, 100);

        return await dbContext.WeatherReadings
            .AsNoTracking()
            .Where(reading => reading.TemperatureC >= minTemperatureC)
            .OrderBy(reading => reading.RecordedOn)
            .ThenBy(reading => reading.Id)
            .Take(take)
            .Select(reading => new WeatherSqlRow
            {
                Id = reading.Id,
                RecordedOn = reading.RecordedOn,
                TemperatureC = reading.TemperatureC,
                Summary = reading.Summary
            })
            .ToListAsync(cancellationToken);
    }

    [HttpPost]
    public async Task<ActionResult<WeatherSqlRow>> Insert(
        [FromBody] InsertReadingRequest request,
        CancellationToken cancellationToken = default)
    {
        var reading = new WeatherReading
        {
            RecordedOn = request.RecordedOn,
            TemperatureC = request.TemperatureC,
            Summary = request.Summary
        };

        dbContext.WeatherReadings.Add(reading);
        await dbContext.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(GetWithAsNoTracking), new WeatherSqlRow
        {
            Id = reading.Id,
            RecordedOn = reading.RecordedOn,
            TemperatureC = reading.TemperatureC,
            Summary = reading.Summary
        });
    }

    [HttpPut("{id:int}/summary")]
    public async Task<ActionResult<AtomicUpdateResult>> AtomicUpdateSummary(
        int id,
        [FromBody] UpdateSummaryRequest request,
        CancellationToken cancellationToken = default)
    {
        var rowsAffected = await dbContext.WeatherReadings
            .Where(reading => reading.Id == id)
            .ExecuteUpdateAsync(
                updates => updates.SetProperty(reading => reading.Summary, request.Summary),
                cancellationToken);

        if (rowsAffected == 0)
        {
            return NotFound(new AtomicUpdateResult(rowsAffected, Updated: false));
        }

        return Ok(new AtomicUpdateResult(rowsAffected, Updated: true));
    }
}