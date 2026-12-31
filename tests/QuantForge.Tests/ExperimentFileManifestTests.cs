using QuantForge.Infrastructure;
using Xunit;

namespace QuantForge.Tests;

public sealed class ExperimentFileManifestTests
{
    [Fact]
    public void CaptureAndVerifyDetectsContentChanges()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "first");
            var manifest = ExperimentFileManifest.Capture(new Dictionary<string, string> { ["configuration"] = file });
            Assert.Single(manifest);
            ExperimentFileManifest.Verify(manifest);
            File.WriteAllText(file, "other");
            Assert.Throws<InvalidDataException>(() => ExperimentFileManifest.Verify(manifest));
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void RejectsDuplicatePathsAndMissingFiles()
    {
        var file = Path.GetTempFileName();
        try
        {
            Assert.Throws<ArgumentException>(() => ExperimentFileManifest.Capture(new Dictionary<string, string> { ["a"] = file, ["b"] = file }));
            File.Delete(file);
            Assert.Throws<FileNotFoundException>(() => ExperimentFileManifest.Capture(new Dictionary<string, string> { ["a"] = file }));
        }
        finally { File.Delete(file); }
    }
}
