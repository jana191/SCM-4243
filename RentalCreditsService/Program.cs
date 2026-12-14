
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RentalCreditsService.Services;

var builder = WebApplication.CreateBuilder(args);

// Configure an HTTP/2-only endpoint for Docker h2c.
var grpcPort = builder.Configuration.GetValue<int?>("GRPC_PORT");

if (grpcPort is > 0)
{
    builder.WebHost.ConfigureKestrel(options =>
    {
        options.ListenAnyIP(grpcPort.Value, listenOptions =>
        {
            listenOptions.Protocols = HttpProtocols.Http2;
        });
    });
}

builder.Services.AddGrpc();

// Keep the same in-memory credits state across requests.
builder.Services.AddSingleton<CreditsGrpcService>();

var app = builder.Build();

app.MapGrpcService<CreditsGrpcService>();

app.MapGet("/", () =>
    "Rental Credits gRPC Service is running. Use a gRPC client to communicate.");

app.Run();
