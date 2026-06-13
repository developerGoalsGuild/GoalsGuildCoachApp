namespace Coach.Core.Core;

public sealed class AppEvent
{
    public AppEvent(string topic, object? payload = null)
    {
        Topic = topic;
        Payload = payload;
    }

    public string Topic { get; }
    public object? Payload { get; }
}
