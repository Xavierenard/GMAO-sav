using Comete.Gmao.Api.Auth;

namespace Comete.Gmao.Api.Features.Pilotage;

public static class PilotageEndpoints
{
    public static void MapPilotageEndpoints(this WebApplication app)
    {
        // Indicateurs visibles de tous les profils ; la marge prévisionnelle n'est ajoutée que pour ceux qui y ont droit (policy Marge)
        app.MapGet("/api/indicateurs", async (DateTime? du, DateTime? au, PilotageService s, CurrentUser user, CancellationToken ct) =>
        {
            var fin = au ?? DateTime.UtcNow;
            var debut = du ?? fin.AddDays(-30);
            var peutVoirMarge = user.EstDans(Roles.Administrateur, Roles.ResponsableSav, Roles.AssistanteSav, Roles.Direction);
            return await s.CalculerAsync(debut, fin, peutVoirMarge, ct);
        }).RequireAuthorization(Policies.Lecture).WithTags("Pilotage");
    }
}
