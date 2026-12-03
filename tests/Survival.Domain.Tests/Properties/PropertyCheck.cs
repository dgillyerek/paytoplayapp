using Xunit.Sdk;

namespace Survival.Domain.Tests.Properties;

/// <summary>
/// Seeded property checks. A failing case names its index so a counterexample can be replayed with the same seed.
/// </summary>
static class PropertyCheck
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
                throw new XunitException($"property case {i} of {cases} (seed {seed}) failed: {ex.Message}");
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
        if (span < int.MaxValue)
        {
            return minInclusive + rng.Next((int)span + 1);
        }

        return (int)(minInclusive + (long)(rng.NextDouble() * (span + 1)));
    }

    public static double Unit(this Random rng) => rng.NextDouble();
}
