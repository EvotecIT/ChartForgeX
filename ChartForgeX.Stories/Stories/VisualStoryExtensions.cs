using System;
using System.IO;
using System.Text;
using ChartForgeX.Stories;

namespace ChartForgeX.Stories;

/// <summary>Exports visual story playback, completed images and portable transcripts.</summary>
public static class VisualStoryExtensions {
    /// <summary>Renders a visual story to self-contained animated SVG.</summary>
    public static string ToSvg(this VisualStory story) => new SvgVisualStoryRenderer().Render(story);

    /// <summary>Renders a visual story to self-contained animated SVG with a deterministic ID scope.</summary>
    public static string ToSvg(this VisualStory story, string idScope) => new SvgVisualStoryRenderer().Render(story, idScope);

    /// <summary>Renders a visual story as an embeddable HTML fragment.</summary>
    public static string ToHtmlFragment(this VisualStory story) => new HtmlVisualStoryRenderer().RenderFragment(story);

    /// <summary>Renders a visual story as a complete HTML document.</summary>
    public static string ToHtml(this VisualStory story) => new HtmlVisualStoryRenderer().RenderPage(story);

    /// <summary>Renders the completed visual-story scene to PNG.</summary>
    public static byte[] ToPng(this VisualStory story) => new PngVisualStoryRenderer().Render(story);

    /// <summary>Renders a visual story to animated GIF.</summary>
    public static byte[] ToGif(this VisualStory story, VisualStoryAnimationOptions? options = null) =>
        new VisualStoryAnimatedRasterRenderer().Render(story, options, Raster.AnimatedRasterFormat.Gif);

    /// <summary>Renders a visual story to animated PNG.</summary>
    public static byte[] ToApng(this VisualStory story, VisualStoryAnimationOptions? options = null) =>
        new VisualStoryAnimatedRasterRenderer().Render(story, options, Raster.AnimatedRasterFormat.Apng);

    /// <summary>Renders a portable plain-text transcript.</summary>
    public static string ToTranscript(this VisualStory story) => new VisualStoryTranscriptRenderer().Render(story);

    /// <summary>Writes the story in the format its file extension names, with explicit animation settings.</summary>
    /// <param name="story">The story to write.</param>
    /// <param name="path">The file to create or replace. A missing folder is created.</param>
    /// <param name="animation">Cadence, scale and loop settings.</param>
    public static void Save(this VisualStory story, string path, VisualStoryAnimationOptions? animation) =>
        story.Save(path, OutputFormatExtensions.FromFileExtension(path), animation);

    /// <summary>Saves the story as an animation with explicit sampling settings.</summary>
    /// <param name="story">The story to render.</param>
    /// <param name="path">The file to create or replace. Its folder is created when needed.</param>
    /// <param name="format"><see cref="OutputFormat.Gif"/> or <see cref="OutputFormat.Apng"/>.</param>
    /// <param name="animation">The cadence, scale and timing of the frames.</param>
    public static void Save(this VisualStory story, string path, OutputFormat format, VisualStoryAnimationOptions? animation) =>
        (story ?? throw new ArgumentNullException(nameof(story))).Render(format, animation).Save(path);
}
