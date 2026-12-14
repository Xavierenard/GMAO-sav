using Comete.Gmao.Api.Audit;
using Comete.Gmao.Api.Auth;
using Dapper;
using Npgsql;

namespace Comete.Gmao.Api.Features.Clients;

public sealed record ClientCreation(string Code, string RaisonSociale, string? Siret, string? Adresse,
    string? CodePostal, string? Ville, string? Telephone, string? Email);

public static class Validation
{
    public static void Valider(this ClientCreation c)
    {
        if (string.IsNullOrWhiteSpace(c.Code)) throw new ArgumentException("Le code client est obligatoire.");
        if (string.IsNullOrWhiteSpace(c.RaisonSociale)) throw new ArgumentException("La raison sociale est obligatoire.");
        if (c.Siret is not null && (c.Siret.Length != 14 || !c.Siret.All(char.IsDigit)))
            throw new ArgumentException("Le SIRET doit comporter 14 chiffres (laissez vide si inconnu).");
        if (c.Email is not null && !c.Email.Contains('@')) throw new ArgumentException("Adresse e-mail invalide.");
    }
    public static void Valider(this SiteCreation s)
    {
        if (string.IsNullOrWhiteSpace(s.Nom)) throw new ArgumentException("Le nom du site est obligatoire.");
    }
    public static void Valider(this EquipementCreation e)
    {
        if (string.IsNullOrWhiteSpace(e.Reference) || string.IsNullOrWhiteSpace(e.Designation))
            throw new ArgumentException("Référence et désignation sont obligatoires.");
    }
}

public sealed record SiteCreation(long ClientId, string Nom, string? Adresse, string? CodePostal, string? Ville,
    string? ZoneDeplacement, decimal? DistanceKm);

/// <summary>Équipement du parc. DureeGarantieMois vide = durée par défaut du type (§6).</summary>
public sealed record EquipementCreation(long SiteId, long TypeEquipementId, string Reference, string Designation,
    string? NumeroSerie, DateTime? DateInstallation, int? DureeGarantieMois);

public sealed class ClientResume
{
    public long Id { get; init; }
    public string Code { get; init; } = "";
    public string RaisonSociale { get; init; } = "";
    public string? Siret { get; init; }
    public string? Adresse { get; init; }
    public string? CodePostal { get; init; }
    public string? Ville { get; init; }
    public string? Telephone { get; init; }
    public string? Email { get; init; }
}

public sealed record TypeEquipementSaisie(string Libelle, int? DureeGarantieMois);

public sealed class TypeEquipement
{
    public long Id { get; init; }
    public string Libelle { get; init; } = "";
    public int? DureeGarantieMois { get; init; }
}

public sealed class SiteResume
{
    public long Id { get; init; }
    public long ClientId { get; init; }
    public string Nom { get; init; } = "";
    public string? Adresse { get; init; }
    public string? CodePostal { get; init; }
    public string? Ville { get; init; }
    public string? ZoneDeplacement { get; init; }
    public decimal? DistanceKm { get; init; }
}

public sealed class EquipementResume
{
    public long Id { get; init; }
    public long SiteId { get; init; }
    public string Reference { get; init; } = "";
    public string Designation { get; init; } = "";
    public string? NumeroSerie { get; init; }
    public long TypeEquipementId { get; init; }
    public string TypeLibelle { get; init; } = "";
    public DateTime? DateInstallation { get; init; }
    public int? DureeGarantieMois { get; init; }
    public DateTime? DateFinGarantie { get; init; }
    public Guid QrCode { get; init; }
}

/// <summary>Référentiel clients, sites et parc installé (§4-5), saisi à la main (§27).</summary>
public sealed class ClientService(NpgsqlDataSource db, CurrentUser user, AuditService audit)
{
    public async Task<IReadOnlyList<ClientResume>> ListerAsync(string? recherche, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        var r = await cn.QueryAsync<ClientResume>(new CommandDefinition("""
            select id, code, raison_sociale, siret, adresse, code_postal, ville, telephone, email from client
            where actif and (@recherche::text is null or raison_sociale ilike '%' || @recherche || '%' or code ilike @recherche || '%')
            order by raison_sociale limit 100
            """, new { recherche }, cancellationToken: ct));
        return r.AsList();
    }

    public async Task<ClientResume> LireClientAsync(long id, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        return await cn.QuerySingleOrDefaultAsync<ClientResume>(new CommandDefinition(
            "select id, code, raison_sociale, siret, adresse, code_postal, ville, telephone, email from client where id = @id", new { id }, cancellationToken: ct))
            ?? throw new KeyNotFoundException("Client introuvable.");
    }

    public async Task<IReadOnlyList<SiteResume>> SitesAsync(long clientId, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        var r = await cn.QueryAsync<SiteResume>(new CommandDefinition(
            "select id, client_id, nom, adresse, code_postal, ville, zone_deplacement, distance_km from site where client_id = @clientId and actif order by nom",
            new { clientId }, cancellationToken: ct));
        return r.AsList();
    }

    public async Task<IReadOnlyList<EquipementResume>> EquipementsAsync(long siteId, CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        var r = await cn.QueryAsync<EquipementResume>(new CommandDefinition("""
            select e.id, e.site_id, e.reference, e.designation, e.numero_serie, e.type_equipement_id, t.libelle as type_libelle,
                   e.date_installation, e.duree_garantie_mois, e.date_fin_garantie, e.qr_code
            from equipement e join type_equipement t on t.id = e.type_equipement_id
            where e.site_id = @siteId and e.actif order by e.designation
            """, new { siteId }, cancellationToken: ct));
        return r.AsList();
    }

