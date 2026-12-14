namespace Comete.Gmao.Api.Features.Interventions;

public sealed record InterventionCreation(long TicketId, DateTime DebutPrevu, DateTime FinPrevue, List<long> TechnicienIds);
public sealed record Demarrage(DateTime? ActionLe);
public sealed record Pointage(decimal HeuresNormales, decimal HeuresMajorees, decimal TempsTrajetH, decimal KmParcourus, decimal FraisAnnexes, DateTime? ActionLe);
/// <summary>Clôture terrain. SignatureImage = PNG en base64 (sans préfixe data:).</summary>
public sealed record Cloture(string CompteRendu, string SignatureNom, string? SignatureImage, DateTime? ActionLe, bool SaisiHorsLigne);

public sealed class Technicien
{
    public long Id { get; init; }
    public string Nom { get; init; } = "";
}

public sealed class InterventionResume
{
    public long Id { get; init; }
    public string Numero { get; init; } = "";
    public string Statut { get; init; } = "";
    public long TicketId { get; init; }
    public string TicketNumero { get; init; } = "";
    public string Priorite { get; init; } = "";
    public string Client { get; init; } = "";
    public string Site { get; init; } = "";
    public string? AdresseSite { get; init; }
    public string? Equipement { get; init; }
    public string Description { get; init; } = "";
    public DateTime DebutPrevu { get; init; }
    public DateTime FinPrevue { get; init; }
    public DateTime? DebutReel { get; init; }
    public DateTime? FinReelle { get; init; }
    public string Techniciens { get; init; } = "";
    public string? Couverture { get; init; }
}

public sealed class InterventionDetail
{
    public InterventionResume Resume { get; set; } = new();
    public string? CompteRendu { get; set; }
    public string? SignatureNom { get; set; }
    public DateTime? SigneLe { get; set; }
    public List<PointageLigne> Pointages { get; set; } = [];
    public List<PhotoLigne> Photos { get; set; } = [];
}

public sealed class PointageLigne
{
    public long TechnicienId { get; init; }
    public string Technicien { get; init; } = "";
    public decimal HeuresNormales { get; init; }
    public decimal HeuresMajorees { get; init; }
    public decimal TempsTrajetH { get; init; }
    public decimal KmParcourus { get; init; }
    public decimal FraisAnnexes { get; init; }
}

public sealed class PhotoLigne
{
    public long Id { get; init; }
    public string NomFichier { get; init; } = "";
    public DateTime? PrisLe { get; init; }
}
