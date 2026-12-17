namespace Ostra.Crawler.Core.Ports;

public interface IMarkdownConverter
{
    string Convert(string html, Uri pageUrl);
}
