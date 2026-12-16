using SamoBot.Core.Domain;

namespace SamoBot.Core.Directives;

public interface IRobotsDirectiveSource
{
    IEnumerable<RobotsDirective> Read(PageContext page);
}

public interface IPagePolicyRule
{
    PagePolicy Apply(PagePolicy policy, PageContext page, IReadOnlyList<RobotsDirective> directives);
}

public interface ICanonicalSource
{
    Uri? Find(PageContext page);
}

public interface IResponseHeaderConsumer
{
    IReadOnlyCollection<string> ResponseHeaders { get; }
}
