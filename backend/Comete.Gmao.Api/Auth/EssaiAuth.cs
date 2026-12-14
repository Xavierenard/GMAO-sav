using System.Security.Claims;
using System.Text.Encodings.Web;
using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Comete.Gmao.Api.Auth;

/// <summary>
/// MODE ESSAI UNIQUEMENT (jamais en production) : permet de tester l'application sans compte Microsoft.
/// Le navigateur envoie « Authorization: Bearer essai:adresse@mail » ; la personne doit exister dans la table utilisateur.
/// Ce mode n'est enregistré que si l'environnement est « Development » ET « Essai:Actif » vaut true (voir Program.cs).
/// </summary>
public sealed class EssaiAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string Schema = "Essai";
    private const string ClaimOid = "http://schemas.microsoft.com/identity/claims/objectidentifier";
    private readonly NpgsqlDataSource _db;

    public EssaiAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
        UrlEncoder encoder, NpgsqlDataSource db) : base(options, logger, encoder)
    {
        _db = db;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var entete = Request.Headers.Authorization.ToString();
        const string prefixe = "Bearer essai:";
        if (!entete.StartsWith(prefixe, StringComparison.OrdinalIgnoreCase)) return AuthenticateResult.NoResult();
        var email = entete[prefixe.Length..].Trim();
        if (email.Length == 0) return AuthenticateResult.NoResult();

        await using var cn = await _db.OpenConnectionAsync();
        var oid = await cn.QuerySingleOrDefaultAsync<Guid?>(
            """
            update utilisateur set entra_oid = coalesce(entra_oid, gen_random_uuid()), updated_at = now()
            where lower(email) = lower(@email) and actif
            returning entra_oid
            """, new { email });
        if (oid is null) return AuthenticateResult.Fail("Utilisateur d'essai inconnu ou désactivé.");

        var identite = new ClaimsIdentity(
            new[] { new Claim(ClaimOid, oid.Value.ToString()), new Claim("oid", oid.Value.ToString()), new Claim(ClaimTypes.Name, email) },
            Schema, ClaimTypes.Name, ClaimTypes.Role);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identite), Schema));
    }
}

public sealed record EssaiUtilisateur(string Email, string Libelle, string Role);
