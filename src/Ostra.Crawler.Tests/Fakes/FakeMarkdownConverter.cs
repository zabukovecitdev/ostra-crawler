using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Tests.Fakes;

public sealed class FakeMarkdownConverter(string result = "# Converted\n") : IMarkdownConverter
{
    public List<(string Html, Uri PageUrl)> Calls { get; } = [];

    public string Convert(string html, Uri pageUrl)
    {
        Calls.Add((html, pageUrl));
        return result;
    }
}
