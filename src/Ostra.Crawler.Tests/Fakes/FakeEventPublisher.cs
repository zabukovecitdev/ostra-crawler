using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Tests.Fakes;

public sealed class FakeEventPublisher : ICrawlEventPublisher
{
    public List<(int JobId, string EventType, object Payload)> Published { get; } = [];

    public Task Publish(int crawlJobId, string eventType, object payload, CancellationToken ct)
    {
        lock (Published)
        {
            Published.Add((crawlJobId, eventType, payload));
        }

        return Task.CompletedTask;
    }
}
