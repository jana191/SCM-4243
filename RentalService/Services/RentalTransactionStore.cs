
using RentalService.Models;

namespace RentalService.Services;

public class RentalTransactionStore
{
    private readonly Dictionary<string, RentalTransaction> _transactions = new();
    private readonly object _lock = new();

    // Prevent simultaneous transaction modifications.
    public SemaphoreSlim MutationGate { get; } = new(1, 1);

    public bool TryAdd(RentalTransaction transaction)
    {
        lock (_lock)
        {
            return _transactions.TryAdd(transaction.Id, transaction);
        }
    }

    public bool TryGet(string id, out RentalTransaction? transaction)
    {
        lock (_lock)
        {
            return _transactions.TryGetValue(id, out transaction);
        }
    }

    public bool TryUpdate(string id, RentalTransaction transaction)
    {
        lock (_lock)
        {
            if (!_transactions.ContainsKey(id))
                return false;

            _transactions[id] = transaction;
            return true;
        }
    }

    public bool TryRemove(string id, out RentalTransaction? transaction)
    {
        lock (_lock)
        {
            return _transactions.Remove(id, out transaction);
        }
    }
}
