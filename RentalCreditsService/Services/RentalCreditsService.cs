using Grpc.Core;
using RentalCreditsService;

namespace RentalCreditsService.Services
{
    public class CreditsGrpcService : RentalCredits.RentalCreditsBase
    {
        private readonly Dictionary<string, int> _resources = new()
        {
            { "4243-R1", 4263 },
            { "4243-R2", 4268 },
            { "4243-R3", 4273 }
        };

        private readonly Dictionary<string, (string ResourceId, int Amount)> _reservations = new();
        private readonly HashSet<string> _releasedTransactions = new();
        private readonly object _lock = new();

        public override Task<AvailabilityResponse> GetAvailability(
            AvailabilityRequest request,
            ServerCallContext context)
        {
            lock (_lock)
            {
                if (!_resources.TryGetValue(request.ResourceId, out int available))
                {
                    throw new RpcException(
                        new Status(StatusCode.NotFound, "Resource not found."));
                }

                return Task.FromResult(new AvailabilityResponse
                {
                    ResourceId = request.ResourceId,
                    AvailableCredits = available
                });
            }
        }

        public override Task<CreditsResponse> ReserveCredits(
            ReserveCreditsRequest request,
            ServerCallContext context)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(request.TransactionId) ||
                    request.Quantity <= 0 ||
                    request.RentalDays < 1 ||
                    request.RentalDays > 4)
                {
                    return Task.FromResult(new CreditsResponse
                    {
                        Success = false,
                        Message = "Invalid transaction ID, quantity or rental days."
                    });
                }

                if (!_resources.TryGetValue(request.ResourceId, out int available))
                {
                    return Task.FromResult(new CreditsResponse
                    {
                        Success = false,
                        Message = "Resource not found."
                    });
                }

                if (_reservations.ContainsKey(request.TransactionId))
                {
                    return Task.FromResult(new CreditsResponse
                    {
                        Success = false,
                        Message = "Transaction already exists."
                    });
                }

                // Use 64-bit arithmetic so large client values cannot overflow int.
                long requiredCredits = (long)request.Quantity * request.RentalDays;

                if (available < requiredCredits)
                {
                    return Task.FromResult(new CreditsResponse
                    {
                        Success = false,
                        Message = "Insufficient credits.",
                        RemainingCredits = available
                    });
                }

                int creditsToReserve = (int)requiredCredits;
                _resources[request.ResourceId] -= creditsToReserve;
                _reservations[request.TransactionId] =
                    (request.ResourceId, creditsToReserve);

                return Task.FromResult(new CreditsResponse
                {
                    Success = true,
                    Message = "Credits reserved successfully.",
                    RemainingCredits = _resources[request.ResourceId]
                });
            }
        }

        public override Task<CreditsResponse> AdjustCredits(
            AdjustCreditsRequest request,
            ServerCallContext context)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(request.TransactionId) ||
                    request.Quantity <= 0 ||
                    request.RentalDays < 1 ||
                    request.RentalDays > 4)
                {
                    return Task.FromResult(new CreditsResponse
                    {
                        Success = false,
                        Message = "Invalid transaction ID, quantity or rental days."
                    });
                }

                if (_releasedTransactions.Contains(request.TransactionId))
                {
                    return Task.FromResult(new CreditsResponse
                    {
                        Success = false,
                        Message = "Cannot adjust a released transaction."
                    });
                }

                if (!_reservations.TryGetValue(request.TransactionId, out var oldReservation))
                {
                    return Task.FromResult(new CreditsResponse
                    {
                        Success = false,
                        Message = "Reservation not found."
                    });
                }

                if (!_resources.TryGetValue(request.ResourceId, out int newAvailable))
                {
                    return Task.FromResult(new CreditsResponse
                    {
                        Success = false,
                        Message = "Resource not found."
                    });
                }

                long calculatedCredits = (long)request.Quantity * request.RentalDays;

                if (request.ResourceId == oldReservation.ResourceId)
                {
                    long difference = calculatedCredits - oldReservation.Amount;

                    if (difference > newAvailable)
                    {
                        return Task.FromResult(new CreditsResponse
                        {
                            Success = false,
                            Message = "Insufficient credits.",
                            RemainingCredits = newAvailable
                        });
                    }

                    _resources[request.ResourceId] -= (int)difference;
                }
                else
                {
                    if (newAvailable < calculatedCredits)
                    {
                        return Task.FromResult(new CreditsResponse
                        {
                            Success = false,
                            Message = "Insufficient credits.",
                            RemainingCredits = newAvailable
                        });
                    }

                    int newRequiredCredits = (int)calculatedCredits;

                    // Restore the old resource and reserve the new resource atomically.
                    _resources[oldReservation.ResourceId] += oldReservation.Amount;
                    _resources[request.ResourceId] -= newRequiredCredits;
                }

                // This cast is safe because the requested amount has passed the
                // available-credit check above.
                int amountToStore = (int)calculatedCredits;
                _reservations[request.TransactionId] =
                    (request.ResourceId, amountToStore);

                return Task.FromResult(new CreditsResponse
                {
                    Success = true,
                    Message = "Credits adjusted successfully.",
                    RemainingCredits = _resources[request.ResourceId]
                });
            }
        }

        public override Task<CreditsResponse> ReleaseCredits(
            ReleaseCreditsRequest request,
            ServerCallContext context)
        {
            lock (_lock)
            {
                if (string.IsNullOrWhiteSpace(request.TransactionId))
                {
                    return Task.FromResult(new CreditsResponse
                    {
                        Success = false,
                        Message = "Invalid transaction ID."
                    });
                }

                if (_releasedTransactions.Contains(request.TransactionId))
                {
                    return Task.FromResult(new CreditsResponse
                    {
                        Success = false,
                        Message = "Transaction already released."
                    });
                }

                if (!_reservations.TryGetValue(request.TransactionId, out var reservation))
                {
                    return Task.FromResult(new CreditsResponse
                    {
                        Success = false,
                        Message = "Reservation not found."
                    });
                }

                _resources[reservation.ResourceId] += reservation.Amount;
                _releasedTransactions.Add(request.TransactionId);

                return Task.FromResult(new CreditsResponse
                {
                    Success = true,
                    Message = "Credits released successfully.",
                    RemainingCredits = _resources[reservation.ResourceId]
                });
            }
        }
    }
}
