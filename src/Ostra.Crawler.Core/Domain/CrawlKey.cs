using System.Security.Cryptography;
using System.Text;
using Ostra.Crawler.Core.Common;

namespace Ostra.Crawler.Core.Domain;

public sealed record CrawlKey(Guid ConversationId, string Hash)
{
    public static CrawlKey For(Guid conversationId, string seedUrl)
    {
        var url = UrlNormalizer.TryClean(seedUrl, out var clean) ? clean!.AbsoluteUri : seedUrl.Trim();
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes($"{conversationId:N}|{url}"));
        return new CrawlKey(conversationId, Convert.ToHexStringLower(digest));
    }
}
