using ChartForgeX.Core;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class SymmetricLogarithmTests {
    [Theory]
    [InlineData(1, 1e-20)] [InlineData(1e200, 1)] [InlineData(1e-200, 1e200)] [InlineData(1, 1e300)] [InlineData(1, 5)] [InlineData(2, .3)]
    public void ExtremeThresholdsKeepValuesApartAndReversible(double threshold, double value) {
        var axis = new ChartAxis { Scale = ChartScaleKind.SymmetricLogarithmic, SymmetricLogarithmThreshold = threshold };
        var near = ChartScaleTransform.Forward(value, axis); var far = ChartScaleTransform.Forward(value * 2, axis);
        Assert.True(near > 0 && far > near && !double.IsInfinity(far), $"{near} and {far}");
        Assert.Equal(-near, ChartScaleTransform.Forward(-value, axis));
        Assert.Equal(1, ChartScaleTransform.Inverse(near, axis) / value, 9);
    }
}
