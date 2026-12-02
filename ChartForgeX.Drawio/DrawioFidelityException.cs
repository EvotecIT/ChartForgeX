using System;
using System.Collections.Generic;

namespace ChartForgeX.Drawio;

/// <summary>Indicates that a strict draw.io projection encountered a fidelity loss.</summary>
public sealed class DrawioFidelityException : InvalidOperationException {
    internal DrawioFidelityException(DrawioDiagnostic loss, IReadOnlyList<DrawioDiagnostic> diagnostics)
        : base("The draw.io page cannot be rendered losslessly. " + loss.Message) {
        Diagnostic = loss;
        Diagnostics = diagnostics;
    }

    /// <summary>Gets the first reported fidelity loss.</summary>
    public DrawioDiagnostic Diagnostic { get; }

    /// <summary>Gets the diagnostics from the rejected projection.</summary>
    public IReadOnlyList<DrawioDiagnostic> Diagnostics { get; }
}
