namespace Watbrak;

internal static class Resources
{
    public static IEnumerable<string> Names(string prefix) =>
        typeof(Resources).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

    public static StreamReader Open(string name) =>
        new(typeof(Resources).Assembly.GetManifestResourceStream(name)!);
}
