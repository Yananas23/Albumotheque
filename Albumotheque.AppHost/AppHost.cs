var builder = DistributedApplication.CreateBuilder(args);

var sqlServer = builder.AddSqlServer("sql")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);
var albumothequeDb = sqlServer.AddDatabase("albumothequedb");

var keycloak = builder.AddKeycloak("keycloak")
    .WithDataVolume()
    .WithRealmImport("Keycloak");

var apiService = builder.AddProject<Projects.Albumotheque_ApiService>("apiservice")
    .WithExternalHttpEndpoints()
    .WithReference(albumothequeDb)
    .WithReference(keycloak)
    .WaitFor(albumothequeDb)
    .WaitFor(keycloak)
    .WithHttpHealthCheck("/health");

var webFrontend = builder.AddProject<Projects.Albumotheque_Web>("webfrontend")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(apiService)
    .WithReference(keycloak)
    .WaitFor(keycloak)
    .WaitFor(apiService);

apiService
    .WithEnvironment("Cors__AllowedOrigins__0", webFrontend.GetEndpoint("http"))
    .WithEnvironment("Cors__AllowedOrigins__1", webFrontend.GetEndpoint("https"));

builder.Build().Run();
