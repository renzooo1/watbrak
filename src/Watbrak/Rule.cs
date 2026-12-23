using System.Text.RegularExpressions;

namespace Watbrak;

public sealed record Explanation(string Say, string Why, string Like, IReadOnlyList<Step> Do);

public sealed partial class Rule
{
    private readonly Regex _match;
    private readonly IReadOnlyDictionary<string, Explanation> _explanations;

    public Rule(string id, string match, IReadOnlyDictionary<string, Explanation> explanations)
    {
        Id = id;
        _explanations = explanations;

        try
        {
            _match = new Regex(match, RegexOptions.NonBacktracking | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            throw new RuleException($"invalid match: {exception.Message}");
        }

        var groups = _match.GetGroupNames();
        var unknown = explanations.Values
            .SelectMany(Texts)
            .SelectMany(text => Placeholder().Matches(text))
            .Select(placeholder => placeholder.Groups[1].Value)
            .FirstOrDefault(name => !groups.Contains(name));

        if (unknown is not null)
        {
            throw new RuleException($"{{{unknown}}} has no matching group (?<{unknown}>...) in match");
        }
    }

    public string Id { get; }

    public IEnumerable<string> Languages => _explanations.Keys;

    public Finding? Explain(string line, int lineNumber, Language language)
    {
        var match = _match.Match(line);

        if (!match.Success)
        {
            return null;
        }

        var explanation = _explanations.GetValueOrDefault(language.Code)
            ?? _explanations.GetValueOrDefault(Language.Default)
            ?? _explanations.Values.First();

        return new Finding(
            Id,
            Fill(explanation.Say, match),
            Fill(explanation.Why, match),
            Fill(explanation.Like, match),
            [
                .. explanation.Do.Select(step => new Step(
                    Fill(step.Text, match),
                    step.Run is null ? null : Fill(step.Run, match, value => Argument(value, language.Fill)),
                    step.Warn is null ? null : Fill(step.Warn, match)))
            ],
            lineNumber);
    }

    private static IEnumerable<string> Texts(Explanation explanation) =>
    [
        explanation.Say,
        explanation.Why,
        explanation.Like,
        .. explanation.Do.SelectMany(step => new[] { step.Text, step.Run ?? "", step.Warn ?? "" })
    ];

    private static string Fill(string text, Match match, Func<string, string>? transform = null) =>
        Placeholder().Replace(text, placeholder =>
        {
            var value = match.Groups[placeholder.Groups[1].Value].Value;
            return transform is null ? value : transform(value);
        });

    private static string Argument(string value, string fallback)
    {
        if (SafeArgument().IsMatch(value))
        {
            return value;
        }

        return QuotableArgument().IsMatch(value) ? $"'{value}'" : fallback;
    }

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"^[\w@./][\w@./:+-]*\z")]
    private static partial Regex SafeArgument();

    [GeneratedRegex(@"^[^'\-\p{Cc}][^'\p{Cc}]*\z")]
    private static partial Regex QuotableArgument();
}

public sealed class RuleException(string message) : Exception(message);
