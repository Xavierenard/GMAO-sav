using Dapper;
using Microsoft.Identity.Web;
using Npgsql;

namespace Comete.Gmao.Api.Auth;

/// <summary>
/// Relie le compte Microsoft connecté à la table utilisateur.
/// Un compte Entra ID absent de la GMAO (ou désactivé) est refusé :
/// c'est l'administrateur qui ajoute les personnes.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor http, NpgsqlDataSource db)
{
    private long? _id;

    public async Task<long> GetIdAsync(CancellationToken ct = default)
    {
        if (_id is long id) return id;

        var oid = http.HttpContext?.User.GetObjectId()
                  ?? throw new UnauthorizedAccessException("Identifiant Microsoft absent du jeton.");

        await using var cn = await db.OpenConnectionAsync(ct);
        _id = await cn.QuerySingleOrDefaultAsync<long?>(new CommandDefinition(
                  "select id from utilisateur where entra_oid = @oid::uuid and actif",
                  new { oid }, cancellationToken: ct))
              ?? throw new UnauthorizedAccessException("Ce compte n'est pas enregistré dans la GMAO.");
        return _id.Value;
    }

    public bool EstDans(params string[] roles) => roles.Any(r => http.HttpContext?.User.IsInRole(r) == true);

    public string? AdresseIp => http.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
