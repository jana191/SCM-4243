
using CoreWCF;
using CoreWCF.Channels;
using CoreWCF.Configuration;
using CoreWCF.Description;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using RentalCreditsService;
using RentalService.Services;
using RentalService.Soap;
using System.Security.Claims;

AppContext.SetSwitch(
    "System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport",
    true
);

var builder = WebApplication.CreateBuilder(args);

// Read JWT signing key from User Secrets.
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT signing key is missing.");

var issuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException("JWT issuer is missing.");

var audience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException("JWT audience is missing.");

byte[] signingKeyBytes;

try
{
    signingKeyBytes = Convert.FromBase64String(jwtKey);
}
catch (FormatException ex)
{
    throw new InvalidOperationException(
        "JWT signing key must be valid Base64.", ex);
}

if (signingKeyBytes.Length < 32)
{
    throw new InvalidOperationException(
        "JWT signing key must contain at least 32 bytes.");
}

// REST services
builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddSingleton<RentalTransactionStore>();

// gRPC Client
var grpcAddress = builder.Configuration["Grpc:Address"]
    ?? "http://localhost:5290";

builder.Services.AddSingleton<GrpcChannel>(_ =>
    GrpcChannel.ForAddress(grpcAddress));

builder.Services.AddSingleton<RentalCredits.RentalCreditsClient>(sp =>
    new RentalCredits.RentalCreditsClient(
        sp.GetRequiredService<GrpcChannel>()));

// SOAP services
builder.Services.AddServiceModelServices();
builder.Services.AddServiceModelMetadata();

builder.Services.AddSingleton<IServiceBehavior,
    UseRequestHeadersForMetadataAddressBehavior>();

builder.Services.AddTransient<AvailabilitySoapService>();

// WebSocket Manager
builder.Services.AddSingleton<RentalWebSocketManager>();

// JWT Authentication
builder.Services.AddAuthentication(
    JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(signingKeyBytes),

            ValidateIssuer = true,
            ValidIssuer = issuer,

            ValidateAudience = true,
            ValidAudience = audience,

            ValidateLifetime = true,
            RequireExpirationTime = true,

            ClockSkew = TimeSpan.Zero,

            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };

        // Read JWT from query string for WebSocket handshake only.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.HttpContext.Request.Path
                    .StartsWithSegments("/ws"))
                {
                    var token = context.Request.Query["access_token"];

                    if (!string.IsNullOrEmpty(token))
                    {
                        context.Token = token;
                    }
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

// OpenAPI
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Authentication and authorization
app.UseAuthentication();
app.UseAuthorization();

// SOAP Endpoint
app.UseServiceModel(serviceBuilder =>
{
    serviceBuilder
        .AddService<AvailabilitySoapService>()
        .AddServiceEndpoint<AvailabilitySoapService,
            IRentalAvailabilitySoap>(
                new BasicHttpBinding(),
                "/AvailabilitySoap.svc");
});

// WSDL
var metadataBehavior =
    app.Services.GetRequiredService<ServiceMetadataBehavior>();

metadataBehavior.HttpGetEnabled = true;
metadataBehavior.HttpsGetEnabled = true;

// WebSocket
app.UseWebSockets();

app.Map("/ws", async context =>
{
    if (context.User.Identity?.IsAuthenticated != true)
    {
        context.Response.StatusCode = 401;
        return;
    }

    var manager = context.RequestServices
        .GetRequiredService<RentalWebSocketManager>();

    await manager.HandleConnectionAsync(context);
});

// HTTP pipeline
app.UseHttpsRedirection();

app.MapControllers();

app.Run();
