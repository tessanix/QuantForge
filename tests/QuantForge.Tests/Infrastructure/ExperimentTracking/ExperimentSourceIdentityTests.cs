using System.Text;
using System.Text.Json;
using QuantForge.Infrastructure;
using Xunit;

namespace QuantForge.Tests;

public sealed class ExperimentSourceIdentityTests
{
    [Fact]
    public void IdentityCoversUntrackedSourcesAndDetectsAdditionsAndModifications()
    {
        using var sample = new Sample();
        var first = ExperimentSourceIdentity.Capture(sample.Root, sample.Protocol);
        var second = ExperimentSourceIdentity.Capture(sample.Root, sample.Protocol);
        Assert.Equal(first.SourceSha256, second.SourceSha256);
        Assert.Contains(first.Files, file => file.Path == "src/App/Local.cs");
        Assert.DoesNotContain(first.Files, file => file.Path.Contains("/obj/", StringComparison.Ordinal));
        File.WriteAllText(Path.Combine(sample.Root, "src", "App", "New.cs"), "new source");
        Assert.Throws<InvalidDataException>(() => ExperimentSourceIdentity.Verify(first));
        File.Delete(Path.Combine(sample.Root, "src", "App", "New.cs"));
        ExperimentSourceIdentity.Verify(first);
        File.WriteAllText(Path.Combine(sample.Root, "src", "App", "Local.cs"), "changed");
        Assert.Throws<InvalidDataException>(() => ExperimentSourceIdentity.Verify(first));
    }

    [Fact]
    public void ProtocolAndRootBuildChangesAreDetected()
    {
        using var sample = new Sample();
        var first = ExperimentSourceIdentity.Capture(sample.Root, sample.Protocol);
        File.WriteAllText(sample.Protocol, "changed");
        Assert.Throws<InvalidDataException>(() => ExperimentSourceIdentity.Verify(first));
        var second = ExperimentSourceIdentity.Capture(sample.Root, sample.Protocol);
        File.WriteAllText(Path.Combine(sample.Root, "Directory.Build.targets"), "new target");
        Assert.Throws<InvalidDataException>(() => ExperimentSourceIdentity.Verify(second));
    }

    [Fact]
    public void ManifestIncludesExplicitIdentityAndMetadataAndRejectsLateChanges()
    {
        using var sample = new Sample();
        var identity = ExperimentSourceIdentity.Capture(sample.Root, sample.Protocol);
        var input = Path.Combine(sample.Root, "input.json");
        File.WriteAllText(input, "{}");
        var session = ExperimentManifestSession.Start(new Dictionary<string, string> { ["input"] = input }, identity);
        var target = Path.Combine(sample.Root, "manifest.json");
        session.WriteNew(target, "example", Encoding.UTF8.GetBytes("{}"), new Dictionary<string, string> { ["symbol"] = "AAPL" });
        using var doc = JsonDocument.Parse(File.ReadAllText(target));
        Assert.Equal("AAPL", doc.RootElement.GetProperty("metadata").GetProperty("symbol").GetString());
        Assert.Equal(identity.SourceSha256, doc.RootElement.GetProperty("sourceIdentity").GetProperty("sourceSha256").GetString());
        var second = ExperimentManifestSession.Start(new Dictionary<string, string> { ["input"] = input }, identity);
        File.WriteAllText(sample.Protocol, "modified");
        var refused = Path.Combine(sample.Root, "refused.json");
        Assert.Throws<InvalidDataException>(() => second.WriteNew(refused, "example", []));
        Assert.False(File.Exists(refused));
    }

    private sealed class Sample : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "qf-source-" + Guid.NewGuid().ToString("N"));
        public string Protocol => Path.Combine(Root, "protocol.md");

        public Sample()
        {
            Directory.CreateDirectory(Path.Combine(Root, "src", "App", "obj"));
            foreach (var name in new[] { "Directory.Build.props", "global.json", "QuantForge.slnx", "protocol.md" })
                File.WriteAllText(Path.Combine(Root, name), name);
            File.WriteAllText(Path.Combine(Root, "src", "App", "Local.cs"), "local untracked");
            File.WriteAllText(Path.Combine(Root, "src", "App", "obj", "Generated.cs"), "ignored build output");
        }

        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
