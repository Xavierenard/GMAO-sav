using Comete.Gmao.Api.Audit;
using Comete.Gmao.Api.Auth;
using Comete.Gmao.Api.Notifications;
using Comete.Gmao.Api.Sla;
using Dapper;
using Npgsql;

namespace Comete.Gmao.Api.Features.Tickets;

/// <summary>Création, qualification et consultation des tickets SAV (§7 à §9).</summary>
public sealed class TicketService(
    NpgsqlDataSource db,
    CurrentUser user,
    AuditService audit,
    SlaCalculator sla,
    INotifier notifier)
{
    private static readonly string[] PrioritesValides = ["P1", "P2", "P3", "P4"];

    private const string SelectDetail = """
        select t.id, t.numero, t.priorite::text as priorite, t.statut::text as statut, t.description,
               t.client_id, c.raison_sociale as client, t.site_id, s.nom as site,
               t.equipement_id, e.designation as equipement, e.numero_serie, e.date_fin_garantie,
               t.couverture::text as couverture, cm.numero as contrat,
               t.type_panne_id, tp.libelle as type_panne, t.symptomes, t.diagnostic_presume,
               t.cause_probable, t.pieces_probables,
               t.echeance_prise_en_charge, t.echeance_resolution, t.pris_en_charge_le,
               u.prenom || ' ' || u.nom as cree_par, t.created_at
        from ticket t
        join client c on c.id = t.client_id
        join site s on s.id = t.site_id
        join utilisateur u on u.id = t.created_by
        left join equipement e on e.id = t.equipement_id
        left join contrat_maintenance cm on cm.id = t.contrat_id
        left join type_panne tp on tp.id = t.type_panne_id
        """;

    public async Task<TicketDetail> CreerAsync(TicketCreation d, CancellationToken ct)
    {
        if (!PrioritesValides.Contains(d.Priorite)) throw new ArgumentException("Priorité attendue : P1 à P4.");
        if (string.IsNullOrWhiteSpace(d.Description)) throw new ArgumentException("La description est obligatoire.");

        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);

        // Cohérence client / site / équipement
        var siteOk = await cn.ExecuteScalarAsync<bool>(new CommandDefinition(
            "select exists(select 1 from site where id = @SiteId and client_id = @ClientId)", d, tx, cancellationToken: ct));
        if (!siteOk) throw new ArgumentException("Ce site n'appartient pas à ce client.");
        if (d.EquipementId is not null)
        {
            var eqOk = await cn.ExecuteScalarAsync<bool>(new CommandDefinition(
                "select exists(select 1 from equipement where id = @EquipementId and site_id = @SiteId)", d, tx, cancellationToken: ct));
            if (!eqOk) throw new ArgumentException("Cet équipement n'est pas installé sur ce site.");
        }

        // Contrôle garantie / contrat (§6), figé sur le ticket
        string? couverture = null;
        long? contratId = null;
        if (d.EquipementId is not null)
        {
            var cov = await cn.QuerySingleAsync<(string Resultat, long? Contrat)>(new CommandDefinition(
                "select resultat::text, contrat from couverture_equipement(@EquipementId, current_date)", d, tx, cancellationToken: ct));
            couverture = cov.Resultat;
            contratId = cov.Contrat;
        }

        // Délais SLA : ceux du contrat priment, sinon les délais standards en vigueur (§8)
        var delais = await cn.QuerySingleOrDefaultAsync<(decimal? PriseEnCharge, decimal? Resolution, bool Ouvrees)>(
            new CommandDefinition("""
                select delai_prise_en_charge_h, delai_resolution_h, heures_ouvrees
                from sla_priorite
                where priorite = @Priorite::priorite_ticket
                  and valide_du <= current_date and (valide_au is null or valide_au >= current_date)
                order by valide_du desc limit 1
                """, d, tx, cancellationToken: ct));
        if (contratId is not null)
        {
            var c = await cn.QuerySingleAsync<(decimal? PriseEnCharge, decimal? Resolution)>(new CommandDefinition(
                "select sla_prise_en_charge_h, sla_resolution_h from contrat_maintenance where id = @contratId",
                new { contratId }, tx, cancellationToken: ct));
            delais = (c.PriseEnCharge ?? delais.PriseEnCharge, c.Resolution ?? delais.Resolution, delais.Ouvrees);
        }

        var maintenant = DateTimeOffset.UtcNow;
        // Npgsql n'écrit en timestamptz que des dates UTC
        DateTimeOffset? echeancePec = delais.PriseEnCharge is decimal p ? sla.Echeance(maintenant, p, delais.Ouvrees).ToUniversalTime() : null;
        DateTimeOffset? echeanceRes = delais.Resolution is decimal r ? sla.Echeance(maintenant, r, delais.Ouvrees).ToUniversalTime() : null;

        var numero = await cn.ExecuteScalarAsync<string>(new CommandDefinition(
            "select prochain_numero('SAV', @annee)", new { annee = maintenant.Year }, tx, cancellationToken: ct));

        var id = await cn.ExecuteScalarAsync<long>(new CommandDefinition("""
            insert into ticket (numero, client_id, site_id, equipement_id, contact_id, description, priorite,
                                couverture, contrat_id, echeance_prise_en_charge, echeance_resolution,
                                responsable_id, created_at, created_by)
            values (@numero, @ClientId, @SiteId, @EquipementId, @ContactId, @Description, @Priorite::priorite_ticket,
                    @couverture::couverture, @contratId, @echeancePec, @echeanceRes,
                    null, @maintenant, @uid)
            returning id
            """,
            new
            {
                numero, d.ClientId, d.SiteId, d.EquipementId, d.ContactId, d.Description, d.Priorite,
                couverture, contratId, echeancePec, echeanceRes, maintenant, uid
            }, tx, cancellationToken: ct));

        await audit.EcrireAsync(cn, tx, uid, "CREATION", "ticket", id, null,
            new { numero, d.ClientId, d.SiteId, d.EquipementId, d.Priorite, couverture, contratId }, ct);

        await tx.CommitAsync(ct);

        var detail = await LireAsync(id, ct);
        await notifier.TicketCreeAsync(detail.Numero, detail.Priorite, detail.Client, ct);
        return detail;
    }

    public async Task<TicketDetail> QualifierAsync(long id, TicketQualification q, CancellationToken ct)
    {
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);

        var avant = await cn.QueryFirstOrDefaultAsync<(string? Statut, string? Couverture)>(new CommandDefinition(
            "select statut::text, couverture::text from ticket where id = @id for update", new { id }, tx, cancellationToken: ct));
        if (avant.Statut is null) throw new KeyNotFoundException($"Ticket {id} introuvable.");

        if (avant.Statut is not ("NOUVEAU" or "QUALIFIE"))
            throw new InvalidOperationException($"Un ticket au statut {avant.Statut} ne peut plus être qualifié.");

        // Hors garantie : un devis est obligatoire avant toute intervention (§7)
        var nouveauStatut = avant.Couverture == "HORS_GARANTIE" ? "ATTENTE_DEVIS" : "QUALIFIE";

        await cn.ExecuteAsync(new CommandDefinition("""
            update ticket set
                type_panne_id = @TypePanneId, symptomes = @Symptomes, diagnostic_presume = @DiagnosticPresume,
                cause_probable = @CauseProbable, pieces_probables = @PiecesProbables,
                statut = @nouveauStatut::statut_ticket,
                pris_en_charge_le = coalesce(pris_en_charge_le, now()),
                responsable_id = coalesce(responsable_id, @uid),
                updated_at = now(), updated_by = @uid
            where id = @id
            """,
            new { id, uid, nouveauStatut, q.TypePanneId, q.Symptomes, q.DiagnosticPresume, q.CauseProbable, q.PiecesProbables },
            tx, cancellationToken: ct));

        await audit.EcrireAsync(cn, tx, uid, "MODIFICATION", "ticket", id,
            new { statut = avant.Statut }, new { statut = nouveauStatut, qualification = q }, ct);

        await tx.CommitAsync(ct);
        return await LireAsync(id, ct);
    }

    public async Task<TicketDetail> LireAsync(long id, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        return await cn.QuerySingleOrDefaultAsync<TicketDetail>(new CommandDefinition(
                   SelectDetail + " where t.id = @id", new { id }, cancellationToken: ct))
               ?? throw new KeyNotFoundException($"Ticket {id} introuvable.");
    }

    public async Task<IReadOnlyList<TicketResume>> ListerAsync(string? statut, string? priorite, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        var lignes = await cn.QueryAsync<TicketResume>(new CommandDefinition("""
            select t.id, t.numero, t.priorite::text as priorite, t.statut::text as statut,
                   c.raison_sociale as client, s.nom as site, e.designation as equipement,
                   t.couverture::text as couverture, t.created_at, t.echeance_resolution
            from ticket t
            join client c on c.id = t.client_id
            join site s on s.id = t.site_id
            left join equipement e on e.id = t.equipement_id
            where (@statut::text is null or t.statut::text = @statut)
              and (@priorite::text is null or t.priorite::text = @priorite)
            order by t.priorite, t.created_at desc
            limit 200
            """, new { statut, priorite }, cancellationToken: ct));
        return lignes.AsList();
    }

    public async Task<IReadOnlyList<HistoriqueLigne>> HistoriqueAsync(long id, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        var lignes = await cn.QueryAsync<HistoriqueLigne>(new CommandDefinition("""
            select a.horodatage, u.prenom || ' ' || u.nom as utilisateur, a.action::text as action,
                   a.nouvelle_valeur::text as nouvelle_valeur
            from journal_audit a
            left join utilisateur u on u.id = a.utilisateur_id
            where a.table_cible = 'ticket' and a.enregistrement_id = @id
            order by a.horodatage desc
            """, new { id }, cancellationToken: ct));
        return lignes.AsList();
    }
}
