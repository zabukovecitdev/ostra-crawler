using Ostra.Crawler.Core.Directives;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Core.Parsing;

public sealed class ParsePageHandler(
    IContentStore contentStore,
    IPageParser parser,
    IParseBacklog queue,
    PageContextFactory contexts,
    PagePolicyEvaluator policies)
{
    public async Task Handle(FetchToParse fetch, CancellationToken ct)
    {
        var context = contexts.Create(fetch, await Parse(fetch, ct));
        var policy = policies.Evaluate(context);
        var page = context.Page with { Canonical = context.Canonical is { } canonical ? LinkResolver.Normalize(canonical) ?? string.Empty : string.Empty };
        await queue.Complete(fetch, new ParseResult(page, policy), ct);
    }

    private async Task<ParsedPage> Parse(FetchToParse fetch, CancellationToken ct)
    {
        await using var content = await contentStore.Load(fetch.ObjectName, ct);
        return parser.Parse(content, fetch.ContentType);
    }
}
