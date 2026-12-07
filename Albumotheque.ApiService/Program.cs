using System.Security.Claims;
using Albumotheque.ApiService.Authentication;
using Albumotheque.ApiService.Endpoints;
using Albumotheque.ApiService.Services;
using Albumotheque.Contracts;
using Albumotheque.Infrastructure.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Add service defaults & Aspire client integrations.
builder.AddServiceDefaults();

// Add services to the container.
builder.Services.AddProblemDetails();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<MusicBrainzRequestGate>();
var musicBrainzUserAgent = builder.Configuration["MusicBrainz:UserAgent"]
    ?? "Albumotheque/1.0 (+https://github.com/)";
builder.Services.AddHttpClient<IMusicBrainzClient, MusicBrainzClient>(client =>
{
    client.BaseAddress = new Uri("https://musicbrainz.org/ws/2/");
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(musicBrainzUserAgent);
});
builder.Services.AddHttpClient("CoverArtArchive", client =>
{
    client.BaseAddress = new Uri("https://coverartarchive.org/");
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(musicBrainzUserAgent);
});
var connectionString = builder.Configuration.GetConnectionString("albumothequedb")
    ?? throw new InvalidOperationException("The 'albumothequedb' connection string is not configured.");
builder.Services.AddDbContext<AlbumothequeDbContext>(options =>
    options.UseSqlServer(connectionString));

var keycloakEndpoint = GetServiceEndpoint(builder.Configuration, "keycloak");
var keycloakAuthority = $"{keycloakEndpoint}/realms/albumotheque";
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = keycloakAuthority;
        options.Audience = "albumotheque-api";
        options.RequireHttpsMetadata = true;
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            NameClaimType = "preferred_username",
            RoleClaimType = ClaimTypes.Role
        };
    });

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (allowedOrigins.Length == 0)
{
    throw new InvalidOperationException("No allowed browser origins are configured for CORS.");
}

builder.Services.AddCors(options =>
    options.AddPolicy("BlazorClient", policy =>
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()));
builder.Services.AddTransient<IClaimsTransformation, KeycloakRoleClaimsTransformation>();
builder.Services.AddScoped<IAlbumInteractionService, AlbumInteractionService>();
builder.Services.AddScoped<ICommentService, CommentService>();
builder.Services.AddScoped<IAlbumSuggestionService, AlbumSuggestionService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<IMusicBrainzImportService, MusicBrainzImportService>();
builder.Services.AddAuthorization(options =>
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin")));

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseExceptionHandler();
app.UseCors("BlazorClient");
app.UseAuthentication();
app.UseAuthorization();

app.MapAlbumEndpoints();
app.MapFavoriteEndpoints();
app.MapRatingEndpoints();
app.MapCommentEndpoints();
app.MapAlbumSuggestionEndpoints();
app.MapAdminEndpoints();
app.MapMusicBrainzEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    await using var scope = app.Services.CreateAsyncScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AlbumothequeDbContext>();
    await dbContext.Database.MigrateAsync();
    await DemoInteractionSeedData.SeedAsync(dbContext, CancellationToken.None);
}

app.MapGet("/api/profile", (ClaimsPrincipal user) =>
{
    var subject = user.FindFirst("sub")?.Value;
    if (string.IsNullOrWhiteSpace(subject))
    {
        return Results.Forbid();
    }

    return Results.Ok(new ProfileIdentityDto(
        subject,
        user.FindFirst("preferred_username")?.Value,
        user.FindFirst("email")?.Value));
})
.WithName("GetProfile")
.WithSummary("Get identity information for the authenticated user")
.RequireAuthorization()
.Produces<ProfileIdentityDto>()
.Produces(StatusCodes.Status401Unauthorized);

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
