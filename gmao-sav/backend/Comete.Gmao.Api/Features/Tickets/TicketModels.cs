namespace Comete.Gmao.Api.Features.Tickets;

public sealed record TicketCreation(
    long ClientId,
    long SiteId,
    long? EquipementId,
    long? ContactId,
    string Description,
    string Priorite);

public sealed record TicketQualification(
    long TypePanneId,
    string? Symptomes,
    string? DiagnosticPresume,
    string? CauseProbable,
    string? PiecesProbables);

public sealed class TicketResume
{
    public long Id { get; init; }
    public string Numero { get; init; } = "";
    public string Priorite { get; init; } = "";
    public string Statut { get; init; } = "";
    public string Client { get; init; } = "";
    public string Site { get; init; } = "";
    public string? Equipement { get; init; }
    public string? Couverture { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? EcheanceResolution { get; init; }
}

public sealed class TicketDetail
{
    public long Id { get; init; }
    public string Numero { get; init; } = "";
    public string Priorite { get; init; } = "";
    public string Statut { get; init; } = "";
    public string Description { get; init; } = "";
    public long ClientId { get; init; }
    public string Client { get; init; } = "";
    public long SiteId { get; init; }
    public string Site { get; init; } = "";
    public long? EquipementId { get; init; }
    public string? Equipement { get; init; }
    public string? NumeroSerie { get; init; }
    public DateTime? DateFinGarantie { get; init; }
    public string? Couverture { get; init; }
    public string? Contrat { get; init; }
    public long? TypePanneId { get; init; }
    public string? TypePanne { get; init; }
    public string? Symptomes { get; init; }
    public string? DiagnosticPresume { get; init; }
    public string? CauseProbable { get; init; }
    public string? PiecesProbables { get; init; }
    public DateTime? EcheancePriseEnCharge { get; init; }
    public DateTime? EcheanceResolution { get; init; }
    public DateTime? PrisEnChargeLe { get; init; }
    public string CreePar { get; init; } = "";
    public DateTime CreatedAt { get; init; }
}

public sealed class HistoriqueLigne
{
    public DateTime Horodatage { get; init; }
    public string? Utilisateur { get; init; }
    public string Action { get; init; } = "";
    public string? NouvelleValeur { get; init; }
}
