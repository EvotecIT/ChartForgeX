using System;
using System.Collections.Generic;
using ChartForgeX.Interactivity;

namespace ChartForgeX.Interactivity.Html;

public sealed partial class HtmlGraphExplorerRenderer {
    private const double CardNodeHalfHeight = 36;

    // Caption insets from the card edges: beside an image or icon, beside the badge and status corner, and plain.
    private const double CardMarkTextInset = 52;
    private const double CardCornerMarkInset = 26;
    private const double CardTextPadding = 14;

    // A 180 px wide card: narrower cards leave no room for the caption beside the image slot.
    private const double CardNodeMinimumSize = 62;

    /// <summary>Gets the square image slot centred 28 px from a card's left edge, matching the icon slot.</summary>
    private static double CardImageSize(double size) => Math.Max(12, Math.Min(32, BoxHalfHeight(size) * 2 - 14));

    private static bool IsCardNode(GraphSceneNode node) {
        if (node.Shape == GraphNodeShape.Card) return true;
        return EffectiveNodeShape(node) == GraphNodeShape.Box
            && node.Metadata.TryGetValue("topology.card", out var card)
            && string.Equals(card, "true", StringComparison.OrdinalIgnoreCase);
    }

    private static double BoxHalfWidth(double size) {
        return size * 1.45;
    }

    private static double BoxHalfHeight(double size) {
        return Math.Min(size * 1.05, CardNodeHalfHeight);
    }

    private static double BoxHalfHeight(GraphSceneNode? node, double size) {
        return node != null && IsCardNode(node) ? BoxHalfHeight(size) : size * 1.05;
    }

    /// <summary>Tells whether a card draws an image or icon, which reserves the slot before its caption.</summary>
    private static bool HasCardMark(GraphSceneNode node) =>
        !string.IsNullOrWhiteSpace(node.ImageUrl) || !string.IsNullOrWhiteSpace(node.IconText);

    /// <summary>Gets where a card caption starts, measured from the card's left edge. The browser runtime uses the same rule.</summary>
    private static double CardTextInset(GraphSceneNode node) => HasCardMark(node) ? CardMarkTextInset : CardTextPadding;

    private static double CardTextAvailableWidth(GraphSceneNode node, double size) {
        var cornerMark = !string.IsNullOrWhiteSpace(node.BadgeText) || HasStatusMark(node);
        return Math.Max(28, BoxHalfWidth(size) * 2 - CardTextInset(node) - (cornerMark ? CardCornerMarkInset : CardTextPadding));
    }

    private static bool HasStatusMark(GraphSceneNode node) =>
        !string.IsNullOrWhiteSpace(node.Status) && !string.Equals(node.Status, "unknown", StringComparison.OrdinalIgnoreCase);

    /// <summary>Fits a caption inside its card, keeping as much of its beginning as possible.</summary>
    private static string CardText(string value, GraphSceneNode node, double size, bool secondary = false) {
        if (string.IsNullOrEmpty(value)) return value;
        var availableWidth = CardTextAvailableWidth(node, size);
        if (EstimatedCardTextWidth(value, secondary) <= availableWidth) return value;

        var elements = UnicodeScalarTextElements(value);
        for (var retained = elements.Count - 1; retained > 0; retained--) {
            var candidate = string.Concat(elements.GetRange(0, retained)).TrimEnd() + "…";
            if (EstimatedCardTextWidth(candidate, secondary) <= availableWidth) return candidate;
        }

        return "…";
    }

    /// <summary>Gets the complete captions of a card that shows a shortened one, or null when everything is readable.</summary>
    private static string? ShortenedCardName(GraphSceneNode node, double size) {
        if (!IsCardNode(node)) return null;
        var names = new List<string>();
        if (CardText(node.Label, node, size) != node.Label) names.Add(node.Label);
        if (!string.IsNullOrWhiteSpace(node.SecondaryLabel) && CardText(node.SecondaryLabel!, node, size, true) != node.SecondaryLabel) {
            if (names.Count == 0) names.Add(node.Label);
            names.Add(node.SecondaryLabel!);
        }
        return names.Count == 0 ? null : string.Join("\n", names);
    }

    private static double EstimatedCardTextWidth(string value, bool secondary) {
        var scale = secondary ? 0.8 : 1;
        var width = 0d;
        foreach (var element in UnicodeScalarTextElements(value)) {
            if (element.Length > 1) {
                width += 12;
                continue;
            }

            var character = element[0];
            width += character switch {
                ' ' => 3.5,
                '.' or ',' or ':' or ';' or '!' or '|' => 4,
                '-' or '_' or '/' or '\\' or '(' or ')' or '[' or ']' => 5,
                'I' or 'J' or 'L' or 'T' or 'f' or 'i' or 'j' or 'l' or 't' or '1' => 5.4,
                'M' or 'W' or 'Q' or 'O' or '@' or '%' or '&' => 10,
                '…' or 'w' => 10,
                'm' => 11,
                >= 'A' and <= 'Z' => 8.2,
                >= '0' and <= '9' => 7.2,
                >= '\u0300' and <= '\u036F' => 0,
                >= '\u2E80' => 12.5,
                > '\u007F' when char.IsUpper(character) => 8.2,
                _ => 6.8
            };
        }

        return width * scale;
    }

    private static List<string> UnicodeScalarTextElements(string value) {
        var elements = new List<string>(value.Length);
        for (var index = 0; index < value.Length;) {
            var length = index + 1 < value.Length && char.IsSurrogatePair(value[index], value[index + 1]) ? 2 : 1;
            elements.Add(value.Substring(index, length));
            index += length;
        }

        return elements;
    }
}
