using Ostra.Crawler.Core.Directives;

namespace Ostra.Crawler.Core.Domain;

public sealed record ParseResult(ParsedPage Page, PagePolicy Policy);
