using Apoptosis.Rules;
using Xunit;
using static Apoptosis.Rules.Patients;

public class ConditionTests
{
    private static Condition Run(Condition now, params double[] shares)
    {
        for (var i = 1; i < shares.Length; i++)
            now = Next(now, shares[i - 1], shares[i]);
        return now;
    }

    [Fact]
    public void Getting_better_takes_five_percent_more_also_while_nothing_changes()
    {
        Assert.Equal(Condition.Critical, Run(Condition.Stable, 1, 0.39, 0.41, 0.41, 0.44, 0.44));
        Assert.Equal(Condition.Unstable, Run(Condition.Stable, 1, 0.39, 0.46));
        Assert.Equal(Condition.Arrest, Run(Condition.Critical, 0.3, 0.2, 0.24, 0.24));
        Assert.Equal(Condition.Critical, Run(Condition.Critical, 0.3, 0.2, 0.28));
    }

    [Fact]
    public void Getting_worse_counts_at_once()
    {
        Assert.Equal(Condition.Arrest, Run(Condition.Stable, 1, 0.22));
        Assert.Equal(Condition.Critical, Run(Condition.Unstable, 0.41, 0.40));
    }
}
