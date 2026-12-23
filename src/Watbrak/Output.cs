using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Watbrak;

public static class Output
{
    private static readonly OutputJsonContext Json = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });

    public static void WriteFinding(TextWriter output, Finding finding, Language language, bool brief)
    {
        output.WriteLine();
        output.WriteLine(finding.Say);

        if (!brief)
        {
            output.WriteLine(finding.Why);
            output.WriteLine(language.Like.Replace("{text}", finding.Like));
        }

        output.WriteLine();

        var steps = brief ? finding.Do.Take(1) : finding.Do;

        foreach (var (index, step) in steps.Index())
        {
            var number = $"{index + 1}. ";
            var indent = new string(' ', number.Length);
            output.WriteLine(number + step.Text);

            if (step.Run is not null)
            {
                output.WriteLine(indent + step.Run);
            }

            if (step.Warn is not null)
            {
                output.WriteLine(indent + language.Warn.Replace("{text}", step.Warn));
            }
        }

        output.WriteLine();
        output.Flush();
    }

    public static void WriteMore(TextWriter output, int count, Language language) =>
        output.WriteLine(language.More.Replace("{count}", count.ToString()));

    public static void WriteUnknown(TextWriter output, string? suspect, Language language)
    {
        output.WriteLine();
        output.WriteLine(language.Unknown);
        output.WriteLine(suspect is null ? language.Nothing : language.Suspect);

        if (suspect is not null)
        {
            output.WriteLine("  " + suspect);
        }
    }

    public static void WriteJson(TextWriter output, IReadOnlyList<Finding> findings) =>
        output.WriteLine(JsonSerializer.Serialize(findings, Json.IReadOnlyListFinding));
}

[JsonSerializable(typeof(IReadOnlyList<Finding>))]
internal sealed partial class OutputJsonContext : JsonSerializerContext;
