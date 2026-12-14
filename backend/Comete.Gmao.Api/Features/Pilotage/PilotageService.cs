using Dapper;
using Npgsql;

namespace Comete.Gmao.Api.Features.Pilotage;

public sealed class Compte { public string Libelle { get; init; } = ""; public int Nombre { get; init; } }
public sealed class PointMensuel { public string Mois { get; init; } = ""; public int Crees { get; init; } public int Resolus { get; init; } }
public sealed class ClientTickets { public string Client { get; init; } = ""; public int Nombre { get; init; } }

public sealed class Indicateurs
{
    public DateTime Du { get; set; }
    public DateTime Au { get; set; }
    // Tickets
    public int TicketsOuverts { get; set; }
    public int TicketsEnRetard { get; set; }
    public int TicketsCrees { get; set; }
    public int TicketsResolus { get; set; }
    public List<Compte> OuvertsParStatut { get; set; } = [];
    public List<Compte> OuvertsParPriorite { get; set; } = [];
    // SLA (sur les tickets résolus dans la période, ayant une échéance définie)
    public int SlaPriseEnChargeMesures { get; set; }
    public decimal? SlaPriseEnChargePct { get; set; }
    public int SlaResolutionMesures { get; set; }
    public decimal? SlaResolutionPct { get; set; }
    public decimal? DelaiMoyenResolutionH { get; set; }
    // Devis
    public int DevisEnAttente { get; set; }
    public int DevisAcceptes { get; set; }
    public int DevisRefuses { get; set; }
    public decimal? TauxAcceptationPct { get; set; }
    public decimal CaDevisAccepteHt { get; set; }
    // Interventions
    public int InterventionsSemaine { get; set; }
    public int InterventionsEnCours { get; set; }
    // Évolution et répartition
    public List<PointMensuel> Mensuel { get; set; } = [];
    public List<ClientTickets> TopClients { get; set; } = [];
    /// <summary>Renseignée seulement pour les profils autorisés à voir les marges.</summary>
    public MargePrevisionnelle? Marge { get; set; }
}

public sealed class MargePrevisionnelle
{
    public decimal CaHt { get; init; }
    public decimal DebourseHt { get; init; }
    public decimal MargeBrute { get; init; }
    public decimal? TauxMargePct { get; init; }
    public int DevisSansDebourse { get; init; }
}

/// <summary>Indicateurs de pilotage (§21) : visibles de tous les profils. Les marges ne sont ajoutées que pour les profils autorisés.</summary>
public sealed class PilotageService(NpgsqlDataSource db)
{
    private const string Ouvert = "t.statut not in ('TERMINE','FACTURE','CLOTURE','CLOTURE_SANS_INTERVENTION')";

