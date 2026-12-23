namespace Watbrak;

public sealed record Finding(
    string Id,
    string Say,
    string Why,
    string Like,
    IReadOnlyList<Step> Do,
    int Line);

public sealed record Step(string Text, string? Run, string? Warn);
