using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuantForge.Infrastructure.Reporting;

public sealed record JournalPlan(
    string PlanId,
    string Command,
    string Detail,
    bool IncludeSessions,
    long Count,
    string InputsId);

public sealed record JournalBatch(string BatchId, long First, IReadOnlyList<string> TrialIds);

/// <summary>
/// Un coordinateur exclusif rejoue le plan dans l'ordre. Seul un lot entièrement publié est réutilisable.
/// Le catalogue contient un fichier immuable par lot et une tête atomique de taille constante.
/// </summary>
public sealed partial class BatchJournal : IDisposable
{
    private const string Version = "qf.journal.v1";
    private const string Pending = ".partial-";
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private sealed record Link(long Ordinal, string TrialId, int Job, int Index);
    private sealed record BatchIndex(JournalPlan Plan, string BatchId, string CampaignSha256, Link[] Trials);
    private sealed record Entry(
        long First,
        long Last,
        string BatchId,
        string IndexSha256,
        string CampaignSha256,
        CampaignSummary Summary);

    private sealed record Catalog(
        string Version,
        JournalPlan Plan,
        long Batches = 0,
        long Jobs = 0,
        long Complete = 0,
        long NoTrades = 0,
        long Incomplete = 0,
        long Failed = 0,
        string Digest = "",
        bool Sealed = false
    ) {
        public Catalog Append(Entry item)
        {
            var summary = item.Summary;
            return this with
            {
                Batches = Batches + 1,
                Jobs = checked(Jobs + summary.Jobs),
                Complete = checked(Complete + summary.Complete),
                NoTrades = checked(NoTrades + summary.NoTrades),
                Incomplete = checked(Incomplete + summary.Incomplete),
                Failed = checked(Failed + summary.Failed),
                Digest = Convert.ToHexStringLower(SHA256.HashData(
                    JsonSerializer.SerializeToUtf8Bytes(new { Digest, item }, _json)))
            };
        }
    }

    private readonly string _root;
    private readonly string _batches;
    private readonly string _catalog;
    private readonly string _head;
    private readonly FileStream _lock;
    private readonly JournalPlan _plan;
    private Catalog _committed;
    private Catalog _read;

