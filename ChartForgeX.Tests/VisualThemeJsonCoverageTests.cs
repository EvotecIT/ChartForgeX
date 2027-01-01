using System.Collections;
using System.Globalization;
using System.Reflection;
using ChartForgeX.Core;
using ChartForgeX.Effects;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>
/// Gives every theme setting that public code can set its own value, then compares the theme with its JSON round trip.
/// A setting added without its JSON member fails here, because reflection finds it.
/// </summary>
public sealed class VisualThemeJsonCoverageTests {
    private int _next;

    [Fact]
    public void EverySettableThemeValueSurvivesAJsonRoundTrip() {
        var untouched = Describe(new VisualThemeBuilder());
        var builder = new VisualThemeBuilder();
        Fill(builder);
        // A corner radius belongs to bars; every other default applies to a line with markers and labels.
        builder.Series(ChartSeriesKind.Line, defaults => Fill(defaults, nameof(VisualSeriesDefaults.CornerRadius)));
        builder.Series(ChartSeriesKind.Bar, defaults => defaults.CornerRadius = Number());
        var theme = builder.Build();

        var expected = Describe(new VisualThemeBuilder(theme));
        var actual = Describe(new VisualThemeBuilder(VisualTheme.FromJson(theme.ToJson())));

        // The values under test must differ from the defaults, or losing one would go unnoticed.
        Assert.Empty(untouched.Where(pair => expected.TryGetValue(pair.Key, out var value) && value == pair.Value).Select(pair => pair.Key));
        Assert.Equal(expected.Select(pair => pair.Key + " = " + pair.Value), actual.Select(pair => pair.Key + " = " + pair.Value));
    }

    private void Fill(object target, params string[] except) {
        foreach (var property in Properties(target.GetType()).Where(property => !except.Contains(property.Name))) {
            if (property.GetSetMethod() == null) {
                if (property.GetValue(target) is { } nested && Properties(nested.GetType()).Any(item => item.GetSetMethod() != null)) Fill(nested);
                continue;
            }
            var candidates = Candidates(property.PropertyType, property.GetValue(target)).ToArray();
            Assert.True(candidates.Any(candidate => TrySet(property, target, candidate)), "No sample value fits " + property.DeclaringType!.Name + "." + property.Name + ".");
        }
    }

    private static bool TrySet(PropertyInfo property, object target, object value) {
        try { property.SetValue(target, value); return true; }
        catch (TargetInvocationException error) when (error.InnerException is ArgumentException) { return false; }
    }

    private double Number() => .3 + ++_next * .001;

    private IEnumerable<object> Candidates(Type type, object? current) {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(double)) return new object[] { Number() };
        if (type == typeof(int)) return new object[] { 100 + ++_next };
        if (type == typeof(bool)) return new object[] { !(current as bool? ?? false) };
        if (type == typeof(string)) return new object[] { "Sample " + ++_next, "SRB" };
        if (type.IsEnum) return Enum.GetValues(type).Cast<object>().Where(value => !value.Equals(current)).Reverse();
        if (type == typeof(ChartColor)) return new object[] { ChartColor.FromRgba((byte)++_next, 40, 90, 200) };
        if (type == typeof(VisualGlass)) return new object[] { new VisualGlass(1 + Number(), Number(), ChartColor.FromRgba((byte)++_next, 40, 90, 200), Number()) };
        if (type == typeof(VisualDropShadow)) return new object[] { new VisualDropShadow(ChartColor.FromRgba((byte)++_next, 40, 90, 200), ++_next % 40, 1 + _next % 7, 1 + Number(), spread: 1 + _next % 5, orderedDither: false, opacity: Number()) };
        if (type == typeof(VisualGrain)) return new object[] { new VisualGrain(Number() / 4, 100 + ++_next) };
        if (type == typeof(ChartMarkerPath)) return new object[] { ChartMarkerPath.Start(-1, .25).LineTo(1, .5).CubicTo(.1, .2, .3, .4, .5, .6).MoveTo(0, 0).LineTo(.5, 0) };
        if (type == typeof(FontVariationSettings)) return new object[] { FontVariationSettings.Default.WithAxis("wght", 420).WithAxis("GRAD", 12.5) };
        if (type.IsArray || type.IsGenericType && typeof(IEnumerable).IsAssignableFrom(type)) {
            var item = type.IsArray ? type.GetElementType()! : type.GetGenericArguments()[0];
            var values = Array.CreateInstance(item, 3);
            for (var index = 0; index < values.Length; index++) values.SetValue(Candidates(item, null).First(), index);
            return new object[] { values };
        }
        Assert.True(type.Namespace!.StartsWith("ChartForgeX", StringComparison.Ordinal), "Add a sample value for " + type + ".");
        // A type with settable properties is filled; an immutable one takes a value for every constructor parameter.
        if (type.GetConstructor(Type.EmptyTypes) is not null && Properties(type).Any(property => property.GetSetMethod() != null)) {
            var created = Activator.CreateInstance(type)!;
            Fill(created);
            return new[] { created };
        }
        var constructor = type.GetConstructors().OrderByDescending(item => item.GetParameters().Length).First();
        var immutable = constructor.Invoke(constructor.GetParameters().Select(parameter => Candidates(parameter.ParameterType, null).First()).ToArray());
        // The reading minimum is set through a copy instead of the constructor.
        return new[] { immutable is VisualTypography typography ? typography.WithMinimumReadableTextSize(8 + Number()) : immutable };
    }

    private static IEnumerable<PropertyInfo> Properties(Type type) => type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(property => property.GetIndexParameters().Length == 0 && property.GetGetMethod() != null);

    private static SortedDictionary<string, string> Describe(VisualThemeBuilder builder) {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        Describe("theme", builder, result);
        foreach (var pair in builder.Build().SeriesDefaults) Describe("series." + pair.Key, pair.Value, result);
        return result;
    }

    private static void Describe(string path, object? value, IDictionary<string, string> result) {
        switch (value) {
            case null: result[path] = "null"; return;
            case ChartMarkerPath marker: result[path] = string.Join(" ", marker.Commands.Select(command => FormattableString.Invariant($"{command.Kind} {command.Control1X} {command.Control1Y} {command.Control2X} {command.Control2Y} {command.X} {command.Y}"))); return;
            case FontVariationSettings variations: result[path] = string.Join(" ", variations.Select(axis => FormattableString.Invariant($"{axis.Key}={axis.Value}"))); return;
            case ChartColor or string or bool or int or double or Enum: result[path] = Convert.ToString(value, CultureInfo.InvariantCulture)!; return;
            case IEnumerable items:
                var index = 0;
                foreach (var item in items) Describe(path + "[" + index++ + "]", item, result);
                return;
        }
        foreach (var property in Properties(value.GetType())) Describe(path + "." + property.Name, property.GetValue(value), result);
    }
}
