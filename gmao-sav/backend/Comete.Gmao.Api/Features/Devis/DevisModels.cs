namespace Comete.Gmao.Api.Features.Devis;

public sealed record LigneSaisie(string Nature, string Designation, decimal Quantite, string? Unite,
    decimal PrixUnitaireHt, decimal? RemisePct, decimal? TauxTva);

public sealed record DevisCreation(long TicketId, string Type, int? ValiditeJours, string? Conditions);
public sealed record DevisLignes(List<LigneSaisie> Lignes);
public sealed record DevisDecision(bool Accepte, string? MotifRefus);

public sealed class DevisResume
{
    public long Id { get; init; }
    public string Numero { get; init; } = "";
    public string Type { get; init; } = "";
    public string Statut { get; init; } = "";
    public string Client { get; init; } = "";
    public string? TicketNumero { get; init; }
    public DateTime DateDevis { get; init; }
    public decimal TotalHt { get; init; }
    public decimal TotalTtc { get; init; }
}

public sealed class LigneDevis
{
    public int Ordre { get; init; }
    public string Nature { get; init; } = "";
    public string Designation { get; init; } = "";
    public decimal Quantite { get; init; }
    public string Unite { get; init; } = "U";
    public decimal PrixUnitaireHt { get; init; }
    public decimal RemisePct { get; init; }
    public decimal TauxTva { get; init; }
    public decimal MontantHt { get; init; }
}

public sealed class DevisDetail
{
    public long Id { get; init; }
    public string Numero { get; init; } = "";
    public string Type { get; init; } = "";
    public string Statut { get; init; } = "";
    public long ClientId { get; init; }
    public string Client { get; init; } = "";
    public string? AdresseClient { get; init; }
    public string? EmailClient { get; init; }
    public string? Site { get; init; }
    public long? TicketId { get; init; }
    public string? TicketNumero { get; init; }
    public DateTime DateDevis { get; init; }
    public int ValiditeJours { get; init; }
    public DateTime? EnvoyeLe { get; init; }
    public DateTime? DecisionLe { get; init; }
    public string? MotifRefus { get; init; }
    public decimal TotalHt { get; init; }
    public decimal TotalTva { get; init; }
    public decimal TotalTtc { get; init; }
    public string? Conditions { get; init; }
    public string CreePar { get; init; } = "";
    public List<LigneDevis> Lignes { get; set; } = [];
}

public sealed record DevisEnvoi(string? Destinataire, string? Message);

public sealed record DebourseSaisie(string Poste, string Libelle, decimal Quantite, decimal CoutUnitaire, string? Fournisseur);

public sealed class DebourseLigne
{
    public string Poste { get; init; } = "";
    public string Libelle { get; init; } = "";
    public decimal Quantite { get; init; }
    public decimal CoutUnitaire { get; init; }
    public decimal Montant { get; init; }
    public string? Fournisseur { get; init; }
}

/// <summary>Marge prévisionnelle du devis : CA HT − déboursés prévisionnels. Jamais reprise dans le PDF client.</summary>
public sealed class MargeDevis
{
    public decimal CaHt { get; set; }
    public decimal Debourse { get; set; }
    public decimal MargeBrute { get; set; }
    public decimal? TauxMargePct { get; set; }
    public List<DebourseLigne> Lignes { get; set; } = [];
}
