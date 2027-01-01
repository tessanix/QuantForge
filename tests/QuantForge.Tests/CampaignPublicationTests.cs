using QuantForge.Infrastructure.Reporting;
using Xunit;

namespace QuantForge.Tests;

public sealed class CampaignPublicationTests
{
    [Fact]
    public async Task TemporaryWindowsLockDelaysPublicationWithoutRepeatingTheJob()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var temp = new TemporaryWorkspace("qf-publication-");
        var target = temp.PathFor("campaign");
        FileStream? reader = null;
        var calls = 0;
        Task<CampaignSummary> publication;
        try
        {
            publication = CampaignStore.WriteNew(target, SingleJob(() =>
            {
                calls++;
                var staging = Directory.EnumerateDirectories(temp.PathFor(""), "campaign.partial-*").Single();
                reader = new FileStream(Path.Combine(staging, "lock"), FileMode.CreateNew,
                    FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            }));
            Assert.NotNull(reader);
            Assert.False(Directory.Exists(target));
        }
        finally
        {
            reader?.Dispose();
        }
        var result = await publication;
        Assert.Equal(1, calls);
        Assert.Equal(1, result.Rows);
        Assert.Equal("job", Assert.Single(CampaignStore.Read(target)).Id);
    }

    [Fact]
    public async Task DestinationCreatedByAnotherWriterIsPreserved()
    {
        using var temp = new TemporaryWorkspace("qf-publication-");
        var target = temp.PathFor("campaign");
        var path = Path.Combine(target, "campaign.json");
        await Assert.ThrowsAnyAsync<IOException>(() => CampaignStore.WriteNew(target, SingleJob(() =>
        {
            Directory.CreateDirectory(target);
            File.WriteAllText(path, "other");
        })));
        Assert.Equal("other", File.ReadAllText(path));
        Assert.Single(Directory.EnumerateDirectories(temp.PathFor(""), "campaign.partial-*"));
    }

    private static async IAsyncEnumerable<CampaignJob> SingleJob(Action beforePublication)
    {
        await Task.CompletedTask;
        yield return new("job", "Synthetic", "simulate", [], null, "Témoin");
        beforePublication();
    }
}
