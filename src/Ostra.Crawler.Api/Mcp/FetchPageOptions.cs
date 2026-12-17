namespace Ostra.Crawler.Api.Mcp;

public sealed class FetchPageOptions
{
    public const string SectionName = "Mcp:FetchPage";

    public const int MinChars = 1_000;

    public const int MaxChars = 100_000;

    public int DefaultWaitSeconds { get; set; } = 30;

    public int MaxWaitSeconds { get; set; } = 55;

    public int DefaultMaxChars { get; set; } = 20_000;

    public TimeSpan WaitFor(int? waitSeconds) =>
        TimeSpan.FromSeconds(Math.Clamp(waitSeconds ?? DefaultWaitSeconds, 1, Math.Max(1, MaxWaitSeconds)));

    public int CharsFor(int? maxChars) => Math.Clamp(maxChars ?? DefaultMaxChars, MinChars, MaxChars);
}
