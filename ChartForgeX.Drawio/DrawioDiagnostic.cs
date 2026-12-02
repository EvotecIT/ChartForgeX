using System;

namespace ChartForgeX.Drawio;

/// <summary>Whether a draw.io document could be read or rendered faithfully.</summary>
public enum DrawioDiagnosticSeverity
{
    /// <summary>Describes a source feature handled according to the static rendering policy.</summary>
    Information,

    /// <summary>A supported preview can be produced with an omission or approximation.</summary>
    Warning,

    /// <summary>The document, page, or requested rendering cannot be processed.</summary>
    Error
}

/// <summary>Identifies a draw.io import or rendering issue at the document, page, or cell level.</summary>
public sealed class DrawioDiagnostic
{
    internal DrawioDiagnostic(string code, string message, DrawioDiagnosticSeverity severity, string? pageId, string? cellId)
    {
        Code = code;
        Message = message;
        Severity = severity;
        PageId = pageId;
        CellId = cellId;
    }

    /// <summary>A machine-readable identifier for the issue.</summary>
    public string Code { get; }

    /// <summary>A description of the affected operation or feature.</summary>
    public string Message { get; }

    /// <summary>The impact on the requested operation.</summary>
    public DrawioDiagnosticSeverity Severity { get; }

    /// <summary>The ID of the affected page, when known.</summary>
    public string? PageId { get; }

    /// <summary>The page-scoped ID of the affected cell, when known.</summary>
    public string? CellId { get; }
}

/// <summary>A draw.io input could not be decoded or validated.</summary>
public sealed class DrawioImportException : FormatException
{
    internal DrawioImportException(DrawioDiagnostic diagnostic, Exception? innerException = null)
        : base(diagnostic.Message, innerException)
    {
        Diagnostic = diagnostic;
    }

    /// <summary>The reason the import failed.</summary>
    public DrawioDiagnostic Diagnostic { get; }
}
