using Comete.Gmao.Api.Auth;

namespace Comete.Gmao.Api.Features.Interventions;

public static class InterventionEndpoints
{
    public static void MapInterventionEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api").WithTags("Planning et terrain");

        // Planning (vue d'ensemble) : tous les profils en lecture, Administrateur/Responsable/Assistante en écriture
        g.MapGet("/techniciens", (InterventionService s, CancellationToken ct) => s.TechniciensAsync(ct)).RequireAuthorization(Policies.Lecture);
        g.MapGet("/planning", (DateTime du, DateTime au, InterventionService s, CancellationToken ct) => s.PlanningAsync(du, au, ct))
            .RequireAuthorization(Policies.Lecture);
        g.MapPost("/interventions", async (InterventionCreation d, InterventionService s, CancellationToken ct) =>
            Results.Created("/api/interventions", await s.PlanifierAsync(d, ct))).RequireAuthorization(Policies.SaisieSav);
        g.MapPost("/interventions/{id:long}/annulation", (long id, InterventionService s, CancellationToken ct) => s.AnnulerAsync(id, ct))
            .RequireAuthorization(Policies.SaisieSav);

        // Appli terrain
        var t = g.MapGroup("/interventions").RequireAuthorization(Policies.Terrain);
        t.MapGet("/mes", (InterventionService s, CancellationToken ct) => s.MesInterventionsAsync(ct));
        t.MapGet("/{id:long}", (long id, InterventionService s, CancellationToken ct) => s.LireAsync(id, ct));
        t.MapPost("/{id:long}/demarrage", (long id, Demarrage d, InterventionService s, CancellationToken ct) => s.DemarrerAsync(id, d, ct));
        t.MapPut("/{id:long}/pointage", (long id, Pointage p, InterventionService s, CancellationToken ct) => s.PointerAsync(id, p, ct));
        t.MapPost("/{id:long}/cloture", (long id, Cloture c, InterventionService s, CancellationToken ct) => s.ClotureAsync(id, c, ct));

        t.MapPost("/{id:long}/photos", async (long id, IFormFile fichier, DateTime? priseLe, InterventionService s, CancellationToken ct) =>
        {
            await using var flux = fichier.OpenReadStream();
            var photoId = await s.AjouterPhotoAsync(id, fichier.FileName, fichier.ContentType, flux, priseLe, ct);
            return Results.Created($"/api/interventions/{id}/photos/{photoId}", new { id = photoId });
        }).DisableAntiforgery();

        t.MapGet("/{id:long}/photos/{photoId:long}", async (long id, long photoId, InterventionService s, CancellationToken ct) =>
        {
            var (flux, mime) = await s.LirePhotoAsync(id, photoId, ct);
            return Results.File(flux, mime);
        });
    }
}
