using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Mermaid;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>A static picture lists participant menus only when they are open; a closed menu cannot be opened in it.</summary>
[Collection(nameof(FontRegistryCollection))]
public sealed class SequenceMenuPictureTests {
    private const string Body = "sequenceDiagram\nparticipant A\nparticipant B\nlinks A: {\"Dashboard\": \"https://example.invalid/d\", \"Runbook\": \"#runbook\"}\nlink B: Repo @ https://example.invalid/r\nA->>B: Save";
    private const string Open = "%%{init: {\"sequence\": {\"forceMenus\": true}}}%%\n" + Body;

    [Fact]
    public void AnOpenMenuListsEveryEntryAsALinkAboveTheMessages() {
        var artifact = Render(Open); var xml = XDocument.Parse(artifact.ToSvg());
        var links = xml.Descendants().Where(node => node.Name.LocalName == "a" && Role(node, "sequence-menu-link")).ToArray();
        Assert.Equal(new[] { "https://example.invalid/d", "#runbook", "https://example.invalid/r" }, links.Select(link => (string?)link.Attribute("href")));
        Assert.Equal(new[] { "Dashboard", "Runbook", "Repo" }, links.Select(link => link.Value.Trim()));
        var menus = xml.Descendants().Where(node => (string?)node.Attribute("data-cfx-role") == "sequence-menu-panel").ToArray(); Assert.Equal(2, menus.Length);
        var message = xml.Descendants().First(node => (string?)node.Attribute("data-cfx-role") == "sequence-message").Descendants().First(node => node.Attribute("y") != null);
        Assert.All(menus, menu => Assert.True((double)menu.Attribute("y")! + (double)menu.Attribute("height")! < (double)message.Attribute("y")!));
        Assert.DoesNotContain(xml.Descendants(), node => node.Name.LocalName is "script" or "foreignObject"); Assert.NotEmpty(artifact.ToPng());
    }

    [Fact]
    public void AClosedMenuIsNotDrawn() {
        var svg = Render(Body).ToSvg();
        Assert.DoesNotContain("sequence-menu", svg); Assert.DoesNotContain("Runbook", XDocument.Parse(svg).Descendants().Where(node => node.Name.LocalName == "text").Select(node => node.Value));
    }

    [Fact]
    public void TheNavigationPageKeepsOneCopyOfAnOpenMenu() {
        var result = MermaidRenderer.Render(Open); var html = Assert.IsType<SequenceArtifact>(result.Artifact!.Model).ToNavigationHtmlPage();
        Assert.DoesNotContain("sequence-menu-link", html); Assert.Contains("Runbook", html);
    }

    [Fact]
    public void TheSettingSurvivesInterchange() {
        var envelope = VisualArtifactInterchangeEnvelope.FromJson(Render(Open).ToInterchangeJson());
        var restored = envelope.ToSequenceArtifact();
        Assert.True(restored.ShowNavigationLinks); Assert.Contains("sequence-menu-link", restored.ToSvg());
        Assert.DoesNotContain(restored.Metadata.Keys, key => key.Contains("showNavigationLinks"));
    }

    private static bool Role(XElement node, string role) => node.DescendantsAndSelf().Any(item => (string?)item.Attribute("data-cfx-role") == role)
        || node.Ancestors().Take(2).Any(item => (string?)item.Attribute("data-cfx-role") == role);
    private static VisualArtifact Render(string source) {
        var result = MermaidRenderer.Render(source); Assert.Empty(result.Diagnostics); return result.Artifact!;
    }
}
