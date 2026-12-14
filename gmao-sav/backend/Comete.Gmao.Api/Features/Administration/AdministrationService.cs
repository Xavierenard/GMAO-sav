using Comete.Gmao.Api.Audit;
using Comete.Gmao.Api.Auth;
using Dapper;
using Npgsql;

namespace Comete.Gmao.Api.Features.Administration;

public sealed record UtilisateurSaisie(string Nom, string Prenom, string Email, string Role, string? Qualification, bool Actif);

public sealed class UtilisateurLigne
{
    public long Id { get; init; }
    public string Nom { get; init; } = "";
    public string Prenom { get; init; } = "";
    public string Email { get; init; } = "";
    public string Role { get; init; } = "";
    public string? Qualification { get; init; }
    public bool Actif { get; init; }
    public bool Connecte { get; init; }
}

public sealed class Moi { public long Id { get; init; } public string Nom { get; init; } = ""; public string Role { get; init; } = ""; }

public sealed class EvenementAudit
{
    public long Id { get; init; }
    public DateTime Horodatage { get; init; }
    public DateTime ActionLe { get; init; }
    public string? Utilisateur { get; init; }
    public string Action { get; init; } = "";
    public string Table { get; init; } = "";
    public long EnregistrementId { get; init; }
    public string? Avant { get; init; }
    public string? Apres { get; init; }
}

public sealed class ClientInactif
{
    public long Id { get; init; }
    public string Code { get; init; } = "";
    public string RaisonSociale { get; init; } = "";
    public DateTime? DerniereActivite { get; init; }
}

/// <summary>Administration des utilisateurs et conformité RGPD (§3, §24-25).</summary>
public sealed class AdministrationService(NpgsqlDataSource db, CurrentUser user, AuditService audit)
{
    private static readonly string[] RolesValides = ["ADMINISTRATEUR", "RESPONSABLE_SAV", "ASSISTANTE_SAV", "TECHNICIEN", "DIRECTION"];

    public async Task<Moi> MoiAsync(CancellationToken ct)
    {
        var id = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        return await cn.QuerySingleAsync<Moi>(new CommandDefinition(
            "select id, prenom || ' ' || nom as nom, role::text as role from utilisateur where id = @id", new { id }, cancellationToken: ct));
    }

    // ---------- Utilisateurs ----------

    public async Task<IReadOnlyList<UtilisateurLigne>> UtilisateursAsync(CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        return (await cn.QueryAsync<UtilisateurLigne>(new CommandDefinition("""
            select id, nom, prenom, email, role::text as role, qualification, actif, entra_oid is not null as connecte
            from utilisateur order by actif desc, nom, prenom
            """, cancellationToken: ct))).AsList();
    }

