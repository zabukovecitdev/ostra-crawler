namespace Ostra.Crawler.Tests.Fakes;

public static class PageFixtures
{
    public static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Pages", name));
}
