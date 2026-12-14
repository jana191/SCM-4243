
using CoreWCF;
using Grpc.Core;
using RentalCreditsService;

namespace RentalService.Soap;

public class AvailabilitySoapService : IRentalAvailabilitySoap
{
    private readonly RentalCredits.RentalCreditsClient _creditsClient;

    public AvailabilitySoapService(
        RentalCredits.RentalCreditsClient creditsClient)
    {
        _creditsClient = creditsClient;
    }

    public async Task<AvailabilitySoapResponse> GetAvailability(
        AvailabilitySoapRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ResourceId))
        {
            throw new FaultException("ResourceId is required.");
        }

        try
        {
            // Request availability from the gRPC service.
            var response = await _creditsClient.GetAvailabilityAsync(
                new AvailabilityRequest
                {
                    ResourceId = request.ResourceId
                });

            return new AvailabilitySoapResponse
            {
                ResourceId = response.ResourceId,
                AvailableCredits = response.AvailableCredits
            };
        }
        catch (RpcException ex) when (
            ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            throw new FaultException("Invalid resource ID.");
        }
        catch (RpcException ex) when (
            ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
        {
            throw new FaultException(
                "Rental Credits Service is unavailable.");
        }
    }
}
