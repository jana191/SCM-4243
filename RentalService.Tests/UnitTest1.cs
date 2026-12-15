
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using RentalService.Models;
using RentalService.Services;
using Xunit;

namespace RentalService.Tests;

public class RentalRequestTests
{
    [Theory]
    [InlineData("4243-R1", 1, 1, true)]
    [InlineData("4243-R1", 5, 4, true)]
    [InlineData("4243-R1", 0, 1, false)]
    [InlineData("4243-R1", 1, 0, false)]
    [InlineData("4243-R1", 1, 5, false)]
    [InlineData("", 1, 2, false)]
    public void RentalRequest_ShouldValidateCorrectly(
        string resourceId,
        int quantity,
        int rentalDays,
        bool expected)
    {
        var request = new RentalRequest
        {
            ResourceId = resourceId,
            Quantity = quantity,
            RentalDays = rentalDays
        };

        var context = new ValidationContext(request);
        var results = new List<ValidationResult>();

        bool isValid = Validator.TryValidateObject(
            request,
            context,
            results,
            validateAllProperties: true
        );

        Assert.Equal(expected, isValid);
    }
}

public class RentalTransactionStoreTests
{
    [Fact]
    public void Store_ShouldSupportTransactionLifecycle()
    {
        var store = new RentalTransactionStore();

        var transaction = new RentalTransaction
        {
            Id = "TX-TEST-001",
            ResourceId = "4243-R1",
            Quantity = 1,
            RentalDays = 2,
            CreditsReserved = 2,
            CreatedAtUtc = DateTime.UtcNow
        };

        // Create
        Assert.True(store.TryAdd(transaction));

        // Reject duplicate
        Assert.False(store.TryAdd(transaction));

        // Read
        Assert.True(store.TryGet(transaction.Id, out var saved));
        Assert.NotNull(saved);

        // Update
        var updated = new RentalTransaction
        {
            Id = transaction.Id,
            ResourceId = transaction.ResourceId,
            Quantity = 2,
            RentalDays = 2,
            CreditsReserved = 4,
            CreatedAtUtc = transaction.CreatedAtUtc
        };

        Assert.True(store.TryUpdate(transaction.Id, updated));

        Assert.True(store.TryGet(transaction.Id, out var changed));
        Assert.NotNull(changed);
        Assert.Equal(4, changed!.CreditsReserved);

        // Delete
        Assert.True(store.TryRemove(transaction.Id, out var removed));
        Assert.NotNull(removed);

        Assert.False(store.TryGet(transaction.Id, out _));
    }
}
