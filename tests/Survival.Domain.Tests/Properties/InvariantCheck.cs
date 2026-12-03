using Xunit.Sdk;

namespace Survival.Domain.Tests.Properties;

/// <summary>Seeded checks for invariants the domain assumes. A failure names the case index.</summary>
static class InvariantCheck
{
    public const int Seed = 20261203;

    public static void For(int cases, Action<Random> check, int seed = Seed)
    {
        var rng = new Random(seed);
        for (var i = 0; i < cases; i++)
        {
            try
            {
                check(rng);
            }
            catch (Exception ex)
            {
                throw new XunitException($"invariant case {i} of {cases} (seed {seed}) failed: {ex.Message}");
            }
        }
    }

    public static int Int(this Random rng, int minInclusive, int maxInclusive)
    {
        if (maxInclusive <= minInclusive)
        {
            return minInclusive;
        }

        var span = (long)maxInclusive - minInclusive;
        return span < int.MaxValue
            ? minInclusive + rng.Next((int)span + 1)
            : (int)(minInclusive + (long)(rng.NextDouble() * (span + 1)));
    }
}
