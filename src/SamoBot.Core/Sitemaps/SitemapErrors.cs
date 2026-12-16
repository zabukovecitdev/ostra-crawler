using FluentResults;
using SamoBot.Core.Common;

namespace SamoBot.Core.Sitemaps;

public sealed class NoSitemapDueError() : NotFoundError("No sitemap host is due.");

public sealed class SitemapLeaseLostError(string host) : Error($"The sitemap lease for {host} is no longer held.");
