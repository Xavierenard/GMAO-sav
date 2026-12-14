using Comete.Gmao.Api.Auth;

namespace Comete.Gmao.Api.Features.Clients;

public static class ClientEndpoints
{
    public static void MapClientEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api").RequireAuthorization(Policies.Lecture).WithTags("Clients et parc");

        g.MapGet("/clients", (string? recherche, ClientService s, CancellationToken ct) => s.ListerAsync(recherche, ct));
        g.MapGet("/clients/{id:long}", (long id, ClientService s, CancellationToken ct) => s.LireClientAsync(id, ct));
        g.MapGet("/clients/{id:long}/sites", (long id, ClientService s, CancellationToken ct) => s.SitesAsync(id, ct));
        g.MapGet("/sites/{id:long}/equipements", (long id, ClientService s, CancellationToken ct) => s.EquipementsAsync(id, ct));

        g.MapPost("/clients", async (ClientCreation c, ClientService s, CancellationToken ct) =>
            Results.Created("/api/clients", new { id = await Valide(c, s, ct) }))
         .RequireAuthorization(Policies.SaisieSav);

        g.MapPost("/sites", async (SiteCreation c, ClientService s, CancellationToken ct) =>
            Results.Created("/api/sites", new { id = await ValideSite(c, s, ct) }))
         .RequireAuthorization(Policies.SaisieSav);

        g.MapPut("/clients/{id:long}", async (long id, ClientCreation c, ClientService s, CancellationToken ct) =>
        { c.Valider(); await s.ModifierClientAsync(id, c, ct); return Results.NoContent(); }).RequireAuthorization(Policies.SaisieSav);
        g.MapPut("/sites/{id:long}", async (long id, SiteCreation c, ClientService s, CancellationToken ct) =>
        { c.Valider(); await s.ModifierSiteAsync(id, c, ct); return Results.NoContent(); }).RequireAuthorization(Policies.SaisieSav);
        g.MapPut("/equipements/{id:long}", async (long id, EquipementCreation c, ClientService s, CancellationToken ct) =>
        { c.Valider(); await s.ModifierEquipementAsync(id, c, ct); return Results.NoContent(); }).RequireAuthorization(Policies.SaisieSav);

        // Types d'équipement et durée de garantie par défaut : réservé Administrateur / Responsable SAV
        g.MapGet("/types-equipement", (ClientService s, CancellationToken ct) => s.TypesEquipementAsync(ct));
        g.MapPost("/types-equipement", async (TypeEquipementSaisie t, ClientService s, CancellationToken ct) =>
            Results.Created("/api/types-equipement", new { id = await s.CreerTypeEquipementAsync(t, ct) }))
         .RequireAuthorization(Policies.Qualification);
        g.MapPut("/types-equipement/{id:long}", async (long id, TypeEquipementSaisie t, ClientService s, CancellationToken ct) =>
        { await s.ModifierTypeEquipementAsync(id, t, ct); return Results.NoContent(); }).RequireAuthorization(Policies.Qualification);

        g.MapPost("/equipements", async (EquipementCreation c, ClientService s, CancellationToken ct) =>
            Results.Created("/api/equipements", new { id = await ValideEq(c, s, ct) }))
         .RequireAuthorization(Policies.SaisieSav);
    }

    private static Task<long> Valide(ClientCreation c, ClientService s, CancellationToken ct) { c.Valider(); return s.CreerClientAsync(c, ct); }
    private static Task<long> ValideSite(SiteCreation c, ClientService s, CancellationToken ct) { c.Valider(); return s.CreerSiteAsync(c, ct); }
    private static Task<long> ValideEq(EquipementCreation c, ClientService s, CancellationToken ct) { c.Valider(); return s.CreerEquipementAsync(c, ct); }
}