    public BatchJournal(string directory, JournalPlan plan)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Count <= 0 || string.IsNullOrWhiteSpace(plan.PlanId) || string.IsNullOrWhiteSpace(plan.InputsId) ||
            string.IsNullOrWhiteSpace(plan.Command) || plan.Detail is not ("Summary" or "Trades" or "Full"))
            throw new InvalidDataException("Plan du journal invalide.");
        _plan = plan;
        _read = new(Version, plan);
        _root = Directory.CreateDirectory(directory).FullName;
        _batches = Path.Combine(_root, "batches");
        _catalog = Path.Combine(_root, "catalog");
        _head = Path.Combine(_root, "catalog.json");
        if (!File.Exists(_head) && Directory.EnumerateFileSystemEntries(_root).Any())
            throw new InvalidDataException("Un nouveau journal exige un répertoire vide.");

        _lock = new FileStream(Path.Combine(_root, "journal.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        try
        {
            if (!File.Exists(_head)) AtomicWrite(_head, _read, false);
            _committed = Load<Catalog>(_head);
            if (_committed.Version != Version || _committed.Plan != plan)
                throw new InvalidDataException("Plan, sources, entrées ou niveau de détail incompatibles avec la reprise.");
            Directory.CreateDirectory(_batches);
            Directory.CreateDirectory(_catalog);
            CheckCatalog();
        }
        catch
        {
            _lock.Dispose();
            throw;
        }
    }

    public void Dispose() => _lock.Dispose();

    private static string Name(long first) => first.ToString("D19", CultureInfo.InvariantCulture);
    private string DirectoryFor(long first) => Path.Combine(_batches, Name(first));
    private string EntryFor(long first) => Path.Combine(_catalog, Name(first) + ".json");

    private static T Load<T>(string path) where T : class
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, _json) ?? throw new InvalidDataException("Pièce du journal absente.");
    }

    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private static void AtomicWrite<T>(string path, T value, bool replace)
    {
        var temp = path + Pending + Guid.NewGuid().ToString("N");
        using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, value, _json);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temp, path, replace);
    }

    private IEnumerable<string> PublishedNames() => Directory.EnumerateDirectories(_batches)
        .Select(p => Path.GetFileName(p)).Where(n => !n.Contains(Pending, StringComparison.Ordinal));

    // Une coupure peut laisser un seul lot en avance sur la tête, avec ou sans son entrée de catalogue.
    // Les index détaillés et le contenu du lot seront vérifiés au passage de l'ordinal correspondant.
    private void CheckCatalog()
    {
        var prefix = new Catalog(Version, _plan);
        var entries = 0L;
        var published = PublishedNames().LongCount();
        while (prefix.Batches < published)
        {
            var first = checked(prefix.Jobs + 1);
            if (!Directory.Exists(DirectoryFor(first)))
                throw new InvalidDataException("Lots absents, chevauchants ou hors ordre.");
            var committed = prefix.Batches < _committed.Batches;
            if (!committed && (prefix.Batches > _committed.Batches || _committed.Sealed))
                throw new InvalidDataException("Lot excédentaire dans le journal.");
            var item = Describe(first, out _);
            if (File.Exists(EntryFor(first)))
            {
                entries++;
                if (Load<Entry>(EntryFor(first)) != item)
                    throw new InvalidDataException("Entrée de catalogue incompatible avec le lot.");
            }
            else if (committed) throw new InvalidDataException("Entrée de catalogue manquante.");
            prefix = prefix.Append(item);
            if (prefix.Batches == _committed.Batches && (prefix with { Sealed = _committed.Sealed }) != _committed)
                throw new InvalidDataException("Décompte ou empreinte du catalogue incohérent.");
        }
        if (_committed.Batches < 0 || _committed.Batches > prefix.Batches ||
            _committed.Batches == 0 && _committed != new Catalog(Version, _plan) ||
            _committed.Sealed && _committed.Jobs != _plan.Count ||
            Directory.EnumerateFiles(_catalog, "*.json").LongCount() != entries)
            throw new InvalidDataException("Catalogue incomplet ou lot référencé absent.");
    }

    private Entry Describe(long first, out BatchIndex index)
    {
        var directory = DirectoryFor(first);
        var indexPath = Path.Combine(directory, "index.json");
        var campaignPath = Path.Combine(directory, "campaign.json");
        index = Load<BatchIndex>(indexPath);
        var summary = Load<CampaignSummary>(campaignPath);
        if (index.Plan != _plan || index.Trials is not { Length: > 0 } ||
            summary.Jobs != index.Trials.Length || summary.Rows != summary.Jobs ||
            summary.Name != Name(first) || summary.Jobs > _plan.Count - first + 1 ||
            Hash(campaignPath) != index.CampaignSha256)
            throw new InvalidDataException("Index ou campagne du lot incompatible avec le journal.");
        return new(first, checked(first + (summary.Jobs - 1)), index.BatchId, Hash(indexPath), index.CampaignSha256, summary);
    }

    public bool Contains(JournalBatch batch)
    {
        ObjectDisposedException.ThrowIf(!_lock.CanRead, this);
        if (batch.First <= 0 || batch.First - 1 != _read.Jobs || _read.Sealed ||
            string.IsNullOrWhiteSpace(batch.BatchId) || batch.TrialIds is not { Count: > 0 } ||
            batch.TrialIds.Count > _plan.Count - _read.Jobs || batch.TrialIds.Any(string.IsNullOrWhiteSpace) ||
            batch.TrialIds.Distinct(StringComparer.Ordinal).Count() != batch.TrialIds.Count)
            throw new InvalidDataException("Lot du plan invalide, dupliqué ou non contigu.");
        if (Directory.Exists(DirectoryFor(batch.First))) return true;
        if (_read.Jobs < _committed.Jobs || File.Exists(EntryFor(batch.First)))
            throw new InvalidDataException("Lot référencé absent.");
        return false;
    }

    public async Task Publish(JournalBatch batch, IAsyncEnumerable<CampaignJob> jobs)
    {
        if (Contains(batch)) throw new IOException("Lot déjà publié.");
        var temp = Directory.CreateDirectory(Path.Combine(_root, Pending + Guid.NewGuid().ToString("N")));
        var staging = Path.Combine(temp.FullName, Name(batch.First));
        var links = batch.TrialIds.Select((id, i) => new Link(batch.First + i, id, i + 1, 1)).ToArray();
        await CampaignStore.WriteNew(staging, CheckedJobs());
        var index = new BatchIndex(_plan, batch.BatchId, Hash(Path.Combine(staging, "campaign.json")), links);
        AtomicWrite(Path.Combine(staging, "index.json"), index, false);
        await CampaignStore.PublishDirectory(staging, DirectoryFor(batch.First));
        temp.Delete();

        async IAsyncEnumerable<CampaignJob> CheckedJobs()
        {
            var position = 0;
            await foreach (var job in jobs)
            {
                if (position == links.Length) throw new InvalidDataException("Essai excédentaire.");
                CheckJob(job, batch.BatchId, links[position++]);
                yield return job;
            }
            if (position != links.Length) throw new InvalidDataException("Essai manquant.");
        }
    }

    public IEnumerable<CampaignJob> Read(JournalBatch batch)
    {
        if (!Contains(batch)) throw new InvalidDataException("Lot non publié.");
        var item = Describe(batch.First, out var index);
        var directory = DirectoryFor(batch.First);
        var entryPath = EntryFor(batch.First);
        var hasEntry = File.Exists(entryPath);
        if (item.BatchId != batch.BatchId || item.Summary.Jobs != batch.TrialIds.Count ||
            !hasEntry && _read.Batches < _committed.Batches ||
            hasEntry && Load<Entry>(entryPath) != item)
            throw new InvalidDataException("Lot publié incompatible avec le plan.");
        for (var i = 0; i < batch.TrialIds.Count; i++)
            if (index.Trials[i] != new Link(batch.First + i, batch.TrialIds[i], i + 1, 1))
                throw new InvalidDataException("Identifiant ou ordinal d'essai incompatible.");
        foreach (var job in Restore(directory, index)) yield return job;

        // N'avancer qu'après lecture intégrale, y compris les compteurs finaux de CampaignStore.
        _read = _read.Append(item);
        if (_read.Batches > _committed.Batches)
        {
            if (!File.Exists(entryPath)) AtomicWrite(entryPath, item, false);
            AtomicWrite(_head, _read, true);
            _committed = _read;
        }
        else if (_read.Batches == _committed.Batches && (_committed with { Sealed = false }) != _read)
            throw new InvalidDataException("Empreinte cumulée différente du catalogue.");
    }

    public void Complete()
    {
        ObjectDisposedException.ThrowIf(!_lock.CanRead, this);
        if (_read.Jobs != _plan.Count || _read.Batches != _committed.Batches ||
            PublishedNames().LongCount() != _read.Batches)
            throw new InvalidDataException("La lecture des lots ne couvre pas tout le plan.");
        if (!_committed.Sealed)
        {
            var completed = _read with { Sealed = true };
            AtomicWrite(_head, completed, true);
            _committed = completed;
        }
        _read = _committed;
    }
}
