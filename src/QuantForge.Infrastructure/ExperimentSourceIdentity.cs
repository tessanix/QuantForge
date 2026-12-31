using System.Security.Cryptography;
using System.Text;

namespace QuantForge.Infrastructure;

/// <summary>Empreinte d'un fichier source ; le chemin est relatif à la racine du dépôt.</summary>
public sealed record ExperimentSourceFile(string Path, long Length, string Sha256);

/// <summary>Identité locale déclarative ; elle ne prouve pas que le binaire provient de ces sources.</summary>
public sealed record ExperimentSourceSnapshot(
    string WorkspaceRoot,
    ExperimentFileFingerprint Protocol,
    IReadOnlyList<ExperimentSourceFile> Files,
    string SourceSha256
);

/// <summary>Identifie les sources locales explicites, y compris les fichiers non suivis.</summary>
public static class ExperimentSourceIdentity
{
    private static readonly HashSet<string> _extensions = new(StringComparer.OrdinalIgnoreCase)
        { ".cs", ".csproj", ".props", ".targets", ".resx" };
    private static readonly string[] _rootFiles = ["Directory.Build.props", "global.json", "QuantForge.slnx"];
    private static readonly string[] _optionalRootFiles = ["Directory.Build.targets", "Directory.Packages.props", "NuGet.Config"];

    public static ExperimentSourceSnapshot Capture(string workspaceRoot, string protocolPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(protocolPath);
        var root = Path.GetFullPath(workspaceRoot);
        var sourceRoot = Path.Combine(root, "src");
        if (!Directory.Exists(sourceRoot)) throw new DirectoryNotFoundException("Répertoire source absent.");
        var files = new List<string>();
        foreach (var name in _rootFiles)
        {
            var file = Path.Combine(root, name);
            if (!File.Exists(file)) throw new FileNotFoundException("Fichier de construction absent.", file);
            RejectLink(file);
            files.Add(file);
        }
        foreach (var name in _optionalRootFiles)
        {
            var file = Path.Combine(root, name);
            if (!File.Exists(file)) continue;
            RejectLink(file);
            files.Add(file);
        }
        var directories = new Stack<string>();
        RejectLink(sourceRoot);
        directories.Push(sourceRoot);
        while (directories.TryPop(out var directory))
        {
            foreach (var child in Directory.EnumerateDirectories(directory))
            {
                var name = Path.GetFileName(child);
                if (name.Equals("bin", StringComparison.OrdinalIgnoreCase) || name.Equals("obj", StringComparison.OrdinalIgnoreCase)) continue;
                RejectLink(child);
                directories.Push(child);
            }
            foreach (var file in Directory.EnumerateFiles(directory))
            {
                if (!_extensions.Contains(Path.GetExtension(file))) continue;
                RejectLink(file);
                files.Add(file);
            }
        }
        var inputs = files.ToDictionary(file => Path.GetRelativePath(root, file).Replace('\\', '/'), file => file, StringComparer.Ordinal);
        if (inputs.Keys.Any(key => key.IndexOfAny(['\n', '\r', '\t']) >= 0))
            throw new InvalidDataException("Chemin source incompatible avec l'identité canonique.");
        var captured = ExperimentFileManifest.Capture(inputs)
            .Select(item => new ExperimentSourceFile(item.Role, item.Length, item.Sha256)).ToArray();
        var canonical = string.Join("\n", captured.Select(item => $"{item.Path}\t{item.Length}\t{item.Sha256}"));
        var sourceSha = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
        var protocol = ExperimentFileManifest.Capture(new Dictionary<string, string> { ["protocol"] = protocolPath }).Single();
        return new(root, protocol, captured, sourceSha);
    }

    public static void Verify(ExperimentSourceSnapshot expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        var actual = Capture(expected.WorkspaceRoot, expected.Protocol.Path);
        if (actual.SourceSha256 != expected.SourceSha256 || !actual.Files.SequenceEqual(expected.Files) ||
            actual.Protocol != expected.Protocol)
            throw new InvalidDataException("Sources ou protocole modifiés pendant l'expérience.");
    }

    private static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Lien symbolique non pris en charge dans l'inventaire des sources.");
    }
}
