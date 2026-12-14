namespace Comete.Gmao.Api.Auth;

/// <summary>Noms des rôles de l'application (l'attribution se fait dans la table utilisateur).</summary>
public static class Roles
{
    public const string Administrateur = "Administrateur";
    public const string ResponsableSav = "ResponsableSAV";
    public const string AssistanteSav = "AssistanteSAV";
    public const string Technicien = "Technicien";
    public const string Direction = "Direction";

    public static readonly string[] Tous = [Administrateur, ResponsableSav, AssistanteSav, Technicien, Direction];
}

public static class Policies
{
    public const string Lecture = "Lecture";
    public const string SaisieSav = "SaisieSav";
    public const string Qualification = "Qualification";
    public const string Administration = "Administration";
    public const string Marge = "Marge";
    public const string Terrain = "Terrain";
}
