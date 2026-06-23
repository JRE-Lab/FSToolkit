using System.Collections.Generic;

namespace FSToolkit.Core.Actions;

public sealed record ActionParameter(string Name, string Label, ActionParameterKind Kind, bool Required = true, string? DefaultValue = null, string? HelpText = null, IReadOnlyList<string>? Choices = null);
