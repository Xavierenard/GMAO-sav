using Comete.Gmao.Api.Auth;

namespace Comete.Gmao.Api.Features.Tickets;

public static class TicketEndpoints
{
    public static void MapTicketEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/tickets").RequireAuthorization(Policies.Lecture).WithTags("Tickets");

        g.MapGet("/", (string? statut, string? priorite, TicketService s, CancellationToken ct)
            => s.ListerAsync(statut, priorite, ct));

        g.MapGet("/{id:long}", (long id, TicketService s, CancellationToken ct)
            => s.LireAsync(id, ct));

        g.MapGet("/{id:long}/historique", (long id, TicketService s, CancellationToken ct)
            => s.HistoriqueAsync(id, ct));

        g.MapPost("/", async (TicketCreation d, TicketService s, CancellationToken ct) =>
        {
            var t = await s.CreerAsync(d, ct);
            return Results.Created($"/api/tickets/{t.Id}", t);
        }).RequireAuthorization(Policies.SaisieSav);

        g.MapPut("/{id:long}/qualification", (long id, TicketQualification q, TicketService s, CancellationToken ct)
            => s.QualifierAsync(id, q, ct))
          .RequireAuthorization(Policies.Qualification);

        // Référentiel des types de panne (liste déroulante de qualification)
        app.MapGet("/api/types-panne", async (Npgsql.NpgsqlDataSource db, CancellationToken ct) =>
        {
            await using var cn = await db.OpenConnectionAsync(ct);
            return await Dapper.SqlMapper.QueryAsync<TypePanne>(cn,
                new Dapper.CommandDefinition("select id, libelle from type_panne where actif order by libelle", cancellationToken: ct));
        }).RequireAuthorization(Policies.Lecture).WithTags("Tickets");
    }
}

public sealed class TypePanne
{
    public long Id { get; init; }
    public string Libelle { get; init; } = "";
}
