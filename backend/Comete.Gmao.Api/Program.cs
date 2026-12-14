using Comete.Gmao.Api;
using Comete.Gmao.Api.Audit;
using Comete.Gmao.Api.Auth;
using Comete.Gmao.Api.Features.Clients;
using Comete.Gmao.Api.Features.Tickets;
using Comete.Gmao.Api.Notifications;
using Comete.Gmao.Api.Sla;
using Dapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Colonnes snake_case (PostgreSQL) -> propriétés PascalCase (C#)
DefaultTypeMap.MatchNamesWithUnderscores = true;

// MODE ESSAI : uniquement en développement ET si « Essai:Actif » = true. Jamais en production.
var modeEssai = builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Essai:Actif");

if (modeEssai)
{
    builder.Services.AddAuthentication(EssaiAuthHandler.Schema)
        .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, EssaiAuthHandler>(EssaiAuthHandler.Schema, _ => { });
}
else
{
    // Authentification Microsoft Entra ID (SSO + MFA gérés par Entra)
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));
}

// Rôles = ceux de la table utilisateur (voir RolesDepuisBase) : l'administrateur les gère dans l'application (§3)
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy(Policies.Lecture, p => p.RequireRole(Roles.Tous));
    o.AddPolicy(Policies.SaisieSav, p => p.RequireRole(Roles.Administrateur, Roles.ResponsableSav, Roles.AssistanteSav));
    o.AddPolicy(Policies.Qualification, p => p.RequireRole(Roles.Administrateur, Roles.ResponsableSav));
    // La marge et les déboursés ne sont pas visibles des techniciens
    o.AddPolicy(Policies.Marge, p => p.RequireRole(Roles.Administrateur, Roles.ResponsableSav, Roles.AssistanteSav, Roles.Direction));
    o.AddPolicy(Policies.Terrain, p => p.RequireRole(Roles.Administrateur, Roles.ResponsableSav, Roles.Technicien));
    o.AddPolicy(Policies.Administration, p => p.RequireRole(Roles.Administrateur));
});

builder.Services.AddSingleton(_ =>
    new NpgsqlDataSourceBuilder(builder.Configuration.GetConnectionString("Gmao")).Build());

builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddTransient<Microsoft.AspNetCore.Authentication.IClaimsTransformation, Comete.Gmao.Api.Auth.RolesDepuisBase>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddHttpClient();
builder.Services.Configure<SlaOptions>(builder.Configuration.GetSection("Sla"));
builder.Services.AddSingleton<SlaCalculator>();
builder.Services.AddScoped<TicketService>();
builder.Services.AddScoped<ClientService>();
builder.Services.AddScoped<Comete.Gmao.Api.Features.Devis.DevisService>();
builder.Services.AddScoped<Comete.Gmao.Api.Features.Administration.AdministrationService>();
builder.Services.AddScoped<Comete.Gmao.Api.Features.Pilotage.PilotageService>();
builder.Services.AddScoped<Comete.Gmao.Api.Features.Interventions.InterventionService>();
builder.Services.AddSingleton<Comete.Gmao.Api.Stockage.IFileStore, Comete.Gmao.Api.Stockage.LocalFileStore>();
builder.Services.AddSingleton<INotifier, LogNotifier>();
builder.Services.Configure<Comete.Gmao.Api.Notifications.MailOptions>(builder.Configuration.GetSection("Mail"));
builder.Services.AddSingleton<Comete.Gmao.Api.Notifications.IMailSender, Comete.Gmao.Api.Notifications.GraphMailSender>();

builder.Services.AddExceptionHandler<ErreursHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(o => o.AddPolicy("front", p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler();
app.UseCors("front");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new { statut = "ok" })).AllowAnonymous();

if (modeEssai)
{
    // Liste des comptes de démonstration pour le sélecteur de la page d'essai
    app.MapGet("/api/essai/utilisateurs", async (NpgsqlDataSource db) =>
    {
        await using var cn = await db.OpenConnectionAsync();
        var liste = await cn.QueryAsync<EssaiUtilisateur>(
            "select email, trim(coalesce(prenom, '') || ' ' || nom) as libelle, role::text as role from utilisateur where actif order by role, nom, prenom");
        return Results.Ok(liste);
    }).AllowAnonymous();
}
app.MapClientEndpoints();
app.MapTicketEndpoints();
Comete.Gmao.Api.Features.Devis.DevisEndpoints.MapDevisEndpoints(app);
Comete.Gmao.Api.Features.Administration.AdministrationEndpoints.MapAdministrationEndpoints(app);
Comete.Gmao.Api.Features.Pilotage.PilotageEndpoints.MapPilotageEndpoints(app);
Comete.Gmao.Api.Features.Interventions.InterventionEndpoints.MapInterventionEndpoints(app);

app.Run();
