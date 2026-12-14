using System.Data;
using Dapper;

namespace Comete.Gmao.Api.Data;

public static class DapperExtensions
{
    /// <summary>Première ligne du résultat sous forme de valeur (tuple), ou null s'il n'y a aucune ligne.</summary>
    public static async Task<T?> PremiereAsync<T>(this IDbConnection cn, CommandDefinition commande) where T : struct
    {
        var lignes = await cn.QueryAsync<T>(commande);
        foreach (var l in lignes) return l;
        return null;
    }
}
