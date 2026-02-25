var builder = DistributedApplication.CreateBuilder(args);

var cache = builder.AddRedis("cache").WithoutHttpsCertificate();

var postgresPassword = builder.AddParameter("postgres-password", "postgres", secret: true);
var postgres = builder.AddPostgres("postgres", password: postgresPassword)
    .WithHostPort(5432);
var appDb = postgres.AddDatabase("appdb");

var apiService = builder.AddProject<Projects.playground_aspire_ApiService>("apiservice")
    .WithReference(appDb)
    .WaitFor(appDb)
    .WithHttpHealthCheck("/health");

builder.AddProject<Projects.playground_aspire_Web>("webfrontend")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(cache)
    .WaitFor(cache)
    .WithReference(apiService)
    .WaitFor(apiService);

builder.Build().Run();