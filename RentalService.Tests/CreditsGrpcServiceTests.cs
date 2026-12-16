extern alias CreditsServer;

using Grpc.Core;
using CreditsServer::RentalCreditsService;
using CreditsServer::RentalCreditsService.Services;

namespace RentalService.Tests;

public class CreditsGrpcServiceTests
{
    private static CreditsGrpcService CreateService() => new();

    [Fact]
    public async Task ReserveCredits_ReducesAvailability()
    {
        var service = CreateService();

        var result = await service.ReserveCredits(
            new ReserveCreditsRequest
            {
                TransactionId = "TX-001",
                ResourceId = "4243-R1",
                Quantity = 2,
                RentalDays = 3
            },
            null!);

        Assert.True(result.Success);
        Assert.Equal(4257, result.RemainingCredits);

        var availability = await service.GetAvailability(
            new AvailabilityRequest { ResourceId = "4243-R1" },
            null!);

        Assert.Equal(4257, availability.AvailableCredits);
    }

    [Fact]
    public async Task ReserveCredits_RejectsDuplicateTransaction()
    {
        var service = CreateService();
        var request = new ReserveCreditsRequest
        {
            TransactionId = "TX-DUPLICATE",
            ResourceId = "4243-R1",
            Quantity = 1,
            RentalDays = 2
        };

        var first = await service.ReserveCredits(request, null!);
        var second = await service.ReserveCredits(request, null!);

        Assert.True(first.Success);
        Assert.False(second.Success);
        Assert.Contains("already exists", second.Message);
        Assert.Equal(4261, (await service.GetAvailability(
            new AvailabilityRequest { ResourceId = "4243-R1" }, null!)).AvailableCredits);
    }

    [Fact]
    public async Task ReserveCredits_RejectsInsufficientCapacityWithoutChangingBalance()
    {
        var service = CreateService();

        var result = await service.ReserveCredits(
            new ReserveCreditsRequest
            {
                TransactionId = "TX-TOO-LARGE",
                ResourceId = "4243-R1",
                Quantity = 4264,
                RentalDays = 1
            },
            null!);

        Assert.False(result.Success);
        Assert.Contains("Insufficient", result.Message);
        Assert.Equal(4263, (await service.GetAvailability(
            new AvailabilityRequest { ResourceId = "4243-R1" }, null!)).AvailableCredits);
    }

    [Fact]
    public async Task ReserveCredits_RejectsOverflowSizedRequestWithoutChangingBalance()
    {
        var service = CreateService();

        var result = await service.ReserveCredits(
            new ReserveCreditsRequest
            {
                TransactionId = "TX-OVERFLOW",
                ResourceId = "4243-R1",
                Quantity = int.MaxValue,
                RentalDays = 4
            },
            null!);

        Assert.False(result.Success);
        Assert.Equal(4263, (await service.GetAvailability(
            new AvailabilityRequest { ResourceId = "4243-R1" }, null!)).AvailableCredits);
    }

    [Fact]
    public async Task AdjustCredits_UpdatesReservationOnSameResource()
    {
        var service = CreateService();

        await service.ReserveCredits(
            new ReserveCreditsRequest
            {
                TransactionId = "TX-ADJUST-SAME",
                ResourceId = "4243-R1",
                Quantity = 1,
                RentalDays = 2
            },
            null!);

        var adjusted = await service.AdjustCredits(
            new AdjustCreditsRequest
            {
                TransactionId = "TX-ADJUST-SAME",
                ResourceId = "4243-R1",
                Quantity = 2,
                RentalDays = 2
            },
            null!);

        Assert.True(adjusted.Success);
        Assert.Equal(4259, adjusted.RemainingCredits);

        var released = await service.ReleaseCredits(
            new ReleaseCreditsRequest { TransactionId = "TX-ADJUST-SAME" },
            null!);

        Assert.True(released.Success);
        Assert.Equal(4263, released.RemainingCredits);
    }

