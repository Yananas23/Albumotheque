using System.Security.Claims;
using Albumotheque.ApiService.Authentication;

namespace Albumotheque.Tests;

public sealed class KeycloakRoleClaimsTransformationTests
{
    [Fact]
    public async Task MapsRealmRolesToAuthorizationRoleClaimsWithoutDuplicates()
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("realm_access", """{"roles":["User","Admin"]}""")
        ],
        authenticationType: "Bearer");
        var principal = new ClaimsPrincipal(identity);
        var transformation = new KeycloakRoleClaimsTransformation();

        await transformation.TransformAsync(principal);
        await transformation.TransformAsync(principal);

        Assert.Contains(identity.Claims, claim =>
            claim.Type == identity.RoleClaimType && claim.Value == "User");
        Assert.Contains(identity.Claims, claim =>
            claim.Type == identity.RoleClaimType && claim.Value == "Admin");
        Assert.Equal(2, identity.FindAll(identity.RoleClaimType).Count());
    }

    [Fact]
    public async Task LeavesUnauthenticatedPrincipalUnchanged()
    {
        var identity = new ClaimsIdentity();
        var principal = new ClaimsPrincipal(identity);
        var transformation = new KeycloakRoleClaimsTransformation();

        var transformed = await transformation.TransformAsync(principal);

        Assert.Same(principal, transformed);
        Assert.Empty(identity.Claims);
    }
}
