using System.Text.Json.Serialization;

namespace Pororoca.Domain.Features.Entities.Pororoca.WebSockets;

public sealed record PororocaWebSocketKeepAlive
(
    [property: JsonInclude] int IntervalInSeconds,
    [property: JsonInclude] int TimeoutInSeconds
)
{
    public const int DefaultIntervalInSeconds = 30;

    [JsonIgnore]
    public TimeSpan IntervalPeriod =>
        IntervalInSeconds == 0 ?
        TimeSpan.Zero :
        TimeSpan.FromSeconds(IntervalInSeconds);

    [JsonIgnore]
    public TimeSpan TimeoutPeriod =>
        TimeoutInSeconds == 0 ?
        TimeSpan.Zero :
        TimeSpan.FromSeconds(TimeoutInSeconds);

    public PororocaWebSocketKeepAlive Copy() => this with { };
}