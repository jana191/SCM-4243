
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Grpc.Core;
using RentalCreditsService;

namespace RentalService.Services;

public class RentalWebSocketManager
{
    private sealed class ClientConnection
    {
        public ClientConnection(WebSocket socket)
        {
            Socket = socket;
        }

        public WebSocket Socket { get; }

        public HashSet<string> SubscribedResources { get; } =
            new(StringComparer.OrdinalIgnoreCase);

        public object SubscriptionLock { get; } = new();

        public SemaphoreSlim SendLock { get; } = new(1, 1);
    }

    private readonly ConcurrentDictionary<Guid, ClientConnection> _connections = new();

    private readonly RentalCredits.RentalCreditsClient _creditsClient;

    public RentalWebSocketManager(
        RentalCredits.RentalCreditsClient creditsClient)
    {
        _creditsClient = creditsClient;
    }

    // Handle a persistent WebSocket connection.
    public async Task HandleConnectionAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = 400;
            await context.Response.WriteAsync("WebSocket request required.");
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();

        var client = new ClientConnection(socket);
        var connectionId = Guid.NewGuid();

        _connections.TryAdd(connectionId, client);

        var buffer = new byte[4096];

        try
        {
            while (socket.State == WebSocketState.Open &&
                   !context.RequestAborted.IsCancellationRequested)
            {
                using var messageStream = new MemoryStream();

                WebSocketReceiveResult result;
                bool tooLarge = false;
                WebSocketMessageType messageType = WebSocketMessageType.Text;

                do
                {
                    result = await socket.ReceiveAsync(
                        new ArraySegment<byte>(buffer),
                        context.RequestAborted);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }

                    messageType = result.MessageType;

                    if (messageStream.Length + result.Count > 16384)
                    {
                        tooLarge = true;
                    }
                    else if (!tooLarge)
                    {
                        await messageStream.WriteAsync(
                            buffer.AsMemory(0, result.Count),
                            context.RequestAborted);
                    }

                } while (!result.EndOfMessage);

                if (tooLarge)
                {
                    await SendJsonAsync(client, new
                    {
                        type = "error",
                        message = "Message is too large."
                    }, context.RequestAborted);

                    continue;
                }

                if (messageType != WebSocketMessageType.Text)
                {
                    await SendJsonAsync(client, new
                    {
                        type = "error",
                        message = "Only JSON text messages are supported."
                    }, context.RequestAborted);

                    continue;
                }

                string message = Encoding.UTF8.GetString(
                    messageStream.ToArray());

                await ProcessClientMessageAsync(
                    client, message, context.RequestAborted);
            }
        }
        catch (OperationCanceledException)
            when (context.RequestAborted.IsCancellationRequested)
        {
        }
        catch (WebSocketException)
        {
        }
        finally
        {
            _connections.TryRemove(connectionId, out _);
        }
    }

    // Process subscribe and unsubscribe commands.
    private async Task ProcessClientMessageAsync(
        ClientConnection client,
        string message,
        CancellationToken cancellationToken)
    {
        try
        {
            using var document = JsonDocument.Parse(message);

            var root = document.RootElement;

            if (!root.TryGetProperty("action", out var actionElement) ||
                actionElement.ValueKind != JsonValueKind.String)
            {
                await SendJsonAsync(client, new
                {
                    type = "error",
                    message = "Action is required."
                }, cancellationToken);

                return;
            }

            if (!root.TryGetProperty("resourceId", out var resourceElement) ||
                resourceElement.ValueKind != JsonValueKind.String)
            {
                await SendJsonAsync(client, new
                {
                    type = "error",
                    message = "ResourceId is required."
                }, cancellationToken);

                return;
            }

            string action = actionElement.GetString()!;
            string resourceId = resourceElement.GetString()!.Trim();

            if (string.IsNullOrWhiteSpace(resourceId))
            {
                await SendJsonAsync(client, new
                {
                    type = "error",
                    message = "ResourceId cannot be empty."
                }, cancellationToken);

                return;
            }

            if (action.Equals("subscribe", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var availability = await _creditsClient.GetAvailabilityAsync(
                        new AvailabilityRequest
                        {
                            ResourceId = resourceId
                        });

                    lock (client.SubscriptionLock)
                    {
                        client.SubscribedResources.Add(resourceId);
                    }

                    await SendJsonAsync(client, new
                    {
                        type = "subscribed",
                        resourceId,
                        availableCredits = availability.AvailableCredits
                    }, cancellationToken);
                }
                catch (RpcException ex)
                    when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
                {
                    await SendJsonAsync(client, new
                    {
                        type = "error",
                        message = "Invalid resource ID."
                    }, cancellationToken);
                }
                catch (RpcException)
                {
                    await SendJsonAsync(client, new
                    {
                        type = "error",
                        message = "Rental Credits Service is unavailable."
                    }, cancellationToken);
                }

                return;
            }

            if (action.Equals("unsubscribe", StringComparison.OrdinalIgnoreCase))
            {
                lock (client.SubscriptionLock)
                {
                    client.SubscribedResources.Remove(resourceId);
                }

                await SendJsonAsync(client, new
                {
                    type = "unsubscribed",
                    resourceId
                }, cancellationToken);

                return;
            }

            await SendJsonAsync(client, new
            {
                type = "error",
                message = "Unsupported action."
            }, cancellationToken);
        }
        catch (JsonException)
        {
            await SendJsonAsync(client, new
            {
                type = "error",
                message = "Invalid JSON message."
            }, cancellationToken);
        }
    }

    // Notify clients subscribed to a resource.
    public async Task PublishAsync(
        string transactionId,
        string resourceId,
        string eventType,
        int remainingCapacity)
    {
        string message = JsonSerializer.Serialize(new
        {
            transactionId,
            resourceId,
            eventType,
            remainingCapacity
        });

        var tasks = _connections.Values
            .Where(client =>
            {
                lock (client.SubscriptionLock)
                {
                    return client.SubscribedResources.Contains(resourceId);
                }
            })
            .Select(client => TrySendAsync(client, message));

        await Task.WhenAll(tasks);
    }

    private async Task TrySendAsync(
        ClientConnection client,
        string message)
    {
        try
        {
            await SendTextAsync(client, message, CancellationToken.None);
        }
        catch (WebSocketException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task SendJsonAsync(
        ClientConnection client,
        object data,
        CancellationToken cancellationToken)
    {
        string json = JsonSerializer.Serialize(data);

        await SendTextAsync(client, json, cancellationToken);
    }

    private async Task SendTextAsync(
        ClientConnection client,
        string message,
        CancellationToken cancellationToken)
    {
        await client.SendLock.WaitAsync(cancellationToken);

        try
        {
            if (client.Socket.State != WebSocketState.Open)
                return;

            byte[] bytes = Encoding.UTF8.GetBytes(message);

            await client.Socket.SendAsync(
                new ArraySegment<byte>(bytes),
                WebSocketMessageType.Text,
                true,
                cancellationToken);
        }
        finally
        {
            client.SendLock.Release();
        }
    }
}
