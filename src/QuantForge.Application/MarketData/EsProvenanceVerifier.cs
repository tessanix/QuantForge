using QuantForge.Backtesting;
using QuantForge.Infrastructure.MarketData;
using static QuantForge.Application.ExplorationSupport;

namespace QuantForge.Application;

public static class EsProvenanceVerifier
{
    public static EsOhlcvProvenanceResult Verify(
        string data,
        string calendar,
        string rolls,
        string statusManifest,
        string normalizedDirectory,
        string rawDirectory
    ) {
        var sessions = Load<EsReplaySession[]>(calendar);
        var segments = Load<FuturesContractSegment[]>(rolls);
        _ = new FuturesRollSchedule(segments);
        var status = Load<EsStatusEvidenceManifest>(statusManifest);
        return EsOhlcvProvenance.ValidateAndRead(data, normalizedDirectory, rawDirectory, sessions,
            segments.Select(segment => new EsOhlcvContractSegment(segment.ContractId, segment.StartUtc, segment.EndUtc)).ToArray(), status);
    }
}
