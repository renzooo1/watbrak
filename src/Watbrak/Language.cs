using System.Globalization;
using YamlDotNet.RepresentationModel;

namespace Watbrak;

public sealed record Language(
    string Code,
    string Like,
    string Warn,
    string More,
    string Unknown,
    string Suspect,
    string Nothing,
    string Fill,
    string Help)
{
    public const string Default = "en";

    public static IReadOnlyList<string> Codes { get; } =
    [
        .. Resources.Names("languages/").Select(name => Path.GetFileNameWithoutExtension(name))
    ];

    public static Language Load(string code)
    {
        var name = $"languages/{code}.yaml";

        using var reader = Resources.Open(name);
        var yaml = new YamlStream();
        yaml.Load(reader);
        var root = (YamlMappingNode)yaml.Documents[0].RootNode;

        string Text(string key) => root.Children.TryGetValue(key, out var node) && node is YamlScalarNode { Value: { } value }
            ? value
            : throw new RuleException($"{name}: missing field '{key}'");

        return new Language(
            code,
            Text("like"),
            Text("warn"),
            Text("more"),
            Text("unknown"),
            Text("suspect"),
            Text("nothing"),
            Text("fill"),
            Text("help"));
    }

    public static string OfSystem() => Choose(
        Environment.GetEnvironmentVariable("LC_ALL"),
        Environment.GetEnvironmentVariable("LC_MESSAGES"),
        Environment.GetEnvironmentVariable("LANG"),
        CultureInfo.CurrentUICulture.Name);

    public static string Choose(params string?[] locales)
    {
        var code = locales
            .Select(locale => locale?.Split('_', '-', '.', '@')[0].ToLowerInvariant())
            .FirstOrDefault(code => !string.IsNullOrEmpty(code) && code is not ("c" or "posix"));

        return code is not null && Codes.Contains(code) ? code : Default;
    }
}
