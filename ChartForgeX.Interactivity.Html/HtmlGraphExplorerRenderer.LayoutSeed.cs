using System;
using System.Globalization;

namespace ChartForgeX.Interactivity.Html;

public sealed partial class HtmlGraphExplorerRenderer {
    /// <summary>Varies the prepared layout for a caller's seed. Without one, every value is the standard layout's own.</summary>
    private readonly struct PreparedLayoutSeed {
        private readonly string? _prefix;

        internal PreparedLayoutSeed(int? seed) => _prefix = seed?.ToString(CultureInfo.InvariantCulture) + (seed.HasValue ? ":" : null);

        private bool IsSet => !string.IsNullOrEmpty(_prefix);

        /// <summary>Rotates one ring of the layout, in radians.</summary>
        internal double Phase(string ring) => IsSet ? Mixed(_prefix + "phase:" + ring) * Math.PI * 2 : 0;

        /// <summary>Orders equally ranked items; constant without a seed, so the caller's next sort key decides.</summary>
        internal double Order(string id) => IsSet ? Mixed(_prefix + "order:" + id) : 0;

        /// <summary>Returns the stable jitter for one node, from zero to one.</summary>
        internal double Unit(string value) => IsSet ? Mixed(_prefix + value) : StableUnit(value);

        internal double Offset(string value, double amplitude) => (Unit(value) - 0.5) * 2 * amplitude;

        // Neighbouring seeds and ids differ by one character, which FNV alone leaves in nearby values.
        private static double Mixed(string value) {
            unchecked {
                var hash = 2166136261u;
                foreach (var ch in value) hash = (hash ^ ch) * 16777619u;
                hash = (hash ^ (hash >> 16)) * 0x85ebca6bu;
                hash = (hash ^ (hash >> 13)) * 0xc2b2ae35u;
                return (hash ^ (hash >> 16)) / 4294967296.0;
            }
        }
    }
}
