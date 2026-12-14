
using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using RentalCreditsService;
using RentalService.Models;
using RentalService.Services;
using Microsoft.AspNetCore.Authorization;
namespace RentalService.Controllers;

[Authorize]
[ApiController]
[Route("api/rentals")]
public class RentalController : ControllerBase
{
    private readonly RentalTransactionStore _store;
    private readonly RentalCredits.RentalCreditsClient _creditsClient;
    private readonly RentalWebSocketManager _webSocketManager;

    public RentalController(
    RentalTransactionStore store,
    RentalCredits.RentalCreditsClient creditsClient,
    RentalWebSocketManager webSocketManager)
   {
    _store = store;
    _creditsClient = creditsClient;
    _webSocketManager = webSocketManager;
}

    // POST: api/rentals
    // Create a new rental transaction.
    [HttpPost]
    public async Task<IActionResult> Create(RentalRequest request)
    {
        await _store.MutationGate.WaitAsync();

        try
        {
            string transactionId = Guid.NewGuid().ToString("N");

            var response = await _creditsClient.ReserveCreditsAsync(
                new ReserveCreditsRequest
                {
                    TransactionId = transactionId,
                    ResourceId = request.ResourceId,
                    Quantity = request.Quantity,
                    RentalDays = request.RentalDays
                });

            if (!response.Success)
                return MapCreditsFailure(response.Message);

            var transaction = new RentalTransaction
            {
                Id = transactionId,
                ResourceId = request.ResourceId,
                Quantity = request.Quantity,
                RentalDays = request.RentalDays,
                CreditsReserved = request.Quantity * request.RentalDays,
                CreatedAtUtc = DateTime.UtcNow
            };

            _store.TryAdd(transaction);
            await _webSocketManager.PublishAsync(
            transactionId,
            request.ResourceId,
            "created",
            response.RemainingCredits
            );

            return CreatedAtAction(
                nameof(GetById),
                new { id = transaction.Id },
                transaction);
        }
        catch (RpcException ex)
        {
            return MapGrpcException(ex);
        }
        finally
        {
            _store.MutationGate.Release();
        }
    }

    // GET: api/rentals/{id}
    // Get a rental transaction by ID.
    [HttpGet("{id}")]
    public IActionResult GetById(string id)
    {
        if (!_store.TryGet(id, out var transaction) || transaction is null)
            return NotFound(new { message = "Rental transaction not found." });

        return Ok(transaction);
    }

    // PUT: api/rentals/{id}
    // Update an existing rental transaction.
    [Authorize(Roles = "Admin")]
[HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, RentalRequest request)
    {
        await _store.MutationGate.WaitAsync();

        try
        {
            if (!_store.TryGet(id, out var existing) || existing is null)
                return NotFound(new { message = "Rental transaction not found." });

            var response = await _creditsClient.AdjustCreditsAsync(
                new AdjustCreditsRequest
                {
                    TransactionId = id,
                    ResourceId = request.ResourceId,
                    Quantity = request.Quantity,
                    RentalDays = request.RentalDays
                });

            if (!response.Success)
                return MapCreditsFailure(response.Message);

            var updatedTransaction = new RentalTransaction
            {
                Id = id,
                ResourceId = request.ResourceId,
                Quantity = request.Quantity,
                RentalDays = request.RentalDays,
                CreditsReserved = request.Quantity * request.RentalDays,
                CreatedAtUtc = existing.CreatedAtUtc
            };

  _store.TryUpdate(id, updatedTransaction);
            // Notify subscribers of the old resource if the resource changed.
if (existing.ResourceId != updatedTransaction.ResourceId)
{
    try
    {
        var oldAvailability = await _creditsClient.GetAvailabilityAsync(
            new AvailabilityRequest
            {
                ResourceId = existing.ResourceId
            });

        await _webSocketManager.PublishAsync(
            id,
            existing.ResourceId,
            "updated",
            oldAvailability.AvailableCredits
        );
    }
    catch (RpcException)
    {
        // The rental update already succeeded.
        // Failure to retrieve the old resource notification
        // must not turn the successful update into a failure.
    }
}

// Notify subscribers of the new resource.
await _webSocketManager.PublishAsync(
    id,
    updatedTransaction.ResourceId,
    "updated",
    response.RemainingCredits
);
            return Ok(updatedTransaction);
        }
        catch (RpcException ex)
        {
            return MapGrpcException(ex);
        }
        finally
        {
            _store.MutationGate.Release();
        }
    }

    // DELETE: api/rentals/{id}
    // Cancel a rental transaction.
    [Authorize(Roles = "Admin")]
[HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        await _store.MutationGate.WaitAsync();

        try
        {
            if (!_store.TryGet(id, out var existing) || existing is null)
                return NotFound(new { message = "Rental transaction not found." });

            var response = await _creditsClient.ReleaseCreditsAsync(
                new ReleaseCreditsRequest
                {
                    TransactionId = id
                });

            if (!response.Success)
                return MapCreditsFailure(response.Message);

            _store.TryRemove(id, out _);
            await _webSocketManager.PublishAsync(
             id,
             existing.ResourceId,
            "cancelled",
            response.RemainingCredits
            );
            return NoContent();
        }
        catch (RpcException ex)
        {
            return MapGrpcException(ex);
        }
        finally
        {
            _store.MutationGate.Release();
        }
    }

    private IActionResult MapCreditsFailure(string message)
    {
        if (message.Contains("not found", StringComparison.OrdinalIgnoreCase))
            return NotFound(new { message });

        if (message.Contains("insufficient", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("already", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("released", StringComparison.OrdinalIgnoreCase))
            return Conflict(new { message });

        if (message.Contains("invalid", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message });

        return StatusCode(502, new { message });
    }

    private IActionResult MapGrpcException(RpcException ex)
    {
        return ex.StatusCode switch
        {
            Grpc.Core.StatusCode.NotFound =>
                NotFound(new { message = ex.Status.Detail }),

            Grpc.Core.StatusCode.InvalidArgument =>
                BadRequest(new { message = ex.Status.Detail }),

            Grpc.Core.StatusCode.Unavailable =>
                StatusCode(503, new { message = "Rental Credits Service is unavailable." }),

            _ => StatusCode(502, new { message = ex.Status.Detail })
        };
    }
}
