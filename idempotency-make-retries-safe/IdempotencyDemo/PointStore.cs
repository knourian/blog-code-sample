namespace IdempotencyDemo;

public sealed class PointStore
{
    private readonly object gate = new();
    private readonly Dictionary<string, int> balances = new(StringComparer.Ordinal);
    private readonly Dictionary<(string AccountId, string Key), GrantResult> completed = new();

    public GrantResult Apply(GrantPoints grant)
    {
        ArgumentNullException.ThrowIfNull(grant);
        ArgumentException.ThrowIfNullOrWhiteSpace(grant.Key);
        ArgumentException.ThrowIfNullOrWhiteSpace(grant.AccountId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(grant.Points);

        lock (gate)
        {
            var key = (grant.AccountId, grant.Key);
            if (completed.TryGetValue(key, out var previous))
            {
                if (previous.Points != grant.Points)
                    throw new InvalidOperationException("The same key cannot describe a different grant.");

                return previous;
            }

            var balance = checked(balances.GetValueOrDefault(grant.AccountId) + grant.Points);
            var result = new GrantResult(grant.Key, grant.AccountId, grant.Points, balance);
            balances[grant.AccountId] = balance;
            completed.Add(key, result);
            return result;
        }
    }

    public int GetBalance(string accountId)
    {
        lock (gate)
            return balances.GetValueOrDefault(accountId);
    }
}
