namespace Comete.Gmao.Api.Notifications;

/// <summary>
/// Notifications mail (Outlook) et Teams (§19).
/// LogNotifier se contente de journaliser : à remplacer par un envoi via
/// Microsoft Graph (mail) et un webhook / Graph (Teams) au lot 2.
/// </summary>
public interface INotifier
{
    Task TicketCreeAsync(string numero, string priorite, string client, CancellationToken ct);
}

public sealed class LogNotifier(ILogger<LogNotifier> logger) : INotifier
{
    public Task TicketCreeAsync(string numero, string priorite, string client, CancellationToken ct)
    {
        logger.LogInformation("Mail : nouveau ticket {Numero} ({Priorite}) pour {Client}", numero, priorite, client);
        if (priorite == "P1")
            logger.LogWarning("Teams : ticket P1 {Numero} pour {Client}", numero, client);
        return Task.CompletedTask;
    }
}