    public async Task<long> CreerUtilisateurAsync(UtilisateurSaisie u, CancellationToken ct)
    {
        Valider(u);
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);
        var id = await cn.ExecuteScalarAsync<long>(new CommandDefinition("""
            insert into utilisateur (nom, prenom, email, role, qualification, created_by)
            values (@Nom, @Prenom, @Email, @Role::role_utilisateur, @Qualification, @uid) returning id
            """, new { u.Nom, u.Prenom, Email = u.Email.Trim(), u.Role, u.Qualification, uid }, tx, cancellationToken: ct));
        await audit.EcrireAsync(cn, tx, uid, "CREATION", "utilisateur", id, null, new { u.Role }, ct);
        await tx.CommitAsync(ct);
        return id;
    }

    public async Task ModifierUtilisateurAsync(long id, UtilisateurSaisie u, CancellationToken ct)
    {
        Valider(u);
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);
        var avant = await cn.QuerySingleOrDefaultAsync<(string Role, bool Actif)?>(new CommandDefinition(
            "select role::text, actif from utilisateur where id = @id for update", new { id }, tx, cancellationToken: ct))
            ?? throw new KeyNotFoundException("Utilisateur introuvable.");

        if (id == uid && (!u.Actif || u.Role != "ADMINISTRATEUR"))
            throw new InvalidOperationException("Vous ne pouvez pas vous retirer vous-même l'accès ou le rôle d'administrateur.");
        if (avant.Role == "ADMINISTRATEUR" && avant.Actif && (!u.Actif || u.Role != "ADMINISTRATEUR"))
        {
            var autres = await cn.ExecuteScalarAsync<int>(new CommandDefinition(
                "select count(*) from utilisateur where role = 'ADMINISTRATEUR' and actif and id <> @id", new { id }, tx, cancellationToken: ct));
            if (autres == 0) throw new InvalidOperationException("Il doit rester au moins un administrateur actif.");
        }

        await cn.ExecuteAsync(new CommandDefinition("""
            update utilisateur set nom = @Nom, prenom = @Prenom, email = @Email, role = @Role::role_utilisateur,
                   qualification = @Qualification, actif = @Actif,
                   date_sortie = case when @Actif then null else coalesce(date_sortie, current_date) end,
                   updated_at = now(), updated_by = @uid
            where id = @id
            """, new { id, uid, u.Nom, u.Prenom, Email = u.Email.Trim(), u.Role, u.Qualification, u.Actif }, tx, cancellationToken: ct));
        await audit.EcrireAsync(cn, tx, uid, "MODIFICATION", "utilisateur", id,
            new { role = avant.Role, actif = avant.Actif }, new { role = u.Role, actif = u.Actif }, ct);
        await tx.CommitAsync(ct);
    }

    private static void Valider(UtilisateurSaisie u)
    {
        if (string.IsNullOrWhiteSpace(u.Nom) || string.IsNullOrWhiteSpace(u.Prenom)) throw new ArgumentException("Nom et prénom obligatoires.");
        if (!u.Email.Contains('@')) throw new ArgumentException("Adresse e-mail invalide : saisissez l'adresse Microsoft professionnelle de la personne.");
        if (!RolesValides.Contains(u.Role)) throw new ArgumentException("Rôle inconnu.");
    }

    // ---------- Journal d'audit ----------

    public async Task<IReadOnlyList<EvenementAudit>> JournalAsync(string? table, long? utilisateurId, DateTime? du, DateTime? au, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        return (await cn.QueryAsync<EvenementAudit>(new CommandDefinition("""
            select a.id, a.horodatage, a.action_le, u.prenom || ' ' || u.nom as utilisateur, a.action::text as action,
                   a.table_cible as "table", a.enregistrement_id, a.ancienne_valeur::text as avant, a.nouvelle_valeur::text as apres
            from journal_audit a left join utilisateur u on u.id = a.utilisateur_id
            where (@table::text is null or a.table_cible = @table)
              and (@utilisateurId::bigint is null or a.utilisateur_id = @utilisateurId)
              and (@du::timestamptz is null or a.horodatage >= @du)
              and (@au::timestamptz is null or a.horodatage < @au)
            order by a.horodatage desc, a.id desc limit 300
            """, new { table, utilisateurId, du = du?.ToUniversalTime(), au = au?.ToUniversalTime() }, cancellationToken: ct))).AsList();
    }

    // ---------- RGPD : anonymisation des clients inactifs (§25) ----------

    /// <summary>Clients sans aucune activité (ticket, devis) depuis N mois, jamais anonymisés, sans ticket ouvert.
    /// La durée de conservation n'est pas encore fixée (§30) : l'administrateur choisit N et valide client par client.</summary>
    public async Task<IReadOnlyList<ClientInactif>> ClientsInactifsAsync(int mois, CancellationToken ct)
    {
        if (mois < 1) throw new ArgumentException("Durée invalide.");
        await using var cn = await db.OpenConnectionAsync(ct);
        return (await cn.QueryAsync<ClientInactif>(new CommandDefinition("""
            select c.id, c.code, c.raison_sociale,
                   greatest(c.created_at, (select max(t.created_at) from ticket t where t.client_id = c.id),
                                          (select max(d.created_at) from devis d where d.client_id = c.id)) as derniere_activite
            from client c
            where c.anonymise_le is null
              and not exists (select 1 from ticket t where t.client_id = c.id
                              and t.statut not in ('TERMINE','FACTURE','CLOTURE','CLOTURE_SANS_INTERVENTION'))
              and greatest(c.created_at, (select max(t.created_at) from ticket t where t.client_id = c.id),
                                         (select max(d.created_at) from devis d where d.client_id = c.id))
                  < now() - make_interval(months => @mois)
            order by derniere_activite
            limit 200
            """, new { mois }, cancellationToken: ct))).AsList();
    }

    /// <summary>Efface les données personnelles du client (coordonnées, contacts, adresses de sites), garde les tickets,
    /// devis et interventions (obligations comptables et de garantie) rattachés à une fiche « Client anonymisé ».
    /// Irréversible. Le journal ne contient pas de données personnelles (voir AuditService).</summary>
    public async Task AnonymiserClientAsync(long id, CancellationToken ct)
    {
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);
        var etat = await cn.QuerySingleOrDefaultAsync<(DateTime? Deja, int Ouverts)?>(new CommandDefinition("""
            select anonymise_le,
                   (select count(*)::int from ticket t where t.client_id = @id
                      and t.statut not in ('TERMINE','FACTURE','CLOTURE','CLOTURE_SANS_INTERVENTION'))
            from client where id = @id for update
            """, new { id }, tx, cancellationToken: ct)) ?? throw new KeyNotFoundException("Client introuvable.");
        if (etat.Value.Deja is not null) throw new InvalidOperationException("Ce client est déjà anonymisé.");
        if (etat.Value.Ouverts > 0) throw new InvalidOperationException("Ce client a des tickets ouverts : clôturez-les avant d'anonymiser.");

        await cn.ExecuteAsync(new CommandDefinition("""
            update client set raison_sociale = 'Client anonymisé ' || code, siret = null, tva_intra = null, adresse = null, code_postal = null,
                   ville = null, telephone = null, email = null, compte_comptable = null, actif = false,
                   anonymise_le = now(), updated_at = now(), updated_by = @uid
            where id = @id;
            update contact set nom = 'Anonymisé', prenom = null, fonction = null, telephone = null, email = null,
                   destinataire_factures = false, anonymise_le = now(), updated_at = now(), updated_by = @uid
            where client_id = @id and anonymise_le is null;
            update site set adresse = null, code_postal = null, updated_at = now(), updated_by = @uid where client_id = @id;
            """, new { id, uid }, tx, cancellationToken: ct));
        await audit.EcrireAsync(cn, tx, uid, "ANONYMISATION", "client", id, null, new { anonymise = true }, ct);
        await tx.CommitAsync(ct);
    }
}
