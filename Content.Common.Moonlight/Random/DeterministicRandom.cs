// SPDX-License-Identifier: MIT

namespace Content.Common.Moonlight.Random;

/// <summary>
/// Deterministic pseudo-random helpers.
/// </summary>
public static class DeterministicRandom
{
    /// <summary>
    /// Produces a stable hash seed for a value and round.
    /// </summary>
    public static uint GetSeed(string value, int roundId = 0)
    {
        // FNV-1a keeps hashes stable across client/server processes, unlike string.GetHashCode.
        var hash = 2166136261u;
        foreach (var c in value)
        {
            hash ^= c;
            hash *= 16777619u;
        }

        return unchecked(hash + (uint) roundId);
    }

    /// <summary>
    /// Advances the deterministic LCG state.
    /// </summary>
    public static uint NextSeed(ref uint seed)
    {
        seed = unchecked(seed * 1103515245u + 12345u);
        return seed;
    }

    /// <summary>
    /// Returns a deterministic integer in the half-open range [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>).
    /// </summary>
    public static int Next(ref uint seed, int minInclusive, int maxExclusive)
    {
        var next = NextSeed(ref seed);
        if (maxExclusive <= minInclusive)
            return minInclusive;

        var range = (uint) (maxExclusive - minInclusive);
        return minInclusive + (int) (next % range);
    }

    /// <summary>
    /// Returns a deterministic float in the half-open range [0, 1).
    /// </summary>
    public static float NextFloat(ref uint seed)
    {
        var next = NextSeed(ref seed);
        return (next & 0x00FFFFFFu) / (float) 0x01000000u;
    }
}