    public async Task<Indicateurs> CalculerAsync(DateTime du, DateTime au, bool avecMarge, CancellationToken ct)
    {
        if (au <= du) throw new ArgumentException("La période est invalide.");
        var p = new { du = du.ToUniversalTime(), au = au.ToUniversalTime() };
        await using var cn = await db.OpenConnectionAsync(ct);
        var i = new Indicateurs { Du = p.du, Au = p.au };

        i.OuvertsParStatut = (await cn.QueryAsync<Compte>(new CommandDefinition(
            $"select t.statut::text as libelle, count(*)::int as nombre from ticket t where {Ouvert} group by t.statut order by min(t.id)", cancellationToken: ct))).AsList();
        i.OuvertsParPriorite = (await cn.QueryAsync<Compte>(new CommandDefinition(
            $"select t.priorite::text as libelle, count(*)::int as nombre from ticket t where {Ouvert} group by t.priorite order by t.priorite", cancellationToken: ct))).AsList();
        i.TicketsOuverts = i.OuvertsParStatut.Sum(x => x.Nombre);

        i.TicketsEnRetard = await cn.ExecuteScalarAsync<int>(new CommandDefinition($"""
            select count(*)::int from ticket t
            where {Ouvert} and t.echeance_resolution is not null
              and t.echeance_resolution + make_interval(mins => t.suspension_sla_min) < now()
            """, cancellationToken: ct));

        var t = await cn.QuerySingleAsync<(int Crees, int Resolus, int PecMes, int PecOk, int ResMes, int ResOk, decimal? Delai)>(new CommandDefinition("""
            select
              (select count(*)::int from ticket where created_at >= @du and created_at < @au),
              (select count(*)::int from ticket where resolu_le >= @du and resolu_le < @au),
              count(*) filter (where v.prise_en_charge_ok is not null)::int,
              count(*) filter (where v.prise_en_charge_ok)::int,
              count(*) filter (where v.resolution_ok is not null)::int,
              count(*) filter (where v.resolution_ok)::int,
              round(avg(v.duree_resolution_h)::numeric, 1)
            from ticket t join v_sla_ticket v on v.ticket_id = t.id
            where t.resolu_le >= @du and t.resolu_le < @au
            """, p, cancellationToken: ct));
        i.TicketsCrees = t.Crees; i.TicketsResolus = t.Resolus;
        i.SlaPriseEnChargeMesures = t.PecMes; i.SlaPriseEnChargePct = t.PecMes > 0 ? Math.Round(100m * t.PecOk / t.PecMes, 1) : null;
        i.SlaResolutionMesures = t.ResMes; i.SlaResolutionPct = t.ResMes > 0 ? Math.Round(100m * t.ResOk / t.ResMes, 1) : null;
        i.DelaiMoyenResolutionH = t.Delai;

        var d = await cn.QuerySingleAsync<(int Attente, int Acc, int Ref, decimal Ca)>(new CommandDefinition("""
            select
              (select count(*)::int from devis where statut = 'ENVOYE'),
              count(*) filter (where statut = 'ACCEPTE' or (statut = 'FACTURE'))::int,
              count(*) filter (where statut = 'REFUSE')::int,
              coalesce(sum(total_ht) filter (where statut in ('ACCEPTE','FACTURE')), 0)
            from devis where decision_le >= @du and decision_le < @au
            """, p, cancellationToken: ct));
        i.DevisEnAttente = d.Attente; i.DevisAcceptes = d.Acc; i.DevisRefuses = d.Ref; i.CaDevisAccepteHt = d.Ca;
        i.TauxAcceptationPct = d.Acc + d.Ref > 0 ? Math.Round(100m * d.Acc / (d.Acc + d.Ref), 1) : null;

        var semaine = DateTime.UtcNow.Date.AddDays(-(((int)DateTime.UtcNow.DayOfWeek + 6) % 7));
        var s = await cn.QuerySingleAsync<(int Sem, int Cours)>(new CommandDefinition("""
            select count(*) filter (where statut in ('PLANIFIEE','EN_COURS') and debut_prevu >= @debut and debut_prevu < @debut + interval '7 days')::int,
                   count(*) filter (where statut = 'EN_COURS')::int
            from intervention
            """, new { debut = semaine }, cancellationToken: ct));
        i.InterventionsSemaine = s.Sem; i.InterventionsEnCours = s.Cours;

        i.Mensuel = (await cn.QueryAsync<PointMensuel>(new CommandDefinition("""
            select to_char(m, 'YYYY-MM') as mois,
                   (select count(*)::int from ticket where date_trunc('month', created_at) = m) as crees,
                   (select count(*)::int from ticket where date_trunc('month', resolu_le) = m) as resolus
            from generate_series(date_trunc('month', now()) - interval '5 months', date_trunc('month', now()), interval '1 month') m
            order by m
            """, cancellationToken: ct))).AsList();

        i.TopClients = (await cn.QueryAsync<ClientTickets>(new CommandDefinition("""
            select c.raison_sociale as client, count(*)::int as nombre
            from ticket t join client c on c.id = t.client_id
            where t.created_at >= @du and t.created_at < @au
            group by c.raison_sociale order by count(*) desc, c.raison_sociale limit 5
            """, p, cancellationToken: ct))).AsList();

        if (avecMarge)
            i.Marge = await cn.QuerySingleAsync<MargePrevisionnelle>(new CommandDefinition("""
                with acc as (
                  select d.id, d.total_ht,
                         coalesce((select sum(montant) from debourse x where x.devis_id = d.id and x.type = 'PREVISIONNEL'), 0) as debourse,
                         exists (select 1 from debourse x where x.devis_id = d.id and x.type = 'PREVISIONNEL') as a_debourse
                  from devis d where d.statut in ('ACCEPTE','FACTURE') and d.decision_le >= @du and d.decision_le < @au)
                select coalesce(sum(total_ht) filter (where a_debourse), 0) as ca_ht,
                       coalesce(sum(debourse), 0) as debourse_ht,
                       coalesce(sum(total_ht) filter (where a_debourse), 0) - coalesce(sum(debourse), 0) as marge_brute,
                       case when sum(total_ht) filter (where a_debourse) > 0
                            then round((sum(total_ht) filter (where a_debourse) - sum(debourse)) / (sum(total_ht) filter (where a_debourse)) * 100, 1) end as taux_marge_pct,
                       count(*) filter (where not a_debourse)::int as devis_sans_debourse
                from acc
                """, p, cancellationToken: ct));
        return i;
    }
}
