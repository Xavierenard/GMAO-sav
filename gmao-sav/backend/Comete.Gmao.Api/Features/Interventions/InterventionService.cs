using Comete.Gmao.Api.Audit;
using Comete.Gmao.Api.Auth;
using Comete.Gmao.Api.Stockage;
using Dapper;
using Npgsql;

namespace Comete.Gmao.Api.Features.Interventions;

/// <summary>Planning des techniciens et déroulé terrain (§14-16). Les actions terrain sont idempotentes :
/// une action rejouée après une coupure réseau (mode hors ligne) ne produit pas de doublon.</summary>
public sealed class InterventionService(NpgsqlDataSource db, CurrentUser user, AuditService audit, IFileStore fichiers)
{
    private const string SelectResume = """
        select i.id, i.numero, i.statut::text as statut, t.id as ticket_id, t.numero as ticket_numero,
               t.priorite::text as priorite, c.raison_sociale as client, s.nom as site,
               concat_ws(', ', s.adresse, concat_ws(' ', s.code_postal, s.ville)) as adresse_site,
               e.designation as equipement, t.description,
               i.debut_prevu, i.fin_prevue, i.debut_reel, i.fin_reelle,
               coalesce((select string_agg(u.prenom || ' ' || u.nom, ', ' order by u.nom)
                         from intervention_technicien it join utilisateur u on u.id = it.technicien_id
                         where it.intervention_id = i.id), '') as techniciens,
               t.couverture::text as couverture
        from intervention i
        join ticket t on t.id = i.ticket_id
        join client c on c.id = t.client_id
        join site s on s.id = t.site_id
        left join equipement e on e.id = t.equipement_id
        """;

    public async Task<IReadOnlyList<Technicien>> TechniciensAsync(CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        return (await cn.QueryAsync<Technicien>(new CommandDefinition(
            "select id, prenom || ' ' || nom as nom from utilisateur where role = 'TECHNICIEN' and actif order by nom", cancellationToken: ct))).AsList();
    }

    // ---------- Planning ----------

    public async Task<InterventionResume> PlanifierAsync(InterventionCreation d, CancellationToken ct)
    {
        if (d.FinPrevue <= d.DebutPrevu) throw new ArgumentException("La fin doit être après le début.");
        if (d.TechnicienIds.Count == 0) throw new ArgumentException("Choisissez au moins un technicien.");
        var uid = await user.GetIdAsync(ct);
        var debut = d.DebutPrevu.ToUniversalTime();
        var fin = d.FinPrevue.ToUniversalTime();
        var techs = d.TechnicienIds.Distinct().ToArray();

        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);

        var t = await cn.QuerySingleOrDefaultAsync<(string Statut, string? Couverture)?>(new CommandDefinition(
            "select statut::text, couverture::text from ticket where id = @TicketId for update", d, tx, cancellationToken: ct))
            ?? throw new KeyNotFoundException("Ticket introuvable.");
        if (t.Value.Statut is not ("QUALIFIE" or "PLANIFIE"))
            throw new InvalidOperationException($"Un ticket au statut {t.Value.Statut} ne peut pas être planifié (il doit être qualifié).");

        // Hors garantie : pas d'intervention sans devis accepté (§7)
        long? devisId = await cn.QuerySingleOrDefaultAsync<long?>(new CommandDefinition(
            "select id from devis where ticket_id = @TicketId and statut = 'ACCEPTE' order by decision_le desc limit 1", d, tx, cancellationToken: ct));
        if (t.Value.Couverture == "HORS_GARANTIE" && devisId is null)
            throw new InvalidOperationException("Ticket hors garantie : un devis accepté par le client est nécessaire avant de planifier.");

        var nbTech = await cn.ExecuteScalarAsync<int>(new CommandDefinition(
            "select count(*) from utilisateur where id = any(@techs) and role = 'TECHNICIEN' and actif", new { techs }, tx, cancellationToken: ct));
        if (nbTech != techs.Length) throw new ArgumentException("Un des techniciens choisis n'existe pas ou n'est pas actif.");

