namespace WarcraftSim.Core.Simulation.Engine;

public sealed class ResourceState
{
    public string ResourceKey { get; set; } = "";

    public decimal Maximum { get; set; }

    public decimal Current { get; private set; }

    public decimal RegenerationPerSecond { get; set; }

    // Zero keeps continuous regeneration. Ticked pools settle partial intervals
    // at a rate change, then resume on the encounter clock's tick grid.
    public decimal RegenerationTickSeconds { get; init; }

    public decimal LastUpdatedAtSeconds { get; private set; }

    public ResourceState()
    {
    }

    public ResourceState(
        string resourceKey,
        decimal maximum,
        decimal startingValue,
        decimal regenerationPerSecond = 0m)
    {
        ResourceKey = resourceKey;

        Maximum =
            Math.Max(
                0m,
                maximum
            );

        Current =
            Math.Clamp(
                startingValue,
                0m,
                Maximum
            );

        RegenerationPerSecond =
            Math.Max(
                0m,
                regenerationPerSecond
            );
    }

    internal void BeginPreparation(decimal start) => LastUpdatedAtSeconds = start;

    public decimal AdvanceTo(
        decimal currentTimeSeconds)
    {
        if (RegenerationTickSeconds > 0m)
            currentTimeSeconds = decimal.Floor(currentTimeSeconds / RegenerationTickSeconds) * RegenerationTickSeconds;
        return SettleThrough(currentTimeSeconds);
    }

    internal decimal SettleThrough(decimal currentTimeSeconds)
    {
        if (currentTimeSeconds <=
            LastUpdatedAtSeconds)
        {
            return 0m;
        }

        var elapsedSeconds =
            currentTimeSeconds -
            LastUpdatedAtSeconds;

        LastUpdatedAtSeconds =
            currentTimeSeconds;

        if (
            elapsedSeconds <= 0m ||
            RegenerationPerSecond <= 0m ||
            Current >= Maximum
        )
        {
            return 0m;
        }

        var previousValue =
            Current;

        Current =
            Math.Min(
                Maximum,
                Current +
                RegenerationPerSecond *
                elapsedSeconds
            );

        return
            Current -
            previousValue;
    }

    public bool CanSpend(
        decimal amount)
    {
        return
            Current >=
            Math.Max(
                0m,
                amount
            );
    }

    public bool Spend(
        decimal amount)
    {
        if (amount < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amount)
            );
        }

        if (!CanSpend(amount))
        {
            return false;
        }

        Current -=
            amount;

        return true;
    }

    public decimal Gain(
        decimal amount)
    {
        if (amount < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amount)
            );
        }

        var previousValue =
            Current;

        Current =
            Math.Min(
                Maximum,
                Current + amount
            );

        return
            Current -
            previousValue;
    }

    public void SetCurrent(
        decimal value)
    {
        Current =
            Math.Clamp(
                value,
                0m,
                Maximum
            );
    }

    public decimal? GetTimeWhenAvailable(
        decimal amount,
        decimal currentTimeSeconds)
    {
        AdvanceTo(
            currentTimeSeconds
        );

        var requiredAmount =
            Math.Max(
                0m,
                amount
            );

        if (requiredAmount >
            Maximum)
        {
            return null;
        }

        if (Current >=
            requiredAmount)
        {
            return
                currentTimeSeconds;
        }

        if (RegenerationPerSecond <=
            0m)
        {
            return null;
        }

        var missingAmount =
            requiredAmount -
            Current;

        var readyAt = LastUpdatedAtSeconds + missingAmount / RegenerationPerSecond;
        if (RegenerationTickSeconds > 0m)
        {
            var tick = decimal.Ceiling(readyAt / RegenerationTickSeconds) * RegenerationTickSeconds;
            return Current + (tick - LastUpdatedAtSeconds) * RegenerationPerSecond >= requiredAmount
                ? tick : tick + RegenerationTickSeconds;
        }
        // Decimal division and adding the absolute timestamp can round a
        // recurring fraction down. A second forecast would then land on
        // "now", which the rotation ignores. Check the same math as AdvanceTo
        // and wake one nanosecond later only if that payment would fail.
        var projected = Current + RegenerationPerSecond * (readyAt - currentTimeSeconds);
        return projected < requiredAmount ? readyAt + .000000001m : readyAt;
    }
}
