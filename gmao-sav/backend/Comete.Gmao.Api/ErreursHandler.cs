using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Comete.Gmao.Api;

/// <summary>Traduit les erreurs métier en réponses HTTP lisibles (ProblemDetails).</summary>
public sealed class ErreursHandler(ILogger<ErreursHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception ex, CancellationToken ct)
    {
        var (statut, titre) = ex switch
        {
            Npgsql.PostgresException { SqlState: "23505" } => (StatusCodes.Status409Conflict, "Doublon"),
            Npgsql.PostgresException { SqlState: "23503" } => (StatusCodes.Status409Conflict, "Donnée liée introuvable ou utilisée"),
            Npgsql.PostgresException { SqlState: "23514" } => (StatusCodes.Status400BadRequest, "Données invalides"),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "Accès refusé"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Introuvable"),
            ArgumentException => (StatusCodes.Status400BadRequest, "Données invalides"),
            InvalidOperationException => (StatusCodes.Status409Conflict, "Opération impossible"),
            _ => (StatusCodes.Status500InternalServerError, "Erreur interne")
        };

        if (statut == StatusCodes.Status500InternalServerError)
            logger.LogError(ex, "Erreur non gérée");

        http.Response.StatusCode = statut;
        await http.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = statut,
            Title = titre,
            Detail = statut == StatusCodes.Status500InternalServerError ? null : Message(ex)
        }, ct);
        return true;
    }

    // Messages lisibles pour les erreurs de contrainte de la base (jamais le texte SQL brut)
    private static string Message(Exception ex) => ex switch
    {
        Npgsql.PostgresException { SqlState: "23505" } => "Cette valeur existe déjà (code, référence ou libellé en doublon).",
        Npgsql.PostgresException { SqlState: "23503" } => "Un élément lié n'existe pas ou est encore utilisé.",
        Npgsql.PostgresException { SqlState: "23514" } => "Une valeur est hors des limites autorisées (durée négative, par exemple).",
        _ => ex.Message
    };
}
