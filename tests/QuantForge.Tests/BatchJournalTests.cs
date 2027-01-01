using System.Text.Json;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.Reporting;
using Xunit;

namespace QuantForge.Tests;

public sealed class BatchJournalTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("qf-journal-");
    private static readonly JournalPlan _plan = new("plan", "explore-orb", "Summary", false, 3, "inputs");
    private static readonly JournalBatch _first = new("batch-a", 1, ["t1", "t2"]);
    private static readonly JournalBatch _last = new("batch-b", 3, ["t3"]);
    private static readonly ExperimentFileFingerprint _protocol = new("protocol", "synthetic.md", 1, "protocol-hash");
    private static readonly ExperimentSourceSnapshot _source = new("synthetic", _protocol, [], "source-hash");

    private string Root => _root.FullName;
    public void Dispose() => _root.Delete(recursive: true);

    private static CampaignJob Job(int ordinal, string detail = "Summary")
    {
        var parameters = JsonSerializer.SerializeToElement(new
        {
            trial = new
            {
                version = "qf.trial.v1",
                batchId = ordinal == 3 ? _last.BatchId : _first.BatchId,
                key = new { ordinal, trialId = $"t{ordinal}" }
            }
        });
        var metrics = new ReportMetrics("ORB", "synthetic", null, null, null, 2, 0,
            0, 0, 0, null, false, true, null);
        return new($"case-{ordinal}", "Synthetic", _plan.Command, [metrics], null)
        {
            Arguments = [_plan.Command, "plan.json"],
            PlanManifest = new(_plan.PlanId, [_protocol], _source),
            Parameters = parameters,
            Detail = detail,
            Trace = detail == "Full" ? "trace"u8.ToArray() : null,
            Transactions = detail == "Trades" ? JsonSerializer.SerializeToElement(Array.Empty<int>()) : null
        };
    }

    private static async IAsyncEnumerable<CampaignJob> Jobs(params CampaignJob[] jobs)
    {
        await Task.Yield();
        foreach (var job in jobs) yield return job;
    }

    [Theory]
    [InlineData("Summary")]
    [InlineData("Trades")]
    [InlineData("Full")]
    public async Task ResumesAfterLotPublicationAndCanReadASealedJournalAgain(string detail)
    {
        var plan = _plan with { Detail = detail };
        var first = Job(1, detail);
        var second = Job(2, detail);
        var failure = Job(3, detail) with { Results = [], Error = "rejected", Trace = null, Transactions = null };
        using (var journal = new BatchJournal(Root, plan))
        {
            Assert.False(journal.Contains(_first));
            await journal.Publish(_first, Jobs(first, second));
            // Coupure avant lecture, donc avant l'ajout du lot au catalogue.
            Assert.Empty(Directory.GetFiles(Path.Combine(Root, "catalog")));
        }
        Directory.CreateDirectory(Path.Combine(Root, "batches", "ignored.partial-abc"));
        var attempts = Directory.CreateDirectory(Path.Combine(Root, "attempts"));
        await File.WriteAllTextAsync(Path.Combine(attempts.FullName, "00000001-start.jsonl"), "{}");
        using (var journal = new BatchJournal(Root, plan))
        {
            Assert.True(journal.Contains(_first));
            var jobs = journal.Read(_first).ToArray();
            Assert.Equal(2, jobs.Length);
            Assert.Equal(_source.SourceSha256, jobs[1].PlanManifest!.SourceIdentity!.SourceSha256);
            Assert.Equal(second.Trace, jobs[1].Trace);
            Assert.Equal(second.Transactions?.GetRawText(), jobs[1].Transactions?.GetRawText());
            Assert.Single(Directory.GetFiles(Path.Combine(Root, "catalog")));
            Assert.Throws<InvalidDataException>(() => journal.Complete());
            await journal.Publish(_last, Jobs(failure));
            Assert.Equal(failure.Error, Assert.Single(journal.Read(_last)).Error);
            journal.Complete();
        }
        var head = Path.Combine(Root, "catalog.json");
        var previous = await File.ReadAllBytesAsync(head);
        using var resumed = new BatchJournal(Root, plan);
        Assert.Throws<InvalidDataException>(() => resumed.Complete());
        Assert.Equal(2, resumed.Read(_first).Count());
        Assert.Equal("rejected", Assert.Single(resumed.Read(_last)).Error);
        resumed.Complete();
        Assert.Equal(previous, await File.ReadAllBytesAsync(head));
        using var catalog = JsonDocument.Parse(previous);
        Assert.True(catalog.RootElement.GetProperty("sealed").GetBoolean());
        Assert.Equal(1, catalog.RootElement.GetProperty("failed").GetInt64());
    }

    [Fact]
    public async Task RecalculatesAnUnpublishedBatchButRejectsLossAfterPublication()
    {
        using (var journal = new BatchJournal(Root, _plan))
            await Assert.ThrowsAsync<InvalidDataException>(() => journal.Publish(_first, Jobs(Job(1))));
        using (var journal = new BatchJournal(Root, _plan))
        {
            Assert.False(journal.Contains(_first));
            await journal.Publish(_first, Jobs(Job(1), Job(2)));
            Assert.Equal(2, journal.Read(_first).Count());
        }
        var directory = Assert.Single(Directory.GetDirectories(Path.Combine(Root, "batches")));
        Directory.Move(directory, Path.Combine(Root, "missing"));
        Assert.Throws<InvalidDataException>(() => new BatchJournal(Root, _plan));
    }

    [Fact]
    public async Task ResumesIncompleteTrialsWithoutDemandingUnavailableSeriesOrTrace()
    {
        var plan = _plan with { Detail = "Full", IncludeSessions = true, Count = 1 };
        var batch = _first with { TrialIds = ["t1"] };
        var job = Job(1, "Full");
        var metrics = job.Results.Single() with { Complete = false, NetUsd = null, StopReason = "gap" };
        using var journal = new BatchJournal(Root, plan);
        await Assert.ThrowsAsync<InvalidDataException>(() => journal.Publish(batch, Jobs(job)));
        await journal.Publish(batch, Jobs(job with { Results = [metrics], Trace = null }));
        var restored = Assert.Single(journal.Read(batch));
        Assert.Equal(metrics, Assert.Single(restored.Results));
        journal.Complete();
    }

    [Fact]
    public void RefusesConcurrentWritersForeignDirectoryAndChangedPlans()
    {
        var foreign = Directory.CreateDirectory(Path.Combine(Root, "foreign"));
        File.WriteAllText(Path.Combine(foreign.FullName, "note.txt"), "keep");
        Assert.Throws<InvalidDataException>(() => new BatchJournal(foreign.FullName, _plan));
        var owned = Path.Combine(Root, "owned");
        using (var journal = new BatchJournal(owned, _plan))
            Assert.Throws<IOException>(() => new BatchJournal(owned, _plan));
        foreach (var other in new[]
        {
            _plan with { PlanId = "other" }, _plan with { InputsId = "new-source" },
            _plan with { Detail = "Full" }, _plan with { IncludeSessions = true },
            _plan with { Count = 2 }, _plan with { Command = "explore-ict" }
        })
            Assert.Throws<InvalidDataException>(() => new BatchJournal(owned, other));
        using var reopened = new BatchJournal(owned, _plan);
        Assert.False(reopened.Contains(_first));
    }

    [Fact]
    public async Task RejectsMissingExtraReorderedOrDuplicateTrialsAndNeverCountsAPartialRead()
    {
        using var journal = new BatchJournal(Root, _plan);
        Assert.Throws<InvalidDataException>(() => journal.Contains(_last));
        Assert.Throws<InvalidDataException>(() => journal.Contains(_first with { TrialIds = ["x", "x"] }));
        await Assert.ThrowsAsync<InvalidDataException>(() => journal.Publish(_first, Jobs(Job(1))));
        await Assert.ThrowsAsync<InvalidDataException>(() => journal.Publish(_first, Jobs(Job(2), Job(1))));
        await Assert.ThrowsAsync<InvalidDataException>(() => journal.Publish(_first, Jobs(Job(1), Job(2), Job(3))));
        await Assert.ThrowsAsync<InvalidDataException>(() => journal.Publish(_first, Jobs(Job(1, "Full"), Job(2))));
        await journal.Publish(_first, Jobs(Job(1), Job(2)));
        await Assert.ThrowsAsync<IOException>(() => journal.Publish(_first, Jobs(Job(1), Job(2))));
        Assert.Throws<InvalidDataException>(() => journal.Read(_first with { TrialIds = ["t1", "other"] }).ToArray());
        Assert.Equal("case-1", journal.Read(_first).First().Id);
        Assert.True(journal.Contains(_first));
        Assert.Equal(2, journal.Read(_first).Count());
        Assert.Throws<InvalidDataException>(() => journal.Contains(_first));
    }

    [Theory]
    [InlineData("runs.jsonl.gz")]
    [InlineData("evidence.jsonl.gz")]
    [InlineData("campaign.json")]
    [InlineData("index.json")]
    [InlineData("catalog-entry")]
    [InlineData("catalog.json")]
    public async Task RejectsCorruptedFilesAndChangedCatalogueEntries(string name)
    {
        using (var journal = new BatchJournal(Root, _plan))
        {
            await journal.Publish(_first, Jobs(Job(1), Job(2)));
            Assert.Equal(2, journal.Read(_first).Count());
        }
        var directory = Assert.Single(Directory.GetDirectories(Path.Combine(Root, "batches")));
        var path = name switch
        {
            "catalog-entry" => Assert.Single(Directory.GetFiles(Path.Combine(Root, "catalog"))),
            "catalog.json" => Path.Combine(Root, name),
            _ => Path.Combine(directory, name)
        };
        if (name is "catalog-entry" or "catalog.json")
        {
            var text = await File.ReadAllTextAsync(path);
            await File.WriteAllTextAsync(path, text.Replace("\"jobs\":2", "\"jobs\":1", StringComparison.Ordinal));
        }
        else await File.AppendAllTextAsync(path, " ");
        Assert.Throws<InvalidDataException>(() =>
        {
            using var invalid = new BatchJournal(Root, _plan);
            _ = invalid.Read(_first).ToArray();
        });
    }
}
