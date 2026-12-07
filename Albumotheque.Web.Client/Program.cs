using System.Net.Http.Json;
using System.Security.Claims;
using Albumotheque.Web.Client.Authentication;
using Albumotheque.Web.Client.Services;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

using var configurationClient = new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
};
var runtimeOptions = await configurationClient.GetFromJsonAsync<AuthRuntimeOptions>("auth/config")
    ?? throw new InvalidOperationException("The authentication runtime configuration is unavailable.");

builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AdminReportCountState>();
builder.Services.AddOidcAuthentication(options =>
{
    options.ProviderOptions.Authority = runtimeOptions.Authority;
    options.ProviderOptions.ClientId = runtimeOptions.ClientId;
    options.ProviderOptions.ResponseType = "code";
    options.ProviderOptions.DefaultScopes.Add("email");
    options.UserOptions.NameClaim = "preferred_username";
    options.UserOptions.RoleClaim = ClaimTypes.Role;
}).AddAccountClaimsPrincipalFactory<KeycloakAccountClaimsPrincipalFactory>();

builder.Services.AddScoped(_ => new PublicCatalogClient(new HttpClient
{
    BaseAddress = new Uri(runtimeOptions.ApiBaseUrl)
}));

builder.Services.AddHttpClient("AuthenticatedApi", client =>
    client.BaseAddress = new Uri(runtimeOptions.ApiBaseUrl))
    .AddHttpMessageHandler(sp => sp.GetRequiredService<AuthorizationMessageHandler>()
        .ConfigureHandler(authorizedUrls: [runtimeOptions.ApiBaseUrl]));
builder.Services.AddScoped(sp =>
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("AuthenticatedApi"));

await builder.Build().RunAsync();
