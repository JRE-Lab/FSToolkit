using System;

namespace FSToolkit.Core.Actions;

public sealed record ActionOutput(DateTimeOffset Timestamp, ActionOutputKind Kind, string Text);
