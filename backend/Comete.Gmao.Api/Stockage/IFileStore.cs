namespace Comete.Gmao.Api.Stockage;

/// <summary>Stockage des fichiers (photos, signatures, PDF). En production : Azure Blob Storage (UE) à brancher ici.</summary>
public interface IFileStore
{
    /// <summary>Enregistre le fichier et renvoie son chemin logique (unique).</summary>
    Task<string> EnregistrerAsync(string dossier, string extension, Stream contenu, CancellationToken ct);
    Task<Stream> LireAsync(string chemin, CancellationToken ct);
}

/// <summary>Version développement : fichiers sur disque. À remplacer par AzureBlobFileStore avant la mise en production.</summary>
public sealed class LocalFileStore(IConfiguration cfg) : IFileStore
{
    private string Racine => Path.GetFullPath(cfg["Stockage:Dossier"] ?? "./donnees-fichiers");

    public async Task<string> EnregistrerAsync(string dossier, string extension, Stream contenu, CancellationToken ct)
    {
        var chemin = $"{dossier}/{DateTime.UtcNow:yyyy/MM}/{Guid.NewGuid():N}{extension}";
        var complet = Path.Combine(Racine, chemin);
        Directory.CreateDirectory(Path.GetDirectoryName(complet)!);
        await using var f = File.Create(complet);
        await contenu.CopyToAsync(f, ct);
        return chemin;
    }

    public Task<Stream> LireAsync(string chemin, CancellationToken ct)
    {
        var complet = Path.GetFullPath(Path.Combine(Racine, chemin));
        if (!complet.StartsWith(Racine, StringComparison.Ordinal)) throw new UnauthorizedAccessException("Chemin refusé.");
        return Task.FromResult<Stream>(File.OpenRead(complet));
    }
}
