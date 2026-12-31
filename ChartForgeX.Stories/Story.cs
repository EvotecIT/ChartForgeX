using System;
using ChartForgeX.Stories;
using ChartForgeX.Terminal;

namespace ChartForgeX;

/// <summary>Creates animated stories. Each method takes the title and a callback that fills the model in.</summary>
public static class Story {
    /// <summary>Creates a story of scenes and outcomes.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static VisualStory Visual(string title, Action<VisualStory>? configure = null) => Configure(new VisualStory(Required(title)), configure);

    /// <summary>Creates a replay of terminal commands and output.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static TerminalStory Terminal(string title, Action<TerminalStory>? configure = null) => Configure(new TerminalStory { Title = Required(title) }, configure);

    private static string Required(string title) => title ?? throw new ArgumentNullException(nameof(title));

    private static T Configure<T>(T model, Action<T>? configure) {
        configure?.Invoke(model);
        return model;
    }
}
