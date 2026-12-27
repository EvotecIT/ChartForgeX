using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class CategoricalColorSequenceTests {
    [Fact]
    public void ColorsDoNotDependOnTheOrderTheyAreRequestedIn() {
        var palette = new[] { ChartColor.FromRgb(20, 90, 200), ChartColor.FromRgb(200, 60, 20), ChartColor.FromRgb(20, 90, 200) };
        var oneByOne = new CategoricalColorSequence(palette); var atOnce = new CategoricalColorSequence(palette);
        var forward = Enumerable.Range(0, 300).Select(oneByOne.At).ToArray();
        var backward = Enumerable.Range(0, 300).Reverse().Select(atOnce.At).Reverse().ToArray();
        Assert.Equal(forward, backward);
        Assert.Equal(300, forward.Distinct().Count());
    }

    [Fact]
    public void CallersThatWaitForTheSameColorAgree() {
        var sequence = new CategoricalColorSequence(new[] { ChartColor.FromRgb(20, 90, 200) });
        var colors = new ChartColor[64];
        Parallel.For(0, colors.Length, index => colors[index] = sequence.At(500));
        Assert.Single(colors.Distinct());
    }
}
