using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication.Internal;

namespace Albumotheque.Web.Client.Authentication;

public sealed class KeycloakAccountClaimsPrincipalFactory(
    IAccessTokenProviderAccessor accessor)
    : AccountClaimsPrincipalFactory<RemoteUserAccount>(accessor)
{
    public override async ValueTask<ClaimsPrincipal> CreateUserAsync(
        RemoteUserAccount account,
        RemoteAuthenticationUserOptions options)
    {
        var principal = await base.CreateUserAsync(account, options);
        var identity = principal.Identities.FirstOrDefault(candidate => candidate.IsAuthenticated);
        if (identity is null
            || !account.AdditionalProperties.TryGetValue("realm_access", out var realmAccess)
            || realmAccess is not JsonElement realmAccessJson
            || realmAccessJson.ValueKind != JsonValueKind.Object
            || !realmAccessJson.TryGetProperty("roles", out var roles)
            || roles.ValueKind != JsonValueKind.Array)
        {
            return principal;
        }

        foreach (var role in roles.EnumerateArray())
        {
            if (role.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var roleName = role.GetString();
            if (!string.IsNullOrWhiteSpace(roleName)
                && !identity.HasClaim(identity.RoleClaimType, roleName))
            {
                identity.AddClaim(new Claim(identity.RoleClaimType, roleName));
            }
        }

        return principal;
    }
}
