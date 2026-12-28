namespace ChartForgeX.Effects;

/// <summary>Immutable film grain over a backdrop. The same seed always gives the same pixels.</summary>
/// <remarks>Grain hides the banding of wide dark gradients. It covers the backdrop only, never text or marks.</remarks>
public sealed class VisualGrain {
    /// <summary>Creates grain.</summary>
    /// <param name="opacity">Strongest speck opacity, 0 to 0.25.</param>
    /// <param name="seed">Pattern seed.</param>
    public VisualGrain(double opacity, int seed = 1) {
        Opacity = VisualEffectValue.Range(opacity, .25, nameof(opacity));
        Seed = seed;
    }

    /// <summary>Gets the strongest speck opacity.</summary>
    public double Opacity { get; }
    /// <summary>Gets the pattern seed.</summary>
    public int Seed { get; }
}
