using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Tests.Fakes;

public sealed class FakePageParser(ParsedPage page) : IPageParser
{
    public ParsedPage Parse(Stream content, string? contentType) => page;
}
