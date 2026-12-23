using System.Text.RegularExpressions;

namespace Watbrak;

public sealed partial class LogScanner(IReadOnlyList<Rule> rules, Language language)
{
    private readonly HashSet<(string Id, string Say)> _seen = [];
    private readonly List<Finding> _findings = [];
    private int _lineNumber;

    public IReadOnlyList<Finding> Findings => _findings;

    public string? Suspect { get; private set; }

    public void Read(string rawLine)
    {
        _lineNumber++;
        var line = ControlCharacters().Replace(AnsiSequences().Replace(rawLine, ""), "");

        foreach (var rule in rules)
        {
            if (rule.Explain(line, _lineNumber, language) is { } finding && _seen.Add((finding.Id, finding.Say)))
            {
                _findings.Add(finding);
            }
        }

        if (Suspect is null && LooksLikeError().IsMatch(line))
        {
            Suspect = line.Trim();
        }
    }

    [GeneratedRegex(@"\x1B(\[[0-?]*[ -/]*[@-~]|\][^\x07\x1B]*(\x07|\x1B\\))")]
    private static partial Regex AnsiSequences();

    [GeneratedRegex(@"[\p{Cc}-[\t]]")]
    private static partial Regex ControlCharacters();

    [GeneratedRegex(@"(?<!\b0 )\b(error|fatal|failed|exception|denied|cannot)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LooksLikeError();
}
