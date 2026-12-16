namespace Ostra.Crawler.Core.Domain;

public sealed record MetaTag(string Name, string Content, bool HttpEquiv = false);
