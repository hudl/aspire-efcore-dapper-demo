using Dapper;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Add service defaults & Aspire client integrations.
builder.AddServiceDefaults();

// Add services to the container.
builder.Services.AddProblemDetails();
builder.Services.AddControllers();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("appdb")
    ?? builder.Configuration.GetConnectionString("postgres")
    ?? "Host=localhost;Port=5432;Database=appdb;Username=postgres;Password=postgres";

builder.Services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(connectionString)
    .UseAsyncSeeding(async (context, _, cancellationToken) =>
    {
        if (await context.Set<WeatherReading>().AnyAsync(cancellationToken))
            return;

        context.Set<WeatherReading>().AddRange(
            new WeatherReading { RecordedOn = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-4)), TemperatureC = -3, Summary = "Cold" },
            new WeatherReading { RecordedOn = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3)), TemperatureC = 2, Summary = "Cool" },
            new WeatherReading { RecordedOn = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)), TemperatureC = 11, Summary = "Mild" },
            new WeatherReading { RecordedOn = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)), TemperatureC = 21, Summary = "Warm" },
            new WeatherReading { RecordedOn = DateOnly.FromDateTime(DateTime.UtcNow), TemperatureC = 30, Summary = "Hot" }
        );

        await context.SaveChangesAsync(cancellationToken);
    }));
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddHostedService<DbSeedService>();

SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

string[] summaries =
    ["Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"];

app.MapGet("/", () => "API service is running. Navigate to /weatherforecast to see sample data.");

app.MapGet("/weatherforecast", () =>
    {
        var forecast = Enumerable.Range(1, 5).Select(index =>
                new WeatherForecast
                (
                    DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
                    Random.Shared.Next(-20, 55),
                    summaries[Random.Shared.Next(summaries.Length)]
                ))
            .ToArray();
        return forecast;
    })
    .WithName("GetWeatherForecast");

app.MapGet("/db/parity", async (
        AppDbContext dbContext,
        NpgsqlDataSource dataSource,
        int minTemperatureC = 0,
        int take = 5) =>
    {
        take = Math.Clamp(take, 1, 100);

        var efRows = await dbContext.WeatherReadings
            .AsNoTracking()
            .Where(reading => reading.TemperatureC >= minTemperatureC)
            .OrderBy(reading => reading.RecordedOn)
            .ThenBy(reading => reading.Id)
            .Take(take)
            .Select(reading => new WeatherReadingDto(
                reading.Id,
                reading.RecordedOn,
                reading.TemperatureC,
                reading.Summary))
            .ToListAsync();

        const string sql = """
                           SELECT id, recorded_on AS RecordedOn, temperature_c AS TemperatureC, summary
                           FROM weather_readings
                           WHERE temperature_c >= @minTemperatureC
                           ORDER BY recorded_on, id
                           LIMIT @take;
                           """;

        await using var connection = await dataSource.OpenConnectionAsync();
        var dapperRows = (await connection.QueryAsync<WeatherReadingDto>(sql, new { minTemperatureC, take }))
            .ToList();

        return TypedResults.Ok(new ParityResult(
            EfCoreMatchesDapper: efRows.SequenceEqual(dapperRows),
            Filter: new QueryFilter(minTemperatureC, take),
            EfCore: efRows,
            Dapper: dapperRows));
    })
    .WithName("GetDbParity");

app.MapDefaultEndpoints();

app.Run();

public sealed class DbSeedService(IServiceProvider services, ILogger<DbSeedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Database.EnsureCreatedAsync(stoppingToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Database initialisation was skipped. DB endpoints may fail until PostgreSQL is reachable.");
        }
    }
}

public record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}

public record WeatherReadingDto(int Id, DateOnly RecordedOn, int TemperatureC, string Summary);

public record QueryFilter(int MinTemperatureC, int Take);

public record ParityResult(
    bool EfCoreMatchesDapper,
    QueryFilter Filter,
    IReadOnlyList<WeatherReadingDto> EfCore,
    IReadOnlyList<WeatherReadingDto> Dapper);

public sealed class WeatherReading
{
    public int Id { get; set; }
    public DateOnly RecordedOn { get; set; }
    public int TemperatureC { get; set; }
    public string Summary { get; set; } = string.Empty;
}

public sealed class DateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly>
{
    public override void SetValue(System.Data.IDbDataParameter parameter, DateOnly value)
        => parameter.Value = value.ToDateTime(TimeOnly.MinValue);

    public override DateOnly Parse(object value) => value switch
    {
        DateOnly d => d,
        DateTime dt => DateOnly.FromDateTime(dt),
        _ => DateOnly.FromDateTime(Convert.ToDateTime(value))
    };
}

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<WeatherReading> WeatherReadings => Set<WeatherReading>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WeatherReading>(entity =>
        {
            entity.ToTable("weather_readings");
            entity.HasKey(reading => reading.Id);
            entity.Property(reading => reading.Id).HasColumnName("id");
            entity.Property(reading => reading.RecordedOn).HasColumnName("recorded_on");
            entity.Property(reading => reading.TemperatureC).HasColumnName("temperature_c");
            entity.Property(reading => reading.Summary).HasColumnName("summary");
        });
    }
}