namespace Pororoca.Desktop.Converters;

public enum WebSocketConnectionOption
{
    Headers = 1,
    Subprotocols = 2,
    Compression = 3,
    KeepAlive = 4
}

internal static class WebSocketConnectionOptionMapping
{
    internal static WebSocketConnectionOption MapIndexToEnum(int index) =>
        index switch
        {
            0 => WebSocketConnectionOption.Headers,
            1 => WebSocketConnectionOption.Subprotocols,
            2 => WebSocketConnectionOption.Compression,
            3 => WebSocketConnectionOption.KeepAlive,
            _ => WebSocketConnectionOption.Headers
        };

    internal static int MapEnumToIndex(WebSocketConnectionOption? type) =>
        type switch
        { // TODO: Improve this, do not use fixed integers to resolve mode
            WebSocketConnectionOption.Headers => 0,
            WebSocketConnectionOption.Subprotocols => 1,
            WebSocketConnectionOption.Compression => 2,
            WebSocketConnectionOption.KeepAlive => 3,
            _ => 0
        };
}

public sealed class WebSocketConnectionOptionMatchConverter : EnumMatchConverter<WebSocketConnectionOption>
{
    public static readonly WebSocketConnectionOptionMatchConverter Instance = new();

    private WebSocketConnectionOptionMatchConverter() { }

    protected override WebSocketConnectionOption? MapIndexToEnum(int index) =>
        WebSocketConnectionOptionMapping.MapIndexToEnum(index);
}