using Microsoft.Extensions.Options;

namespace Comete.Gmao.Api.Sla;

/// <summary>Horaires d'ouverture servant au décompte des SLA en heures ouvrées (§8).</summary>
public sealed class SlaOptions
{
    public string Fuseau { get; set; } = "Europe/Paris";
    public int HeureDebut { get; set; } = 8;   // à confirmer par COMETE-J.PARIS
    public int HeureFin { get; set; } = 18;    // à confirmer par COMETE-J.PARIS
    public DayOfWeek[] Jours { get; set; } =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];
    public DateOnly[] JoursFeries { get; set; } = [];
}

public sealed class SlaCalculator(IOptions<SlaOptions> options)
{
    private readonly SlaOptions _o = options.Value;

    /// <summary>Échéance = début + délai, en heures calendaires ou ouvrées.</summary>
    public DateTimeOffset Echeance(DateTimeOffset debut, decimal heures, bool ouvrees)
    {
        if (heures < 0) throw new ArgumentException("Délai SLA négatif.");
        if (!ouvrees) return debut.AddMinutes((double)(heures * 60));
        if (_o.Jours.Length == 0 || _o.HeureFin <= _o.HeureDebut)
            throw new InvalidOperationException("Horaires d'ouverture SLA mal paramétrés.");

        var tz = TimeZoneInfo.FindSystemTimeZoneById(_o.Fuseau);
        var local = TimeZoneInfo.ConvertTime(debut, tz).DateTime;
        var reste = TimeSpan.FromMinutes((double)(heures * 60));

        while (true)
        {
            var jour = local.Date;
            var ouverture = jour.AddHours(_o.HeureDebut);
            var fermeture = jour.AddHours(_o.HeureFin);

            if (!EstOuvre(jour) || local >= fermeture)
            {
                local = jour.AddDays(1).AddHours(_o.HeureDebut);
                continue;
            }
            if (local < ouverture) local = ouverture;

            var disponible = fermeture - local;
            if (reste <= disponible)
            {
                var fin = local + reste;
                return new DateTimeOffset(fin, tz.GetUtcOffset(fin));
            }
            reste -= disponible;
            local = jour.AddDays(1).AddHours(_o.HeureDebut);
        }
    }

    private bool EstOuvre(DateTime jour) =>
        _o.Jours.Contains(jour.DayOfWeek) && !_o.JoursFeries.Contains(DateOnly.FromDateTime(jour));
}
