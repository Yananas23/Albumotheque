using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace Albumotheque.ApiService.Authentication;

public sealed class KeycloakRoleClaimsTransformation : IClaimsTransformation
{
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        var identity = principal.Identities.FirstOrDefault(candidate => candidate.IsAuthenticated);
        var realmAccess = identity?.FindFirst("realm_access");
        if (identity is null || realmAccess is null)
        {
            return Task.FromResult(principal);
        }

        using var document = JsonDocument.Parse(realmAccess.Value);
        if (document.RootElement.TryGetProperty("roles", out var roles)
            && roles.ValueKind == JsonValueKind.Array)
        {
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
        }

        return Task.FromResult(principal);
    }
}
