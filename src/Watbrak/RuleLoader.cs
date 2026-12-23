using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Watbrak;

public static class RuleLoader
{
    public static IReadOnlyList<Rule> LoadBuiltIn() =>
    [
        .. Resources.Names("rules/").Select(name =>
        {
            using var reader = Resources.Open(name);
            return Parse(reader, name);
        })
    ];

    public static IReadOnlyList<Rule> LoadDirectory(string directory) =>
    [
        .. Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Where(path => Path.GetExtension(path) is ".yaml" or ".yml")
            .Order(StringComparer.Ordinal)
            .Select(path =>
            {
                using var reader = new StreamReader(path);
                return Parse(reader, path);
            })
    ];

    public static IReadOnlyList<Rule> Merge(IReadOnlyList<Rule> builtIn, IReadOnlyList<Rule> custom)
    {
        var customIds = custom.Select(rule => rule.Id).ToHashSet();
        return [.. custom, .. builtIn.Where(rule => !customIds.Contains(rule.Id))];
    }

    public static Rule Parse(TextReader reader, string source)
    {
        try
        {
            var yaml = new YamlStream();
            yaml.Load(reader);

            if (yaml.Documents.Count != 1)
            {
                throw new RuleException("expected one rule per file");
            }

            var root = Fields(yaml.Documents[0].RootNode, "the rule");
            var id = Required(root, "id");
            var match = Required(root, "match");
            var explanations = root
                .Where(field => field.Key is not ("id" or "match"))
                .ToDictionary(field => field.Key, field => ParseExplanation(field.Key, field.Value));

            if (explanations.Count == 0)
            {
                throw new RuleException("add a text for at least one language, such as 'nl' or 'en'");
            }

            return new Rule(id, match, explanations);
        }
        catch (Exception exception) when (exception is RuleException or YamlException)
        {
            throw new RuleException($"{source}: {exception.Message}");
        }
    }

    private static Explanation ParseExplanation(string language, YamlNode node)
    {
        if (language.Length != 2 || !language.All(char.IsAsciiLetterLower))
        {
            throw new RuleException($"unknown field '{language}'");
        }

        var fields = Fields(node, $"'{language}'", "say", "why", "like", "do");

        if (!fields.TryGetValue("do", out var steps) || steps is not YamlSequenceNode { Children.Count: > 0 } list)
        {
            throw new RuleException($"field 'do' in '{language}' must be a list with at least one step");
        }

        return new Explanation(
            Required(fields, "say"),
            Required(fields, "why"),
            Required(fields, "like"),
            [
                .. list.Select(item =>
                {
                    var step = Fields(item, "every step in 'do'", "text", "run", "warn");
                    return new Step(Required(step, "text"), Optional(step, "run"), Optional(step, "warn"));
                })
            ]);
    }

    private static Dictionary<string, YamlNode> Fields(YamlNode node, string name, params string[] known)
    {
        if (node is not YamlMappingNode mapping)
        {
            throw new RuleException($"{name} must have named fields");
        }

        var fields = mapping.Children.ToDictionary(field => field.Key.ToString(), field => field.Value);
        var unknown = fields.Keys.FirstOrDefault(key => known.Length > 0 && !known.Contains(key));

        return unknown is null ? fields : throw new RuleException($"unknown field '{unknown}'");
    }

    private static string Required(Dictionary<string, YamlNode> fields, string key) =>
        Optional(fields, key) ?? throw new RuleException($"missing field '{key}'");

    private static string? Optional(Dictionary<string, YamlNode> fields, string key)
    {
        if (!fields.TryGetValue(key, out var node))
        {
            return null;
        }

        return node is YamlScalarNode { Value: { } value } && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new RuleException($"field '{key}' must be text");
    }
}
