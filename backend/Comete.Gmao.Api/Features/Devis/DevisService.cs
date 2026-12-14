using Comete.Gmao.Api.Data;
using Comete.Gmao.Api.Audit;
using Comete.Gmao.Api.Auth;
using Dapper;
using Npgsql;

namespace Comete.Gmao.Api.Features.Devis;

/// <summary>Devis SAV (§9-10) : brouillon → envoyé → accepté / refusé. Seul un brouillon est modifiable.</summary>
public sealed class DevisService(NpgsqlDataSource db, CurrentUser user, AuditService audit)
{
    private static readonly string[] Natures = ["MAIN_OEUVRE", "DEPLACEMENT", "SOUS_TRAITANCE", "FOURNITURE", "PIECE", "KIT", "ACCESSOIRE", "FORFAIT_CONTRAT"];

    private const string SelectDetail = """
        select d.id, d.numero, d.type::text as type, d.statut::text as statut, d.client_id, c.raison_sociale as client,
               concat_ws(E'\n', c.adresse, concat_ws(' ', c.code_postal, c.ville)) as adresse_client, c.email as email_client,
               s.nom as site, d.ticket_id, t.numero as ticket_numero, d.date_devis, d.validite_jours,
               d.envoye_le, d.decision_le, d.motif_refus, d.total_ht, d.total_tva, d.total_ttc, d.conditions,
               u.prenom || ' ' || u.nom as cree_par
        from devis d
        join client c on c.id = d.client_id
        left join site s on s.id = d.site_id
        left join ticket t on t.id = d.ticket_id
        join utilisateur u on u.id = d.created_by
        """;

    public async Task<DevisDetail> CreerAsync(DevisCreation d, CancellationToken ct)
    {
        if (d.Type is not ("INTERVENTION" or "PIECES")) throw new ArgumentException("Type attendu : INTERVENTION ou PIECES.");
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);

        var t = await cn.PremiereAsync<(long ClientId, long SiteId)>(new CommandDefinition(
            "select client_id, site_id from ticket where id = @TicketId", d, tx, cancellationToken: ct))
            ?? throw new KeyNotFoundException("Ticket introuvable.");

