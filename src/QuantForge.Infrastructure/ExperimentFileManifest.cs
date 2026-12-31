using System.Security.Cryptography;

namespace QuantForge.Infrastructure;

/// <summary>Empreinte d'un fichier fourni explicitement, sans garantie d'authenticité.</summary>
public sealed record ExperimentFileFingerprint(string Role, string Path, long Length, string Sha256);

/// <summary>Capture et vérifie les octets locaux associés à une expérience.</summary>
public static class ExperimentFileManifest
{
    public static IReadOnlyList<ExperimentFileFingerprint> Capture(IReadOnlyDictionary<string, string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (files.Count == 0) throw new ArgumentException("Fichiers de l'expérience absents.", nameof(files));
        var paths = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        var result = new List<ExperimentFileFingerprint>();
        foreach (var (role, path) in files.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(role) || string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Rôle ou chemin absent.", nameof(files));
            var fullPath = Path.GetFullPath(path);
            if (!paths.Add(fullPath)) throw new ArgumentException("Fichier déclaré plusieurs fois.", nameof(files));
            using var stream = File.OpenRead(fullPath);
            var length = stream.Length;
            var hash = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
            if (stream.Length != length) throw new IOException("Fichier modifié pendant le calcul de son empreinte.");
            result.Add(new(role, fullPath, length, hash));
        }
        return result;
    }

    public static void Verify(IReadOnlyList<ExperimentFileFingerprint> expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (expected.Count == 0 || expected.Any(item => item is null || string.IsNullOrWhiteSpace(item.Role) ||
            string.IsNullOrWhiteSpace(item.Path) || item.Length < 0 || item.Sha256 is null ||
            item.Sha256.Length != 64 || item.Sha256.Any(c => !Uri.IsHexDigit(c))) ||
            expected.Select(item => item.Role).Distinct(StringComparer.Ordinal).Count() != expected.Count)
            throw new ArgumentException("Manifeste de fichiers invalide.", nameof(expected));
        var actual = Capture(expected.ToDictionary(item => item.Role, item => item.Path, StringComparer.Ordinal));
        var byRole = expected.ToDictionary(item => item.Role, StringComparer.Ordinal);
        foreach (var item in actual)
        {
            var reference = byRole[item.Role];
            if (item.Length != reference.Length || !string.Equals(item.Sha256, reference.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Empreinte incorrecte : {item.Role}.");
        }
    }
}