    public Task<long> CreerClientAsync(ClientCreation c, CancellationToken ct) =>
        InsererAsync("client", """
            insert into client (code, raison_sociale, siret, adresse, code_postal, ville, telephone, email, created_by)
            values (@Code, @RaisonSociale, @Siret, @Adresse, @CodePostal, @Ville, @Telephone, @Email, @uid)
            returning id
            """, c, ct);

    public Task<long> CreerSiteAsync(SiteCreation s, CancellationToken ct) =>
        InsererAsync("site", """
            insert into site (client_id, nom, adresse, code_postal, ville, zone_deplacement, distance_km, created_by)
            values (@ClientId, @Nom, @Adresse, @CodePostal, @Ville, @ZoneDeplacement, @DistanceKm, @uid)
            returning id
            """, s, ct);

    public Task<long> CreerEquipementAsync(EquipementCreation e, CancellationToken ct) =>
        InsererAsync("equipement", """
            insert into equipement (site_id, type_equipement_id, reference, designation, numero_serie,
                                    date_installation, duree_garantie_mois, created_by)
            values (@SiteId, @TypeEquipementId, @Reference, @Designation, @NumeroSerie, @DateInstallation,
                    coalesce(@DureeGarantieMois, (select duree_garantie_mois from type_equipement where id = @TypeEquipementId)),
                    @uid)
            returning id
            """, e, ct);

    public async Task<IReadOnlyList<TypeEquipement>> TypesEquipementAsync(CancellationToken ct)
    {
        await using var cn = await db.OpenConnectionAsync(ct);
        return (await cn.QueryAsync<TypeEquipement>(new CommandDefinition(
            "select id, libelle, duree_garantie_mois from type_equipement where actif order by libelle", cancellationToken: ct))).AsList();
    }

    public Task<long> CreerTypeEquipementAsync(TypeEquipementSaisie t, CancellationToken ct) =>
        InsererAsync("type_equipement", """
            insert into type_equipement (libelle, duree_garantie_mois, created_by) values (@Libelle, @DureeGarantieMois, @uid) returning id
            """, t, ct);

    public Task ModifierTypeEquipementAsync(long id, TypeEquipementSaisie t, CancellationToken ct) =>
        ModifierAsync("type_equipement", id, """
            update type_equipement set libelle = @Libelle, duree_garantie_mois = @DureeGarantieMois, updated_at = now(), updated_by = @uid where id = @id
            """, t, ct);

    // Modification : le contrôle de garantie des tickets déjà créés reste figé sur le ticket (§6)
    public Task ModifierClientAsync(long id, ClientCreation c, CancellationToken ct) =>
        ModifierAsync("client", id, """
            update client set code = @Code, raison_sociale = @RaisonSociale, siret = @Siret, adresse = @Adresse, code_postal = @CodePostal,
                   ville = @Ville, telephone = @Telephone, email = @Email, updated_at = now(), updated_by = @uid
            where id = @id
            """, c, ct);

    public Task ModifierSiteAsync(long id, SiteCreation s, CancellationToken ct) =>
        ModifierAsync("site", id, """
            update site set nom = @Nom, adresse = @Adresse, code_postal = @CodePostal, ville = @Ville,
                   zone_deplacement = @ZoneDeplacement, distance_km = @DistanceKm, updated_at = now(), updated_by = @uid
            where id = @id
            """, s, ct);

    public Task ModifierEquipementAsync(long id, EquipementCreation e, CancellationToken ct) =>
        ModifierAsync("equipement", id, """
            update equipement set type_equipement_id = @TypeEquipementId, reference = @Reference, designation = @Designation,
                   numero_serie = @NumeroSerie, date_installation = @DateInstallation,
                   duree_garantie_mois = coalesce(@DureeGarantieMois, (select duree_garantie_mois from type_equipement where id = @TypeEquipementId)),
                   updated_at = now(), updated_by = @uid
            where id = @id
            """, e, ct);

    private async Task ModifierAsync(string table, long id, string sql, object donnees, CancellationToken ct)
    {
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);
        var avant = await cn.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            $"select to_jsonb(t)::text from {table} t where id = @id for update", new { id }, tx, cancellationToken: ct))
            ?? throw new KeyNotFoundException("Enregistrement introuvable.");
        var p = new DynamicParameters(donnees);
        p.Add("id", id);
        p.Add("uid", uid);
        await cn.ExecuteAsync(new CommandDefinition(sql, p, tx, cancellationToken: ct));
        await audit.EcrireAsync(cn, tx, uid, "MODIFICATION", table, id, System.Text.Json.JsonDocument.Parse(avant).RootElement, donnees, ct);
        await tx.CommitAsync(ct);
    }

    private async Task<long> InsererAsync(string table, string sql, object donnees, CancellationToken ct)
    {
        var uid = await user.GetIdAsync(ct);
        await using var cn = await db.OpenConnectionAsync(ct);
        await using var tx = await cn.BeginTransactionAsync(ct);

        var p = new DynamicParameters(donnees);
        p.Add("uid", uid);
        var id = await cn.ExecuteScalarAsync<long>(new CommandDefinition(sql, p, tx, cancellationToken: ct));

        await audit.EcrireAsync(cn, tx, uid, "CREATION", table, id, null, donnees, ct);
        await tx.CommitAsync(ct);
        return id;
    }
}
