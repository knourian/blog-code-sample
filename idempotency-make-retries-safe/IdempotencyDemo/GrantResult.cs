namespace IdempotencyDemo;

public sealed record GrantResult(string Key, string AccountId, int Points, int Balance);
