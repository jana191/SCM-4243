
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

var mode = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : "valid";
var resourceId = args.Length > 1 ? args[1] : "4243-R1";

using var socket = new ClientWebSocket();

try
{
    // Connect to the WebSocket endpoint.
    

var tokenPath = Path.GetFullPath(
    Path.Combine(
        AppContext.BaseDirectory,
        "../../../../RentalService/.local-tokens/user.jwt"
    )
);

string? token = mode switch
{
    "valid" => File.ReadAllText(tokenPath).Trim(),
    "invalid" => "invalid.token.value",
    "missing" => null,
    _ => throw new ArgumentException("Use valid, invalid or missing.")
};

var url = "ws://localhost:5162/ws";

if (!string.IsNullOrEmpty(token))
{
    url += "?access_token=" + Uri.EscapeDataString(token);
}

await socket.ConnectAsync(
    new Uri(url),
    CancellationToken.None
);


    Console.WriteLine("WebSocket connected successfully.");

    // Subscribe to the selected resource.
    var subscription = JsonSerializer.Serialize(new
    {
        action = "subscribe",
        resourceId
    });

    var requestBytes = Encoding.UTF8.GetBytes(subscription);

    await socket.SendAsync(
        new ArraySegment<byte>(requestBytes),
        WebSocketMessageType.Text,
        true,
        CancellationToken.None
    );

    Console.WriteLine($"Subscription requested for: {resourceId}");
    Console.WriteLine("Waiting for messages... Press Ctrl+C to disconnect.\n");

    // Keep the connection open and receive messages.
    var buffer = new byte[4096];

    while (socket.State == WebSocketState.Open)
    {
        using var messageStream = new MemoryStream();

        WebSocketReceiveResult result;

        do
        {
            result = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                CancellationToken.None
            );

            if (result.MessageType == WebSocketMessageType.Close)
            {
                return;
            }

            await messageStream.WriteAsync(
                buffer.AsMemory(0, result.Count)
            );

        } while (!result.EndOfMessage);

        var message = Encoding.UTF8.GetString(
            messageStream.ToArray()
        );

        Console.WriteLine("Received:");
        Console.WriteLine(message);
        Console.WriteLine("-------------------------");
    }
}
catch (Exception ex)
{
    Console.WriteLine("WebSocket Error: " + ex.Message);
}
