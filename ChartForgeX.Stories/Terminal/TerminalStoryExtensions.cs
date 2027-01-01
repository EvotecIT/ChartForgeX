using System;
using System.IO;
using System.Text;
using ChartForgeX.Terminal;

namespace ChartForgeX.Terminal;

/// <summary>Exports terminal story playback and completed images.</summary>
public static class TerminalStoryExtensions {
    /// <summary>Exports the exact command, output and table transcript in playback order.</summary>
    /// <exception cref="InvalidOperationException">The expanded transcript exceeds 16 Mi UTF-16 characters.</exception>
    public static string ToTranscript(this TerminalStory story) {
        if (story == null) throw new ArgumentNullException(nameof(story));
        return string.Join(Environment.NewLine, TerminalStoryTranscript.Build(story));
    }
    /// <summary>Renders a terminal story to SVG markup.</summary>
    public static string ToSvg(this TerminalStory story) => new SvgTerminalStoryRenderer().Render(story);

    /// <summary>Renders a terminal story to SVG markup with a deterministic ID scope.</summary>
    public static string ToSvg(this TerminalStory story, string idScope) => new SvgTerminalStoryRenderer().Render(story, idScope);

    /// <summary>Renders a terminal story as an embeddable HTML fragment.</summary>
    public static string ToHtmlFragment(this TerminalStory story) => new HtmlTerminalStoryRenderer().RenderFragment(story);

    /// <summary>Renders a terminal story as an embeddable HTML fragment with a deterministic ID scope.</summary>
    public static string ToHtmlFragment(this TerminalStory story, string idScope) => new HtmlTerminalStoryRenderer().RenderFragment(story, idScope);

    /// <summary>Renders a terminal story as a complete HTML document.</summary>
    public static string ToHtml(this TerminalStory story) => new HtmlTerminalStoryRenderer().RenderPage(story);

    /// <summary>Renders the completed state of a terminal story to PNG bytes.</summary>
    public static byte[] ToPng(this TerminalStory story) => new PngTerminalStoryRenderer().Render(story);

    /// <summary>Renders a terminal story as an animated GIF.</summary>
    public static byte[] ToGif(this TerminalStory story, TerminalStoryAnimationOptions? options = null) =>
        new TerminalStoryAnimatedRasterRenderer().Render(story, options, Raster.AnimatedRasterFormat.Gif);

    /// <summary>Renders a terminal story as an animated PNG.</summary>
    public static byte[] ToApng(this TerminalStory story, TerminalStoryAnimationOptions? options = null) =>
        new TerminalStoryAnimatedRasterRenderer().Render(story, options, Raster.AnimatedRasterFormat.Apng);

    /// <summary>Writes the story in the format its file extension names, with explicit animation settings.</summary>
    /// <param name="story">The story to write.</param>
    /// <param name="path">The file to create or replace. A missing folder is created.</param>
    /// <param name="animation">Cadence, scale and loop settings.</param>
    public static void Save(this TerminalStory story, string path, TerminalStoryAnimationOptions? animation) =>
        story.Save(path, OutputFormatExtensions.FromFileExtension(path), animation);

    /// <summary>Saves the story as an animation with explicit sampling settings.</summary>
    /// <param name="story">The story to render.</param>
    /// <param name="path">The file to create or replace. Its folder is created when needed.</param>
    /// <param name="format"><see cref="OutputFormat.Gif"/> or <see cref="OutputFormat.Apng"/>.</param>
    /// <param name="animation">The cadence, scale and timing of the frames.</param>
    public static void Save(this TerminalStory story, string path, OutputFormat format, TerminalStoryAnimationOptions? animation) =>
        (story ?? throw new ArgumentNullException(nameof(story))).Render(format, animation).Save(path);
}
