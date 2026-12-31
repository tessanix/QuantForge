using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using QuantForge.Infrastructure;
using Xunit;

namespace QuantForge.Tests;

public sealed class ExperimentManifestSessionTests
{
    [Fact]
    public void CapturesInputsAndExactReportWithoutOverwriting()
    {
        var root = Path.Combine(Path.GetTempPath(), "qf-manifest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var input = Path.Combine(root, "input.json");
            var output = Path.Combine(root, "manifest.json");
            File.WriteAllText(input, "initial");
            var session = ExperimentManifestSession.Start(new Dictionary<string, string> { ["configuration"] = input });
            var bytes = Encoding.UTF8.GetBytes("{\"ok\":true}\n");
            var result = session.WriteNew(output, "diagnostic", bytes);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), result.ReportSha256);
            using var json = JsonDocument.Parse(File.ReadAllBytes(output));
            Assert.Equal("diagnostic", json.RootElement.GetProperty("experiment").GetString());
            Assert.Throws<IOException>(() => session.WriteNew(output, "diagnostic", bytes));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void RejectsChangedInputsBeforeCreatingManifest()
    {
        var root = Path.Combine(Path.GetTempPath(), "qf-manifest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var input = Path.Combine(root, "input.json");
            var output = Path.Combine(root, "manifest.json");
            File.WriteAllText(input, "initial");
            var session = ExperimentManifestSession.Start(new Dictionary<string, string> { ["configuration"] = input });
            File.WriteAllText(input, "changed");
            Assert.Throws<InvalidDataException>(() => session.WriteNew(output, "diagnostic", []));
            Assert.False(File.Exists(output));
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