        // Un technicien ne peut pas être sur deux interventions qui se chevauchent
        var conflit = await cn.QueryFirstOrDefaultAsync<string>(new CommandDefinition("""
            select u.prenom || ' ' || u.nom || ' (' || i.numero || ')'
            from intervention i
            join intervention_technicien it on it.intervention_id = i.id
            join utilisateur u on u.id = it.technicien_id
            where it.technicien_id = any(@techs) and i.statut in ('PLANIFIEE','EN_COURS')
              and i.debut_prevu < @fin and i.fin_prevue > @debut
            limit 1
            """, new { techs, debut, fin }, tx, cancellationToken: ct));
        if (conflit is not null) throw new InvalidOperationException($"Conflit de planning : {conflit} est déjà planifié sur ce créneau.");

        var numero = await cn.ExecuteScalarAsync<string>(new CommandDefinition(
            "select prochain_numero('INT', @annee)", new { annee = DateTime.UtcNow.Year }, tx, cancellationToken: ct));
        var id = await cn.ExecuteScalarAsync<long>(new CommandDefinition("""
            insert into intervention (numero, ticket_id, devis_id, debut_prevu, fin_prevue, created_by)
            values (@numero, @TicketId, @devisId, @debut, @fin, @uid) returning id
            """, new { numero, d.TicketId, devisId, debut, fin, uid }, tx, cancellationToken: ct));
        foreach (var tech in techs)
            await cn.ExecuteAsync(new CommandDefinition(
                "insert into intervention_technicien (intervention_id, technicien_id) values (@id, @tech)", new { id, tech }, tx, cancellationToken: ct));
        await cn.ExecuteAsync(new CommandDefinition(
            "update ticket set statut = 'PLANIFIE', updated_at = now(), updated_by = @uid where id = @TicketId", new { d.TicketId, uid }, tx, cancellationToken: ct));
        await audit.EcrireAsync(cn, tx, uid, "CREATION", "intervention", id, null, new { numero, d.TicketId, debut, fin, techs }, ct);
        await tx.CommitAsync(ct);
        return await ResumeAsync(id, ct);
    }

    public async Task<InterventionResume> AnnulerAsync(long id, CancellationToken ct)
    {
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);
        var i = await cn.QuerySingleOrDefaultAsync<(string Statut, long TicketId)?>(new CommandDefinition(
            "select statut::text, ticket_id from intervention where id = @id for update", new { id }, tx, cancellationToken: ct))
            ?? throw new KeyNotFoundException("Intervention introuvable.");
        if (i.Value.Statut != "PLANIFIEE") throw new InvalidOperationException("Seule une intervention planifiée (non démarrée) peut être annulée.");
        await cn.ExecuteAsync(new CommandDefinition("""
            update intervention set statut = 'ANNULEE', updated_at = now(), updated_by = @uid where id = @id;
            update ticket set statut = 'QUALIFIE', updated_at = now(), updated_by = @uid
            where id = @TicketId and statut = 'PLANIFIE'
              and not exists (select 1 from intervention x where x.ticket_id = @TicketId and x.statut = 'PLANIFIEE' and x.id <> @id);
            """, new { id, uid, i.Value.TicketId }, tx, cancellationToken: ct));
        await audit.EcrireAsync(cn, tx, uid, "MODIFICATION", "intervention", id, new { statut = "PLANIFIEE" }, new { statut = "ANNULEE" }, ct);
        await tx.CommitAsync(ct);
        return await ResumeAsync(id, ct);
    }

    public async Task<IReadOnlyList<InterventionResume>> PlanningAsync(DateTime du, DateTime au, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        return (await cn.QueryAsync<InterventionResume>(new CommandDefinition(
            SelectResume + " where i.statut <> 'ANNULEE' and i.debut_prevu < @au and i.fin_prevue > @du order by i.debut_prevu",
            new { du = du.ToUniversalTime(), au = au.ToUniversalTime() }, cancellationToken: ct))).AsList();
    }

    /// <summary>Tournée du technicien connecté : interventions non terminées, ou terminées dans les 2 derniers jours.</summary>
    public async Task<IReadOnlyList<InterventionResume>> MesInterventionsAsync(CancellationToken ct)
    {
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        return (await cn.QueryAsync<InterventionResume>(new CommandDefinition(SelectResume + """
             where exists (select 1 from intervention_technicien it where it.intervention_id = i.id and it.technicien_id = @uid)
               and (i.statut in ('PLANIFIEE','EN_COURS') or (i.statut = 'TERMINEE' and i.fin_reelle > now() - interval '2 days'))
             order by i.debut_prevu
             """, new { uid }, cancellationToken: ct))).AsList();
    }

    // ---------- Terrain ----------

    public async Task<InterventionDetail> LireAsync(long id, CancellationToken ct)
    {
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await ControlerAccesAsync(cn, null, id, uid, ct);
        var d = new InterventionDetail { Resume = await ResumeAsync(id, ct) };
        var i = await cn.QuerySingleAsync<(string? Cr, string? Nom, DateTime? SigneLe)>(new CommandDefinition(
            "select compte_rendu, signature_nom, signe_le from intervention where id = @id", new { id }, cancellationToken: ct));
        d.CompteRendu = i.Cr; d.SignatureNom = i.Nom; d.SigneLe = i.SigneLe;
        d.Pointages = (await cn.QueryAsync<PointageLigne>(new CommandDefinition("""
            select it.technicien_id, u.prenom || ' ' || u.nom as technicien, it.heures_normales, it.heures_majorees,
                   it.temps_trajet_h, it.km_parcourus, it.frais_annexes
            from intervention_technicien it join utilisateur u on u.id = it.technicien_id
            where it.intervention_id = @id order by u.nom
            """, new { id }, cancellationToken: ct))).AsList();
        d.Photos = (await cn.QueryAsync<PhotoLigne>(new CommandDefinition(
            "select id, nom_fichier, pris_le from document where intervention_id = @id and categorie = 'PHOTO' order by coalesce(pris_le, created_at)",
            new { id }, cancellationToken: ct))).AsList();
        return d;
    }

    public async Task<InterventionResume> DemarrerAsync(long id, Demarrage d, CancellationToken ct)
    {
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);
        var i = await VerrouillerAsync(cn, tx, id, uid, ct);
        if (i.Statut == "EN_COURS") { await tx.RollbackAsync(ct); return await ResumeAsync(id, ct); } // rejeu : déjà fait
        if (i.Statut != "PLANIFIEE") throw new InvalidOperationException($"Une intervention {i.Statut} ne peut pas être démarrée.");

        var debut = (d.ActionLe ?? DateTime.UtcNow).ToUniversalTime();
        await cn.ExecuteAsync(new CommandDefinition("""
            update intervention set statut = 'EN_COURS', debut_reel = @debut, updated_at = now(), updated_by = @uid where id = @id;
            update ticket set statut = 'EN_COURS', updated_at = now(), updated_by = @uid where id = @TicketId and statut = 'PLANIFIE';
            """, new { id, uid, debut, i.TicketId }, tx, cancellationToken: ct));
        await audit.EcrireAsync(cn, tx, uid, "MODIFICATION", "intervention", id, new { statut = "PLANIFIEE" }, new { statut = "EN_COURS" }, ct, debut);
        await tx.CommitAsync(ct);
        return await ResumeAsync(id, ct);
    }

    /// <summary>Pointage du technicien connecté (ses propres heures, trajets, km, frais). Écrase sa saisie précédente.</summary>
    public async Task<InterventionDetail> PointerAsync(long id, Pointage p, CancellationToken ct)
    {
        if (p.HeuresNormales < 0 || p.HeuresMajorees < 0 || p.TempsTrajetH < 0 || p.KmParcourus < 0 || p.FraisAnnexes < 0)
            throw new ArgumentException("Les valeurs de pointage ne peuvent pas être négatives.");
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);
        var i = await VerrouillerAsync(cn, tx, id, uid, ct);
        if (i.Statut is not ("EN_COURS" or "PLANIFIEE" or "TERMINEE")) throw new InvalidOperationException("Pointage impossible sur cette intervention.");

        var n = await cn.ExecuteAsync(new CommandDefinition("""
            update intervention_technicien set heures_normales = @HeuresNormales, heures_majorees = @HeuresMajorees,
                   temps_trajet_h = @TempsTrajetH, km_parcourus = @KmParcourus, frais_annexes = @FraisAnnexes,
                   saisi_le = @saisi
            where intervention_id = @id and technicien_id = @uid
            """, new { id, uid, p.HeuresNormales, p.HeuresMajorees, p.TempsTrajetH, p.KmParcourus, p.FraisAnnexes, saisi = (p.ActionLe ?? DateTime.UtcNow).ToUniversalTime() },
            tx, cancellationToken: ct));
        if (n == 0) throw new UnauthorizedAccessException("Vous n'êtes pas affecté à cette intervention : seul un technicien affecté peut pointer.");
        await audit.EcrireAsync(cn, tx, uid, "MODIFICATION", "intervention_technicien", id, null, p, ct, p.ActionLe?.ToUniversalTime());
        await tx.CommitAsync(ct);
        return await LireAsync(id, ct);
    }

    public async Task<long> AjouterPhotoAsync(long id, string nomFichier, string typeMime, Stream contenu, DateTime? priseLe, CancellationToken ct)
    {
        if (!typeMime.StartsWith("image/")) throw new ArgumentException("Seules les images sont acceptées.");
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await ControlerAccesAsync(cn, null, id, uid, ct);
        var (ticketId, clientId, siteId, eqId) = await cn.QuerySingleAsync<(long, long, long, long?)>(new CommandDefinition(
            "select t.id, t.client_id, t.site_id, t.equipement_id from intervention i join ticket t on t.id = i.ticket_id where i.id = @id", new { id }, cancellationToken: ct));

        var ext = Path.GetExtension(nomFichier);
        if (string.IsNullOrEmpty(ext) || ext.Length > 6) ext = ".jpg";
        var chemin = await fichiers.EnregistrerAsync("photos", ext.ToLowerInvariant(), contenu, ct);
        var taille = contenu.CanSeek ? contenu.Length : (long?)null;
        return await cn.ExecuteScalarAsync<long>(new CommandDefinition("""
            insert into document (categorie, nom_fichier, blob_chemin, type_mime, taille_octets, client_id, site_id, equipement_id,
                                  ticket_id, intervention_id, pris_le, created_by)
            values ('PHOTO', @nomFichier, @chemin, @typeMime, @taille, @clientId, @siteId, @eqId, @ticketId, @id, @priseLe, @uid)
            returning id
            """, new { nomFichier, chemin, typeMime, taille, clientId, siteId, eqId, ticketId, id, priseLe = priseLe?.ToUniversalTime(), uid }, cancellationToken: ct));
    }

    public async Task<(Stream Contenu, string Mime)> LirePhotoAsync(long interventionId, long photoId, CancellationToken ct)
    {
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await ControlerAccesAsync(cn, null, interventionId, uid, ct);
        var p = await cn.QuerySingleOrDefaultAsync<(string Chemin, string? Mime)?>(new CommandDefinition(
            "select blob_chemin, type_mime from document where id = @photoId and intervention_id = @interventionId and categorie = 'PHOTO'",
            new { photoId, interventionId }, cancellationToken: ct)) ?? throw new KeyNotFoundException("Photo introuvable.");
        return (await fichiers.LireAsync(p.Value.Chemin, ct), p.Value.Mime ?? "image/jpeg");
    }

    /// <summary>Fin d'intervention : compte rendu, signature du client, ticket « Terminé » et déboursés réels (§12).</summary>
    public async Task<InterventionDetail> ClotureAsync(long id, Cloture c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.CompteRendu)) throw new ArgumentException("Le compte rendu est obligatoire.");
        if (string.IsNullOrWhiteSpace(c.SignatureNom)) throw new ArgumentException("Le nom du signataire est obligatoire.");
        var uid = await user.GetIdAsync(ct);

        string? cheminSignature = null;
        if (!string.IsNullOrWhiteSpace(c.SignatureImage))
        {
            byte[] png;
            try { png = Convert.FromBase64String(c.SignatureImage); }
            catch (FormatException) { throw new ArgumentException("Image de signature invalide."); }
            using var ms = new MemoryStream(png);
            cheminSignature = await fichiers.EnregistrerAsync("signatures", ".png", ms, ct);
        }

        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);
        var i = await VerrouillerAsync(cn, tx, id, uid, ct);
        if (i.Statut == "TERMINEE") { await tx.RollbackAsync(ct); return await LireAsync(id, ct); } // rejeu : déjà fait
        if (i.Statut != "EN_COURS") throw new InvalidOperationException("Démarrez l'intervention avant de la clôturer.");

        var fin = (c.ActionLe ?? DateTime.UtcNow).ToUniversalTime();
        await cn.ExecuteAsync(new CommandDefinition("""
            update intervention set statut = 'TERMINEE', fin_reelle = @fin, compte_rendu = @CompteRendu,
                   signature_nom = @SignatureNom, signature_blob = @cheminSignature, signe_le = @fin,
                   saisi_hors_ligne = @SaisiHorsLigne, synchronise_le = case when @SaisiHorsLigne then now() end,
                   updated_at = now(), updated_by = @uid
            where id = @id;
            update ticket set statut = 'TERMINE', resolu_le = coalesce(resolu_le, @fin), updated_at = now(), updated_by = @uid
            where id = @TicketId and not exists (select 1 from intervention x where x.ticket_id = @TicketId and x.id <> @id and x.statut in ('PLANIFIEE','EN_COURS'));
            """, new { id, uid, fin, c.CompteRendu, c.SignatureNom, cheminSignature, c.SaisiHorsLigne, i.TicketId }, tx, cancellationToken: ct));

        var manques = await GenererDeboursesReelsAsync(cn, tx, id, fin, uid, ct);
        await audit.EcrireAsync(cn, tx, uid, "VALIDATION", "intervention", id, new { statut = "EN_COURS" },
            new { statut = "TERMINEE", c.SignatureNom, c.SaisiHorsLigne, deboursesNonValorises = manques }, ct, fin);
        await tx.CommitAsync(ct);
        return await LireAsync(id, ct);
    }

    /// <summary>
    /// Déboursés réels à partir des pointages : heures × coût horaire (par personne, sinon par qualification),
    /// km × coût kilométrique (paramètre COUT_KM), frais annexes au réel. Tant que les coûts du §30 ne sont pas
    /// saisis, les postes concernés ne sont pas valorisés (renvoyés dans la liste) : on ne devine jamais un coût.
    /// </summary>
    private static async Task<List<string>> GenererDeboursesReelsAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long id, DateTime date, long uid, CancellationToken ct)
    {
        var manques = new List<string>();
        await cn.ExecuteAsync(new CommandDefinition("delete from debourse where intervention_id = @id and type = 'REEL' and (source_cout_horaire_id is not null or source_parametre_id is not null or poste = 'DEPLACEMENT')", new { id }, tx, cancellationToken: ct));

        var lignes = (await cn.QueryAsync<(long Tech, string Nom, string? Qualif, decimal Hn, decimal Hm, decimal Trajet, decimal Km, decimal Frais)>(new CommandDefinition("""
            select it.technicien_id, u.prenom || ' ' || u.nom, u.qualification, it.heures_normales, it.heures_majorees,
                   it.temps_trajet_h, it.km_parcourus, it.frais_annexes
            from intervention_technicien it join utilisateur u on u.id = it.technicien_id where it.intervention_id = @id
            """, new { id }, tx, cancellationToken: ct))).AsList();

        var jour = DateOnly.FromDateTime(date);
        var coutKm = await cn.QuerySingleOrDefaultAsync<(long Id, decimal Valeur)?>(new CommandDefinition("""
            select id, valeur_num from parametre_valorisation
            where cle = 'COUT_KM' and valeur_num is not null and valide_du <= @jour and (valide_au is null or valide_au >= @jour)
            order by valide_du desc limit 1
            """, new { jour }, tx, cancellationToken: ct));

        foreach (var l in lignes)
        {
            var heures = l.Hn + l.Hm + l.Trajet;
            if (heures > 0)
            {
                var ch = await cn.QuerySingleOrDefaultAsync<(long Id, decimal Cout)?>(new CommandDefinition("""
                    select id, cout_horaire from cout_horaire
                    where (utilisateur_id = @Tech or (utilisateur_id is null and qualification = @Qualif))
                      and valide_du <= @jour and (valide_au is null or valide_au >= @jour)
                    order by (utilisateur_id is not null) desc, valide_du desc limit 1
                    """, new { l.Tech, l.Qualif, jour }, tx, cancellationToken: ct));
                if (ch is null) manques.Add($"coût horaire de {l.Nom}");
                else await cn.ExecuteAsync(new CommandDefinition("""
                    insert into debourse (type, intervention_id, poste, libelle, quantite, cout_unitaire, source_cout_horaire_id, created_by)
                    values ('REEL', @id, 'MAIN_OEUVRE', @libelle, @heures, @cout, @src, @uid)
                    """, new { id, libelle = $"Main-d'œuvre {l.Nom} (normales, majorées et trajet)", heures, cout = ch.Value.Cout, src = ch.Value.Id, uid }, tx, cancellationToken: ct));
            }
            if (l.Km > 0)
            {
                if (coutKm is null) manques.Add("coût kilométrique");
                else await cn.ExecuteAsync(new CommandDefinition("""
                    insert into debourse (type, intervention_id, poste, libelle, quantite, cout_unitaire, source_parametre_id, created_by)
                    values ('REEL', @id, 'DEPLACEMENT', @libelle, @km, @cout, @src, @uid)
                    """, new { id, libelle = $"Kilomètres {l.Nom}", km = l.Km, cout = coutKm.Value.Valeur, src = coutKm.Value.Id, uid }, tx, cancellationToken: ct));
            }
            if (l.Frais > 0)
                await cn.ExecuteAsync(new CommandDefinition("""
                    insert into debourse (type, intervention_id, poste, libelle, quantite, cout_unitaire, created_by)
                    values ('REEL', @id, 'DEPLACEMENT', @libelle, 1, @frais, @uid)
                    """, new { id, libelle = $"Frais annexes {l.Nom}", frais = l.Frais, uid }, tx, cancellationToken: ct));
        }
        return manques.Distinct().ToList();
    }

    // ---------- Utilitaires ----------

    private async Task<InterventionResume> ResumeAsync(long id, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        return await cn.QuerySingleOrDefaultAsync<InterventionResume>(new CommandDefinition(
            SelectResume + " where i.id = @id", new { id }, cancellationToken: ct))
            ?? throw new KeyNotFoundException("Intervention introuvable.");
    }

    private async Task<(string Statut, long TicketId)> VerrouillerAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long id, long uid, CancellationToken ct)
    {
        await ControlerAccesAsync(cn, tx, id, uid, ct);
        return await cn.QuerySingleOrDefaultAsync<(string, long)?>(new CommandDefinition(
            "select statut::text, ticket_id from intervention where id = @id for update", new { id }, tx, cancellationToken: ct))
            ?? throw new KeyNotFoundException("Intervention introuvable.");
    }

    /// <summary>Un technicien n'accède qu'à ses interventions ; Administrateur et Responsable SAV à toutes.</summary>
    private async Task ControlerAccesAsync(NpgsqlConnection cn, NpgsqlTransaction? tx, long id, long uid, CancellationToken ct)
    {
        if (user.EstDans(Roles.Administrateur, Roles.ResponsableSav)) return;
        var ok = await cn.ExecuteScalarAsync<bool>(new CommandDefinition(
            "select exists (select 1 from intervention_technicien where intervention_id = @id and technicien_id = @uid)", new { id, uid }, tx, cancellationToken: ct));
        if (!ok) throw new UnauthorizedAccessException("Cette intervention ne vous est pas affectée.");
    }
}
