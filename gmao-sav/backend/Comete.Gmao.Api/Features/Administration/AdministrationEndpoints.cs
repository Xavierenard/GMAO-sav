using Comete.Gmao.Api.Auth;

namespace Comete.Gmao.Api.Features.Administration;

public static class AdministrationEndpoints
{
    public static void MapAdministrationEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api").WithTags("Administration");

        // Qui suis-je : sert à l'interface pour n'afficher que les menus utiles
        g.MapGet("/moi", (AdministrationService s, CancellationToken ct) => s.MoiAsync(ct)).RequireAuthorization(Policies.Lecture);

        var a = g.MapGroup("").RequireAuthorization(Policies.Administration);
        a.MapGet("/utilisateurs", (AdministrationService s, CancellationToken ct) => s.UtilisateursAsync(ct));
        a.MapPost("/utilisateurs", async (UtilisateurSaisie u, AdministrationService s, CancellationToken ct) =>
            Results.Created("/api/utilisateurs", new { id = await s.CreerUtilisateurAsync(u, ct) }));
        a.MapPut("/utilisateurs/{id:long}", async (long id, UtilisateurSaisie u, AdministrationService s, CancellationToken ct) =>
        { await s.ModifierUtilisateurAsync(id, u, ct); return Results.NoContent(); });

        a.MapGet("/audit", (string? table, long? utilisateurId, DateTime? du, DateTime? au, AdministrationService s, CancellationToken ct)
            => s.JournalAsync(table, utilisateurId, du, au, ct));

        a.MapGet("/conformite/clients-inactifs", (int? mois, AdministrationService s, CancellationToken ct) => s.ClientsInactifsAsync(mois ?? 36, ct));
        a.MapPost("/clients/{id:long}/anonymisation", async (long id, AdministrationService s, CancellationToken ct) =>
        { await s.AnonymiserClientAsync(id, ct); return Results.NoContent(); });
    }
}
