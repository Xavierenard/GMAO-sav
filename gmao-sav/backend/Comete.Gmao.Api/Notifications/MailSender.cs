using System.Net.Http.Headers;
using System.Net.Http.Json;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Options;

namespace Comete.Gmao.Api.Notifications;

public sealed class MailOptions
{
    public string TenantId { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    /// <summary>Boîte Outlook depuis laquelle partent les devis.</summary>
    public string Expediteur { get; set; } = "";
    /// <summary>Tant que c'est faux, le mail est seulement journalisé (pas d'envoi réel).</summary>
    public bool Actif { get; set; }
}

public sealed record PieceJointe(string Nom, string TypeMime, byte[] Contenu);

public interface IMailSender
{
    Task EnvoyerAsync(string destinataire, string objet, string corps, PieceJointe? pj, CancellationToken ct);
}

/// <summary>
/// Envoi par Microsoft Graph (POST /users/{boîte}/sendMail), avec une application Entra ID dotée de la
/// permission applicative Mail.Send. À restreindre à la seule boîte SAV par une « application access policy »
/// Exchange Online, sinon l'application pourrait écrire au nom de n'importe quelle boîte.
/// </summary>
public sealed class GraphMailSender(IOptions<MailOptions> opt, IHttpClientFactory http, ILogger<GraphMailSender> log) : IMailSender
{
    private readonly MailOptions _o = opt.Value;
    private TokenCredential? _cred;

    public async Task EnvoyerAsync(string destinataire, string objet, string corps, PieceJointe? pj, CancellationToken ct)
    {
        if (!_o.Actif)
        {
            log.LogWarning("Envoi de mail désactivé (Mail:Actif=false) : « {Objet} » pour {Destinataire} non envoyé.", objet, destinataire);
            throw new InvalidOperationException("L'envoi de mail n'est pas activé sur ce serveur (Mail:Actif).");
        }

        _cred ??= new ClientSecretCredential(_o.TenantId, _o.ClientId, _o.ClientSecret);
        var jeton = await _cred.GetTokenAsync(new TokenRequestContext(["https://graph.microsoft.com/.default"]), ct);

        var message = new Dictionary<string, object?>
        {
            ["subject"] = objet,
            ["body"] = new { contentType = "Text", content = corps },
            ["toRecipients"] = new[] { new { emailAddress = new { address = destinataire } } },
        };
        if (pj is not null)
            message["attachments"] = new[]
            {
                new Dictionary<string, object>
                {
                    ["@odata.type"] = "#microsoft.graph.fileAttachment",
                    ["name"] = pj.Nom, ["contentType"] = pj.TypeMime, ["contentBytes"] = Convert.ToBase64String(pj.Contenu)
                }
            };

        var c = http.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jeton.Token);
        var r = await c.PostAsJsonAsync(
            $"https://graph.microsoft.com/v1.0/users/{Uri.EscapeDataString(_o.Expediteur)}/sendMail",
            new { message, saveToSentItems = true }, ct);
        if (!r.IsSuccessStatusCode)
        {
            var detail = await r.Content.ReadAsStringAsync(ct);
            log.LogError("Graph sendMail {Statut} : {Detail}", (int)r.StatusCode, detail);
            throw new InvalidOperationException($"Le mail n'a pas pu être envoyé (Graph {(int)r.StatusCode}).");
        }
    }
}
