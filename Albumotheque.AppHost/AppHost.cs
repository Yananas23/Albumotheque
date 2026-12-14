var builder = DistributedApplication.CreateBuilder(args);
var isCi = string.Equals(
    builder.Configuration["CI"],
    "true",
    StringComparison.OrdinalIgnoreCase);

var sqlServer = builder.AddSqlServer("sql");
if (!isCi)
{
    sqlServer.WithDataVolume()
        .WithLifetime(ContainerLifetime.Persistent);
}

var albumothequeDb = sqlServer.AddDatabase("albumothequedb");

var keycloak = builder.AddKeycloak("keycloak");
if (!isCi)
{
    keycloak.WithDataVolume();
}

keycloak.WithRealmImport("Keycloak");

if (isCi)
{
#pragma warning disable ASPIRECERTIFICATES001
    keycloak.WithoutHttpsCertificate();
#pragma warning restore ASPIRECERTIFICATES001
}

var apiService = (isCi
    ? builder.AddProject<Projects.Albumotheque_ApiService>("apiservice", launchProfileName: "http")
    : builder.AddProject<Projects.Albumotheque_ApiService>("apiservice"))
    .WithExternalHttpEndpoints()
    .WithReference(albumothequeDb)
    .WithReference(keycloak)
    .WaitFor(albumothequeDb)
    .WaitFor(keycloak)
    .WithHttpHealthCheck("/health", endpointName: "http");

var webFrontend = (isCi
    ? builder.AddProject<Projects.Albumotheque_Web>("webfrontend", launchProfileName: "http")
    : builder.AddProject<Projects.Albumotheque_Web>("webfrontend"))
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health", endpointName: "http")
    .WithReference(apiService)
    .WithReference(keycloak)
    .WaitFor(keycloak)
    .WaitFor(apiService);

apiService
    .WithEnvironment("Cors__AllowedOrigins__0", webFrontend.GetEndpoint("http"));

if (!isCi)
{
    apiService.WithEnvironment(
        "Cors__AllowedOrigins__1",
        webFrontend.GetEndpoint("https"));
}

builder.Build().Run();
