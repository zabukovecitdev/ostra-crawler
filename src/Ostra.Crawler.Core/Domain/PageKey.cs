using System.Security.Cryptography;
using System.Text;
using Ostra.Crawler.Core.Common;

namespace Ostra.Crawler.Core.Domain;

public sealed record PageKey(string Hash)
{
    public static PageKey For(string seedUrl, bool renderJs)
    {
        var url = UrlNormalizer.TryClean(seedUrl, out var clean) ? clean!.AbsoluteUri : seedUrl.Trim();
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes($"{(renderJs ? "js" : "http")}|{url}"));
        return new PageKey(Convert.ToHexStringLower(digest));
    }
}
