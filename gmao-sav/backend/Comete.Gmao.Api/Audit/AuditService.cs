using System.Text.Json;
using System.Text.Json.Nodes;
using Comete.Gmao.Api.Auth;
using Dapper;
using Npgsql;

namespace Comete.Gmao.Api.Audit;

/// <summary>Écrit dans journal_audit (§24) dans la même transaction que la modification.</summary>
public sealed class AuditService(CurrentUser user)
{
    public async Task EcrireAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long utilisateurId,
        string action, string table, long enregistrementId, object? avant, object? apres, CancellationToken ct, DateTime? actionLeUtc = null)
    {
        await cn.ExecuteAsync(new CommandDefinition("""
            insert into journal_audit
                (utilisateur_id, action, table_cible, enregistrement_id, ancienne_valeur, nouvelle_valeur, adresse_ip, action_le)
            values
                (@utilisateurId, @action::action_audit, @table, @enregistrementId, @avant::jsonb, @apres::jsonb, @ip::inet, coalesce(@actionLe, now()))
            """,
            new
            {
                utilisateurId,
                action,
                table,
                enregistrementId,
                avant = Nettoyer(avant),
                apres = Nettoyer(apres),
                ip = user.AdresseIp,
                actionLe = actionLeUtc
            }, tx, cancellationToken: ct));
    }

    // Données personnelles : jamais copiées dans le journal, qui est inaltérable (RGPD, §25).
    // Le journal garde qui a fait quoi, quand, sur quel enregistrement, et les valeurs non personnelles.
    private static readonly HashSet<string> Masques = new(StringComparer.OrdinalIgnoreCase)
    {
        "telephone", "email", "adresse", "codepostal", "ville", "siret", "siren", "tvaintra", "comptecomptable",
        "prenom", "fonction", "signaturenom", "signatureimage", "signatureblob"
    };

    private static string? Nettoyer(object? valeur)
    {
        if (valeur is null) return null;
        var noeud = valeur is JsonElement e ? JsonNode.Parse(e.GetRawText()) : JsonSerializer.SerializeToNode(valeur);
        Filtrer(noeud);
        return noeud?.ToJsonString();
    }

    private static void Filtrer(JsonNode? n)
    {
        switch (n)
        {
            case JsonObject o:
                foreach (var cle in o.Select(p => p.Key).ToList())
                {
                    if (Masques.Contains(cle.Replace("_", ""))) o[cle] = "[masqué]";
                    else Filtrer(o[cle]);
                }
                break;
            case JsonArray t:
                foreach (var x in t) Filtrer(x);
                break;
        }
    }
}
