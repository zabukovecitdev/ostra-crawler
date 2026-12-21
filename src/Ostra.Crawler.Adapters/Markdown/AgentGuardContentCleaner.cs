using AgentGuard.Core.Abstractions;
using AgentGuard.Core.Rules.Normalization;
using AgentGuard.Core.Rules.Retrieval;
using AgentGuard.Core.Rules.ToolResult;
using FluentResults;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Adapters.Markdown;

public sealed class AgentGuardContentCleaner : IContentCleaner
{
    private const string SanitizationReplacement = "[FILTERED]";

    private readonly InputNormalizationRule normalization;
    private readonly RetrievalGuardrailRule retrieval;

    public AgentGuardContentCleaner()
        : this(CreateNormalization(), CreateRetrieval())
    {
    }

    internal AgentGuardContentCleaner(InputNormalizationRule normalization, RetrievalGuardrailRule retrieval)
    {
        this.normalization = normalization;
        this.retrieval = retrieval;
    }

    public async Task<Result<string>> Clean(string markdown, Uri pageUrl, CancellationToken ct)
    {
        var normalized = await normalization.EvaluateAsync(
            new GuardrailContext { Text = markdown, Phase = GuardrailPhase.Input },
            ct);
        var text = normalized.IsModified ? normalized.ModifiedText ?? markdown : markdown;

        var evaluation = retrieval.EvaluateChunks(
        [
            new RetrievedChunk { Content = text, Source = pageUrl.AbsoluteUri }
        ]);

        return Result.Ok(evaluation.ApprovedChunks is [{ Content: var cleaned }, ..]
            ? cleaned
            : SanitizationReplacement);
    }

    private static InputNormalizationRule CreateNormalization() => new(new InputNormalizationOptions
    {
        DecodeBase64 = false,
        DecodeHex = false,
        DetectReversedText = false,
        NormalizeUnicode = false,
        DecodeLeetspeak = false,
        StripInvisibleUnicode = true
    });

    private static RetrievalGuardrailRule CreateRetrieval() => new(new RetrievalGuardrailOptions
    {
        DetectPromptInjection = true,
        InjectionRiskLevel = ToolRiskLevel.Medium,
        DetectSecrets = false,
        DetectPII = false,
        Action = RetrievalFilterAction.Sanitize,
        SanitizationReplacement = SanitizationReplacement
    });
}
