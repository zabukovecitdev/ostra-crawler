using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Tests.Fakes;

public sealed class FakeEventPublisher : ICrawlEventPublisher
{
    public List<(int JobId, string EventType, object Payload)> Published { get; } = [];

    public string? FailOn { get; set; }

    public Task Publish(int crawlJobId, string eventType, object payload, CancellationToken ct)
    {
        if (eventType == FailOn)
        {
            throw new OperationCanceledException("The request went away.");
        }

        lock (Published)
        {
            Published.Add((crawlJobId, eventType, payload));
        }

        return Task.CompletedTask;
    }
}