    [Fact]
    public async Task AdjustCredits_MovesReservationBetweenResources()
    {
        var service = CreateService();

        await service.ReserveCredits(
            new ReserveCreditsRequest
            {
                TransactionId = "TX-MOVE",
                ResourceId = "4243-R1",
                Quantity = 1,
                RentalDays = 3
            },
            null!);

        var adjusted = await service.AdjustCredits(
            new AdjustCreditsRequest
            {
                TransactionId = "TX-MOVE",
                ResourceId = "4243-R2",
                Quantity = 2,
                RentalDays = 2
            },
            null!);

        Assert.True(adjusted.Success);
        Assert.Equal(4264, adjusted.RemainingCredits);
        Assert.Equal(4263, (await service.GetAvailability(
            new AvailabilityRequest { ResourceId = "4243-R1" }, null!)).AvailableCredits);

        var released = await service.ReleaseCredits(
            new ReleaseCreditsRequest { TransactionId = "TX-MOVE" },
            null!);

        Assert.True(released.Success);
        Assert.Equal(4268, released.RemainingCredits);
    }

    [Fact]
    public async Task AdjustCredits_RejectsInsufficientCapacityWithoutChangingEitherResource()
    {
        var service = CreateService();

        await service.ReserveCredits(
            new ReserveCreditsRequest
            {
                TransactionId = "TX-MOVE-FAIL",
                ResourceId = "4243-R1",
                Quantity = 1,
                RentalDays = 1
            },
            null!);

        var adjusted = await service.AdjustCredits(
            new AdjustCreditsRequest
            {
                TransactionId = "TX-MOVE-FAIL",
                ResourceId = "4243-R2",
                Quantity = int.MaxValue,
                RentalDays = 4
            },
            null!);

        Assert.False(adjusted.Success);
        Assert.Equal(4262, (await service.GetAvailability(
            new AvailabilityRequest { ResourceId = "4243-R1" }, null!)).AvailableCredits);
        Assert.Equal(4268, (await service.GetAvailability(
            new AvailabilityRequest { ResourceId = "4243-R2" }, null!)).AvailableCredits);

        var released = await service.ReleaseCredits(
            new ReleaseCreditsRequest { TransactionId = "TX-MOVE-FAIL" },
            null!);

        Assert.True(released.Success);
        Assert.Equal(4263, released.RemainingCredits);
    }

    [Fact]
    public async Task ReleaseCredits_RejectsSecondReleaseWithoutAddingCreditsAgain()
    {
        var service = CreateService();

        await service.ReserveCredits(
            new ReserveCreditsRequest
            {
                TransactionId = "TX-RELEASE",
                ResourceId = "4243-R1",
                Quantity = 1,
                RentalDays = 4
            },
            null!);

        var first = await service.ReleaseCredits(
            new ReleaseCreditsRequest { TransactionId = "TX-RELEASE" },
            null!);
        var second = await service.ReleaseCredits(
            new ReleaseCreditsRequest { TransactionId = "TX-RELEASE" },
            null!);

        Assert.True(first.Success);
        Assert.Equal(4263, first.RemainingCredits);
        Assert.False(second.Success);
        Assert.Contains("already released", second.Message);
        Assert.Equal(4263, (await service.GetAvailability(
            new AvailabilityRequest { ResourceId = "4243-R1" }, null!)).AvailableCredits);
    }

    [Theory]
    [InlineData("", 1, 1)]
    [InlineData("   ", 1, 1)]
    [InlineData("TX-INVALID", 0, 1)]
    [InlineData("TX-INVALID", 1, 0)]
    [InlineData("TX-INVALID", 1, 5)]
    public async Task ReserveCredits_RejectsInvalidInputs(
        string transactionId,
        int quantity,
        int rentalDays)
    {
        var service = CreateService();

        var result = await service.ReserveCredits(
            new ReserveCreditsRequest
            {
                TransactionId = transactionId,
                ResourceId = "4243-R1",
                Quantity = quantity,
                RentalDays = rentalDays
            },
            null!);

        Assert.False(result.Success);
        Assert.Equal(4263, (await service.GetAvailability(
            new AvailabilityRequest { ResourceId = "4243-R1" }, null!)).AvailableCredits);
    }

    [Fact]
    public async Task GetAvailability_ThrowsNotFoundForUnknownResource()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.GetAvailability(
                new AvailabilityRequest { ResourceId = "UNKNOWN" },
                null!));

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
    }
}
