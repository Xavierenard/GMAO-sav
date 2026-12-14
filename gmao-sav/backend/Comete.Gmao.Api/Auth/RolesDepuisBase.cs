using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Identity.Web;
using Npgsql;

namespace Comete.Gmao.Api.Auth;

/// <summary>
/// Le rôle de chaque personne est celui de la table utilisateur (géré par l'Administrateur dans l'application) :
/// pas besoin de passer par le portail Azure pour ajouter quelqu'un ou changer son rôle.
/// Microsoft Entra ID authentifie (SSO, MFA) ; la GMAO autorise.
/// À la première connexion, le compte Microsoft est relié à la fiche créée par l'administrateur grâce à l'adresse e-mail.
/// </summary>
public sealed class RolesDepuisBase(NpgsqlDataSource db, IMemoryCache cache) : IClaimsTransformation
{
    private const string Marqueur = "GMAO";

    private static readonly Dictionary<string, string> Correspondance = new()
    {
        ["ADMINISTRATEUR"] = Roles.Administrateur,
        ["RESPONSABLE_SAV"] = Roles.ResponsableSav,
        ["ASSISTANTE_SAV"] = Roles.AssistanteSav,
        ["TECHNICIEN"] = Roles.Technicien,
        ["DIRECTION"] = Roles.Direction
    };

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true || principal.Identities.Any(i => i.AuthenticationType == Marqueur))
            return principal;

        var oid = principal.GetObjectId();
        if (string.IsNullOrEmpty(oid)) return principal;

        var role = await cache.GetOrCreateAsync($"role:{oid}", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30); // un changement de rôle joue en moins de 30 s
            await using var cn = await db.OpenConnectionAsync();
            var r = await cn.QuerySingleOrDefaultAsync<string>(
                "select role::text from utilisateur where entra_oid = @oid::uuid and actif", new { oid });
            if (r is null)
            {
                var email = new[] { "preferred_username", ClaimTypes.Upn, "upn", ClaimTypes.Email, "email" }
                    .Select(t => principal.FindFirst(t)?.Value).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
                if (email is not null)
                    r = await cn.QuerySingleOrDefaultAsync<string>("""
                        update utilisateur set entra_oid = @oid::uuid, updated_at = now()
                        where lower(email) = lower(@email) and entra_oid is null and actif
                        returning role::text
                        """, new { oid, email });
            }
            return r;
        });

        if (role is not null && Correspondance.TryGetValue(role, out var nom))
        {
            var id = new ClaimsIdentity(Marqueur, ClaimTypes.Name, ClaimTypes.Role);
            id.AddClaim(new Claim(ClaimTypes.Role, nom));
            principal.AddIdentity(id);
        }
        return principal;
    }
}
