using Albumotheque.Web.Components;
using Albumotheque.Web.Client.Authentication;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();
builder.Services.AddAuthorization();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAuthorization();

app.UseAntiforgery();

app.MapGet("/auth/config", (IConfiguration configuration) =>
{
    var authority = $"{GetServiceEndpoint(configuration, "keycloak")}/realms/albumotheque";
    var apiBaseUrl = $"{GetServiceEndpoint(configuration, "apiservice")}/";
    return Results.Ok(new AuthRuntimeOptions(authority, "albumotheque-web", apiBaseUrl));
})
.AllowAnonymous();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Albumotheque.Web.Client._Imports).Assembly)
    .AllowAnonymous();

app.MapDefaultEndpoints();

app.Run();

static string GetServiceEndpoint(IConfiguration configuration, string serviceName)
{
    var endpoint = configuration[$"services:{serviceName}:https:0"]
        ?? configuration[$"services:{serviceName}:http:0"]
        ?? throw new InvalidOperationException(
            $"No Aspire service endpoint is configured for '{serviceName}'.");

    if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
        || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
    {
        throw new InvalidOperationException(
            $"The Aspire service endpoint for '{serviceName}' is not a valid HTTP URL.");
    }

    return endpoint.TrimEnd('/');
}