        var annee = DateTime.UtcNow.Year;
        var numero = await cn.ExecuteScalarAsync<string>(new CommandDefinition(
            "select prochain_numero('DEV', @annee)", new { annee }, tx, cancellationToken: ct));
        var id = await cn.ExecuteScalarAsync<long>(new CommandDefinition("""
            insert into devis (numero, type, client_id, site_id, ticket_id, validite_jours, conditions, created_by)
            values (@numero, @Type::type_devis, @ClientId, @SiteId, @TicketId, coalesce(@ValiditeJours, 30), @Conditions, @uid)
            returning id
            """, new { numero, d.Type, t.ClientId, t.SiteId, d.TicketId, d.ValiditeJours, d.Conditions, uid },
            tx, cancellationToken: ct));
        await audit.EcrireAsync(cn, tx, uid, "CREATION", "devis", id, null, new { numero, d.Type, d.TicketId }, ct);
        await tx.CommitAsync(ct);
        return await LireAsync(id, ct);
    }

    public async Task<DevisDetail> RemplacerLignesAsync(long id, DevisLignes l, CancellationToken ct)
    {
        foreach (var x in l.Lignes)
        {
            if (!Natures.Contains(x.Nature)) throw new ArgumentException($"Nature de ligne inconnue : {x.Nature}.");
            if (string.IsNullOrWhiteSpace(x.Designation)) throw new ArgumentException("Désignation obligatoire.");
            if (x.Quantite <= 0) throw new ArgumentException("La quantité doit être positive.");
            if (x.RemisePct is < 0 or > 100) throw new ArgumentException("Remise entre 0 et 100 %.");
        }
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);
        await VerrouillerBrouillonAsync(cn, tx, id, ct);

        await cn.ExecuteAsync(new CommandDefinition("delete from ligne_devis where devis_id = @id", new { id }, tx, cancellationToken: ct));
        var ordre = 0;
        foreach (var x in l.Lignes)
            await cn.ExecuteAsync(new CommandDefinition("""
                insert into ligne_devis (devis_id, ordre, nature, designation, quantite, unite, prix_unitaire_ht, remise_pct, taux_tva)
                values (@id, @ordre, @Nature::nature_ligne, @Designation, @Quantite, coalesce(@Unite,'U'), @PrixUnitaireHt,
                        coalesce(@RemisePct,0), coalesce(@TauxTva,20))
                """, new { id, ordre = ++ordre, x.Nature, x.Designation, x.Quantite, x.Unite, x.PrixUnitaireHt, x.RemisePct, x.TauxTva },
                tx, cancellationToken: ct));

        await cn.ExecuteAsync(new CommandDefinition("""
            update devis d set
              total_ht  = coalesce(s.ht, 0),
              total_tva = coalesce(s.tva, 0),
              total_ttc = coalesce(s.ht, 0) + coalesce(s.tva, 0),
              updated_at = now(), updated_by = @uid
            from (select sum(montant_ht) ht, sum(round(montant_ht * taux_tva / 100, 2)) tva
                  from ligne_devis where devis_id = @id) s
            where d.id = @id
            """, new { id, uid }, tx, cancellationToken: ct));
        await audit.EcrireAsync(cn, tx, uid, "MODIFICATION", "devis", id, null, new { lignes = l.Lignes.Count }, ct);
        await tx.CommitAsync(ct);
        return await LireAsync(id, ct);
    }

    /// <summary>Contrôle avant envoi : brouillon et au moins une ligne. Ne modifie rien.</summary>
    public async Task<DevisDetail> VerifierEnvoyableAsync(long id, CancellationToken ct)
    {
        var d = await LireAsync(id, ct);
        if (d.Statut != "BROUILLON") throw new InvalidOperationException("Ce devis est déjà envoyé.");
        if (d.Lignes.Count == 0) throw new InvalidOperationException("Un devis sans ligne ne peut pas être envoyé.");
        return d;
    }

    /// <summary>Trace l'envoi du mail (table notification), réussi ou en erreur.</summary>
    public async Task TracerMailAsync(long devisId, string destinataire, string? erreur, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        await cn.ExecuteAsync(new CommandDefinition("""
            insert into notification (canal, evenement, destinataire, objet_table, objet_id, envoyee_le, erreur)
            values ('MAIL', 'DEVIS_ENVOYE', @destinataire, 'devis', @devisId, case when @erreur::text is null then now() end, @erreur)
            """, new { devisId, destinataire, erreur }, cancellationToken: ct));
    }

    /// <summary>Envoi au client : le devis est figé. Le ticket passe en attente de validation.</summary>
    public async Task<DevisDetail> MarquerEnvoyeAsync(long id, CancellationToken ct)
    {
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);
        await VerrouillerBrouillonAsync(cn, tx, id, ct);
        var nb = await cn.ExecuteScalarAsync<int>(new CommandDefinition(
            "select count(*) from ligne_devis where devis_id = @id", new { id }, tx, cancellationToken: ct));
        if (nb == 0) throw new InvalidOperationException("Un devis sans ligne ne peut pas être envoyé.");

        await cn.ExecuteAsync(new CommandDefinition("""
            update devis set statut = 'ENVOYE', envoye_le = now(), updated_at = now(), updated_by = @uid where id = @id;
            update ticket set statut = 'ATTENTE_VALIDATION', updated_at = now(), updated_by = @uid
            where id = (select ticket_id from devis where id = @id) and statut in ('ATTENTE_DEVIS','QUALIFIE');
            """, new { id, uid }, tx, cancellationToken: ct));
        await audit.EcrireAsync(cn, tx, uid, "VALIDATION", "devis", id, new { statut = "BROUILLON" }, new { statut = "ENVOYE" }, ct);
        await tx.CommitAsync(ct);
        return await LireAsync(id, ct);
    }

    /// <summary>Réponse du client. Accepté : le ticket redevient planifiable. Refusé : motif obligatoire, ticket clos sans intervention.</summary>
    public async Task<DevisDetail> DecisionAsync(long id, DevisDecision dec, CancellationToken ct)
    {
        if (!dec.Accepte && string.IsNullOrWhiteSpace(dec.MotifRefus)) throw new ArgumentException("Le motif de refus est obligatoire.");
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);
        var statut = await cn.ExecuteScalarAsync<string?>(new CommandDefinition(
            "select statut::text from devis where id = @id for update", new { id }, tx, cancellationToken: ct))
            ?? throw new KeyNotFoundException("Devis introuvable.");
        if (statut != "ENVOYE") throw new InvalidOperationException("Seul un devis envoyé peut être accepté ou refusé.");

        var nouveau = dec.Accepte ? "ACCEPTE" : "REFUSE";
        var statutTicket = dec.Accepte ? "QUALIFIE" : "CLOTURE_SANS_INTERVENTION";
        await cn.ExecuteAsync(new CommandDefinition("""
            update devis set statut = @nouveau::statut_devis, decision_le = now(), motif_refus = @motif,
                             updated_at = now(), updated_by = @uid where id = @id;
            update ticket set statut = @statutTicket::statut_ticket, updated_at = now(), updated_by = @uid,
                -- le temps d'attente de la réponse du client ne compte pas dans le SLA (§8)
                suspension_sla_min = suspension_sla_min + coalesce((select floor(extract(epoch from now() - envoye_le) / 60)::int from devis where id = @id), 0)
            where id = (select ticket_id from devis where id = @id) and statut = 'ATTENTE_VALIDATION';
            """, new { id, uid, nouveau, statutTicket, motif = dec.Accepte ? null : dec.MotifRefus }, tx, cancellationToken: ct));
        await audit.EcrireAsync(cn, tx, uid, "VALIDATION", "devis", id, new { statut }, new { statut = nouveau, dec.MotifRefus }, ct);
        await tx.CommitAsync(ct);
        return await LireAsync(id, ct);
    }

    public async Task<DevisDetail> LireAsync(long id, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        var d = await cn.QuerySingleOrDefaultAsync<DevisDetail>(new CommandDefinition(
                    SelectDetail + " where d.id = @id", new { id }, cancellationToken: ct))
                ?? throw new KeyNotFoundException($"Devis {id} introuvable.");
        d.Lignes = (await cn.QueryAsync<LigneDevis>(new CommandDefinition("""
            select ordre, nature::text as nature, designation, quantite, unite, prix_unitaire_ht, remise_pct, taux_tva, montant_ht
            from ligne_devis where devis_id = @id order by ordre
            """, new { id }, cancellationToken: ct))).AsList();
        return d;
    }

    public async Task<IReadOnlyList<DevisResume>> ListerAsync(string? statut, long? ticketId, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        return (await cn.QueryAsync<DevisResume>(new CommandDefinition("""
            select d.id, d.numero, d.type::text as type, d.statut::text as statut, c.raison_sociale as client,
                   t.numero as ticket_numero, d.date_devis, d.total_ht, d.total_ttc
            from devis d join client c on c.id = d.client_id left join ticket t on t.id = d.ticket_id
            where (@statut::text is null or d.statut::text = @statut) and (@ticketId::bigint is null or d.ticket_id = @ticketId)
            order by d.created_at desc limit 200
            """, new { statut, ticketId }, cancellationToken: ct))).AsList();
    }

    private static async Task VerrouillerBrouillonAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long id, CancellationToken ct)
    {
        var statut = await cn.ExecuteScalarAsync<string?>(new CommandDefinition(
            "select statut::text from devis where id = @id for update", new { id }, tx, cancellationToken: ct))
            ?? throw new KeyNotFoundException("Devis introuvable.");
        if (statut != "BROUILLON") throw new InvalidOperationException("Ce devis est envoyé : il n'est plus modifiable.");
    }

    // ---- Déboursés prévisionnels et marge (§11-12) ----

    private static readonly string[] Postes = ["MAIN_OEUVRE", "DEPLACEMENT", "SOUS_TRAITANCE", "FOURNITURE", "PIECE", "KIT", "ACCESSOIRE"];

    public async Task<MargeDevis> RemplacerDeboursesAsync(long id, List<DebourseSaisie> l, CancellationToken ct)
    {
        foreach (var x in l)
        {
            if (!Postes.Contains(x.Poste)) throw new ArgumentException($"Poste inconnu : {x.Poste}.");
            if (string.IsNullOrWhiteSpace(x.Libelle)) throw new ArgumentException("Libellé obligatoire.");
            if (x.Quantite <= 0) throw new ArgumentException("La quantité doit être positive.");
            if (x.CoutUnitaire < 0) throw new ArgumentException("Le coût unitaire ne peut pas être négatif.");
        }
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);
        var statut = await cn.ExecuteScalarAsync<string?>(new CommandDefinition(
            "select statut::text from devis where id = @id for update", new { id }, tx, cancellationToken: ct))
            ?? throw new KeyNotFoundException("Devis introuvable.");
        if (statut == "FACTURE") throw new InvalidOperationException("Ce devis est facturé : ses déboursés sont figés.");

        await cn.ExecuteAsync(new CommandDefinition(
            "delete from debourse where devis_id = @id and type = 'PREVISIONNEL'", new { id }, tx, cancellationToken: ct));
        foreach (var x in l)
            await cn.ExecuteAsync(new CommandDefinition("""
                insert into debourse (type, devis_id, poste, libelle, quantite, cout_unitaire, fournisseur, created_by)
                values ('PREVISIONNEL', @id, @Poste::nature_ligne, @Libelle, @Quantite, @CoutUnitaire, @Fournisseur, @uid)
                """, new { id, x.Poste, x.Libelle, x.Quantite, x.CoutUnitaire, x.Fournisseur, uid }, tx, cancellationToken: ct));
        await audit.EcrireAsync(cn, tx, uid, "MODIFICATION", "devis", id, null, new { deboursesPrevisionnels = l.Count }, ct);
        await tx.CommitAsync(ct);
        return await MargeAsync(id, ct);
    }

    public async Task<MargeDevis> MargeAsync(long id, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        var ca = await cn.ExecuteScalarAsync<decimal?>(new CommandDefinition(
            "select total_ht from devis where id = @id", new { id }, cancellationToken: ct))
            ?? throw new KeyNotFoundException("Devis introuvable.");
        var lignes = (await cn.QueryAsync<DebourseLigne>(new CommandDefinition("""
            select poste::text as poste, libelle, quantite, cout_unitaire, montant, fournisseur
            from debourse where devis_id = @id and type = 'PREVISIONNEL' order by id
            """, new { id }, cancellationToken: ct))).AsList();
        var debourse = lignes.Sum(x => x.Montant);
        return new MargeDevis
        {
            CaHt = ca, Debourse = debourse, MargeBrute = ca - debourse,
            TauxMargePct = ca > 0 ? Math.Round((ca - debourse) / ca * 100, 1) : null,
            Lignes = lignes
        };
    }
}
