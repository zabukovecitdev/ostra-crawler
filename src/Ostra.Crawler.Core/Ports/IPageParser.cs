using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Ports;

public interface IPageParser
{
    ParsedPage Parse(Stream content, string? contentType);
}
