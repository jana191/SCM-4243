
using Grpc.Net.Client;
using RentalCreditsService;

AppContext.SetSwitch(
    "System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport",
    true
);

using var channel = GrpcChannel.ForAddress("http://localhost:5290");

var client = new RentalCredits.RentalCreditsClient(channel);

try
{
    // 1. Create a reservation.
    var reservation = await client.ReserveCreditsAsync(
        new ReserveCreditsRequest
        {
            TransactionId = "TX-ADJ-TEST-001",
            ResourceId = "4243-R1",
            Quantity = 2,
            RentalDays = 3
        }
    );

    Console.WriteLine("Reservation: " + reservation.Success);
    Console.WriteLine(reservation.Message);

    if (!reservation.Success)
        return;

    // 2. Adjust the reservation from 6 to 9 credits.
    var adjustment = await client.AdjustCreditsAsync(
        new AdjustCreditsRequest
        {
            TransactionId = "TX-ADJ-TEST-001",
            ResourceId = "4243-R1",
            Quantity = 3,
            RentalDays = 3
        }
    );

    Console.WriteLine("\nSuccessful Adjustment:");
    Console.WriteLine("Success: " + adjustment.Success);
    Console.WriteLine("Message: " + adjustment.Message);

    // 3. Check availability after successful adjustment.
    var afterAdjustment = await client.GetAvailabilityAsync(
        new AvailabilityRequest { ResourceId = "4243-R1" }
    );

    Console.WriteLine(
        "Credits After Adjustment: " +
        afterAdjustment.AvailableCredits
    );

    // 4. Try an adjustment that exceeds available credits.
    var rejectedAdjustment = await client.AdjustCreditsAsync(
        new AdjustCreditsRequest
        {
            TransactionId = "TX-ADJ-TEST-001",
            ResourceId = "4243-R1",
            Quantity = 2000,
            RentalDays = 4
        }
    );

    Console.WriteLine("\nRejected Adjustment:");
    Console.WriteLine("Success: " + rejectedAdjustment.Success);
    Console.WriteLine("Message: " + rejectedAdjustment.Message);

    // 5. Verify that rejected adjustment changed nothing.
    var afterRejection = await client.GetAvailabilityAsync(
        new AvailabilityRequest { ResourceId = "4243-R1" }
    );

    Console.WriteLine(
        "Credits After Rejection: " +
        afterRejection.AvailableCredits
    );

    // 6. Release the reservation.
    var release = await client.ReleaseCreditsAsync(
        new ReleaseCreditsRequest
        {
            TransactionId = "TX-ADJ-TEST-001"
        }
    );

    Console.WriteLine("\nRelease: " + release.Success);

    var finalAvailability = await client.GetAvailabilityAsync(
        new AvailabilityRequest { ResourceId = "4243-R1" }
    );

    Console.WriteLine(
        "Final Available Credits: " +
        finalAvailability.AvailableCredits
    );
}
catch (Grpc.Core.RpcException ex)
{
    Console.WriteLine("gRPC Error: " + ex.Status.Detail);
}
