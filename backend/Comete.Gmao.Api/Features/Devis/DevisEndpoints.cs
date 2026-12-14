using Comete.Gmao.Api.Auth;
using Comete.Gmao.Api.Notifications;

namespace Comete.Gmao.Api.Features.Devis;

public static class DevisEndpoints
{
    public static void MapDevisEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/devis").RequireAuthorization(Policies.Lecture).WithTags("Devis");

        g.MapGet("/", (string? statut, long? ticketId, DevisService s, CancellationToken ct) => s.ListerAsync(statut, ticketId, ct));
        g.MapGet("/{id:long}", (long id, DevisService s, CancellationToken ct) => s.LireAsync(id, ct));

        g.MapGet("/{id:long}/pdf", async (long id, DevisService s, CancellationToken ct) =>
        {
            var d = await s.LireAsync(id, ct);
            return Results.File(DevisPdf.Generer(d), "application/pdf", $"{d.Numero}.pdf");
        });

        g.MapPost("/", async (DevisCreation c, DevisService s, CancellationToken ct) =>
        {
            var d = await s.CreerAsync(c, ct);
            return Results.Created($"/api/devis/{d.Id}", d);
        }).RequireAuthorization(Policies.Qualification);

        g.MapPut("/{id:long}/lignes", (long id, DevisLignes l, DevisService s, CancellationToken ct) => s.RemplacerLignesAsync(id, l, ct))
            .RequireAuthorization(Policies.Qualification);

        // Envoi au client : mail Outlook avec le PDF en pièce jointe, puis devis figé.
        // Si le mail échoue, le devis reste en brouillon et l'erreur est tracée : on peut réessayer.
        g.MapPost("/{id:long}/envoi", async (long id, DevisEnvoi e, DevisService s, IMailSender mail, CancellationToken ct) =>
        {
            var d = await s.VerifierEnvoyableAsync(id, ct);
            var dest = (e.Destinataire ?? d.EmailClient)?.Trim();
            if (string.IsNullOrWhiteSpace(dest) || !dest.Contains('@'))
                throw new ArgumentException("Adresse e-mail du client manquante : renseignez-la dans la fiche client ou saisissez-la ici.");

            var corps = string.IsNullOrWhiteSpace(e.Message)
                ? $"Bonjour,\n\nVeuillez trouver ci-joint notre devis {d.Numero} d'un montant de {d.TotalTtc:N2} € TTC, valable {d.ValiditeJours} jours.\n\nCordialement,\nLe service SAV – COMETE-J.PARIS"
                : e.Message;
            try
            {
                await mail.EnvoyerAsync(dest, $"Devis {d.Numero} – COMETE-J.PARIS", corps,
                    new PieceJointe($"{d.Numero}.pdf", "application/pdf", DevisPdf.Generer(d)), ct);
            }
            catch (Exception ex)
            {
                await s.TracerMailAsync(id, dest, ex.Message, ct);
                throw;
            }
            await s.TracerMailAsync(id, dest, null, ct);
            return await s.MarquerEnvoyeAsync(id, ct);
        }).RequireAuthorization(Policies.Qualification);

        // Déboursés prévisionnels et marge : réservés aux profils autorisés, jamais dans le PDF client
        g.MapGet("/{id:long}/marge", (long id, DevisService s, CancellationToken ct) => s.MargeAsync(id, ct))
            .RequireAuthorization(Policies.Marge);
        g.MapPut("/{id:long}/debourses", (long id, List<DebourseSaisie> l, DevisService s, CancellationToken ct) => s.RemplacerDeboursesAsync(id, l, ct))
            .RequireAuthorization(Policies.Marge);

        g.MapPost("/{id:long}/decision", (long id, DevisDecision d, DevisService s, CancellationToken ct) => s.DecisionAsync(id, d, ct))
            .RequireAuthorization(Policies.SaisieSav);
    }
}
