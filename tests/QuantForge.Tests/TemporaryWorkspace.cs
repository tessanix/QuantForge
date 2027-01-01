namespace QuantForge.Tests;

/// <summary>Répertoire isolé par test, supprimé à la fin de son exécution.</summary>
internal sealed class TemporaryWorkspace(string prefix) : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory(prefix);

    public string PathFor(string name) => Path.Combine(_root.FullName, name);
    public void Dispose() => _root.Delete(recursive: true);
}
