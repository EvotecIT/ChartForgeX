using System;
using System.Collections.Generic;
using System.Text;
using ChartForgeX.Rendering;

namespace ChartForgeX.Svg;

/// <summary>An element of a drawing while it is made compact. Text of mixed content keeps its place among the children.</summary>
internal sealed class CompactSvgNode {
    private readonly List<KeyValuePair<string, string>> _attributes = new();

    private CompactSvgNode(string name) => Name = name;

    internal bool LocalReference { get; private set; }
    internal string Name { get; private set; }
    /// <summary>What the mark is, which the compact markup leaves out.</summary>
    internal string? Role { get; private set; }
    /// <summary>Child elements, and text as strings.</summary>
    internal List<object> Children { get; private set; } = new();
    internal IReadOnlyList<KeyValuePair<string, string>> Attributes => _attributes;

    /// <summary>Reads an element without the interaction metadata, which nothing in a static fragment reads.</summary>
    internal static CompactSvgNode Read(SvgMarkupElement element) {
        var node = new CompactSvgNode(element.Name);
        for (var i = 0; i < element.AttributeCount; i++) {
            var name = element.AttributeName(i);
            if (name.StartsWith("data-", StringComparison.Ordinal)) {
                if (name == "data-cfx-role") node.Role = element.AttributeValue(i);
                else if (name == "data-reference-scope" && element.AttributeValue(i) == "local") node.LocalReference = true;
                continue;
            }
            node._attributes.Add(new KeyValuePair<string, string>(name, element.AttributeValue(i)));
        }
        foreach (var child in element.Nodes) {
            if (child is SvgMarkupElement nested) node.Children.Add(Read(nested));
            else if (child is SvgMarkupText text) node.Children.Add(text.Value);
        }
        return node;
    }

    internal static CompactSvgNode Group(string attribute, string value) {
        var node = new CompactSvgNode("g"); node._attributes.Add(new KeyValuePair<string, string>(attribute, value));
        return node;
    }

    internal static CompactSvgNode Group(List<object> children) => new("g") { Children = children };

    internal static CompactSvgNode Definitions(List<object> children) => new("defs") { Children = children };

    internal string? this[string name] {
        get {
            foreach (var attribute in _attributes) if (attribute.Key == name) return attribute.Value;
            return null;
        }
        set {
            int index = 0;
            while (index < _attributes.Count && _attributes[index].Key != name) index++;
            if (index == _attributes.Count) index = -1;
            if (value == null) { if (index >= 0) _attributes.RemoveAt(index); }
            else if (index >= 0) _attributes[index] = new KeyValuePair<string, string>(name, value);
            else _attributes.Add(new KeyValuePair<string, string>(name, value));
        }
    }

    // The discarded child owns its contents exclusively. Keep the parent attributes
    // first and put the surviving tooltip ahead of the child's other content.
    internal void Absorb(CompactSvgNode child) {
        var title = child.Title ?? Title;
        Name = child.Name;
        Role = child.Role;
        _attributes.AddRange(child._attributes);
        Children = child.Children;
        if (title != null && (Children.Count == 0 || !ReferenceEquals(Children[0], title))) {
            Children.Remove(title);
            Children.Insert(0, title);
        }
    }

    /// <summary>Replaces this element while keeping its position in the tree.</summary>
    internal void Become(string name, IEnumerable<KeyValuePair<string, string>> attributes, List<object> children) {
        Name = name;
        Role = null;
        _attributes.Clear();
        _attributes.AddRange(attributes);
        Children = children;
    }

    internal bool Is(string name) => Name == name;

    internal bool IsShape => Name is "rect" or "path" or "ellipse" or "line";

    internal IEnumerable<CompactSvgNode> Elements() {
        foreach (var child in Children) if (child is CompactSvgNode node) yield return node;
    }

    internal IEnumerable<CompactSvgNode> DescendantsAndSelf() {
        var pending = new Stack<CompactSvgNode>();
        pending.Push(this);
        while (pending.Count > 0) {
            var node = pending.Pop();
            yield return node;
            for (var i = node.Children.Count - 1; i >= 0; i--) if (node.Children[i] is CompactSvgNode child) pending.Push(child);
        }
    }

    /// <summary>The tooltip element, which the renderer writes first.</summary>
    internal CompactSvgNode? Title {
        get {
            foreach (var child in Elements()) if (child.Is("title")) return child;
            return null;
        }
    }

    internal string? TitleText => Title is { } title ? title.Text : null;

    internal string Text {
        get {
            var text = new StringBuilder();
            foreach (var child in Children) if (child is string value) text.Append(value);
            return text.ToString();
        }
    }

    /// <summary>The only element besides the tooltip, or null when there are several, none, or text.</summary>
    internal CompactSvgNode? OnlyContent {
        get {
            CompactSvgNode? only = null;
            foreach (var child in Children) {
                if (child is not CompactSvgNode node) return null;
                if (node.Is("title")) continue;
                if (only != null) return null;
                only = node;
            }
            return only;
        }
    }

    internal bool HasContent {
        get {
            foreach (var child in Children) if (child is not CompactSvgNode node || !node.Is("title")) return true;
            return false;
        }
    }

    internal void Write(SvgMarkupWriter writer) {
        writer.StartElement(Name);
        foreach (var attribute in _attributes) writer.Attribute(attribute.Key, attribute.Value);
        if (Children.Count == 0 && Name is not ("title" or "text" or "style" or "g")) { writer.EndEmptyElement(); return; }
        writer.EndStartElement();
        foreach (var child in Children) {
            if (child is CompactSvgNode node) node.Write(writer);
            else writer.Text((string)child);
        }
        writer.EndElement();
    }
}
