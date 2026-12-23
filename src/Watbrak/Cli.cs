using System.Reflection;

namespace Watbrak;

public static class Cli
{
    public const int Explained = 0;
    public const int NoMatch = 1;
    public const int Failed = 2;

    private static readonly TimeSpan QuietPause = TimeSpan.FromMilliseconds(300);

    public static int Run(
        string[] args,
        TextReader input,
        bool inputRedirected,
        TextWriter output,
        TextWriter error,
        string languageCode)
    {
        var json = false;
        var brief = false;
        var help = false;
        string? rulesDirectory = null;
        string? file = null;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-h" or "--help":
                    help = true;
                    break;
                case "--version":
                    output.WriteLine(Version());
                    return Explained;
                case "--json":
                    json = true;
                    break;
                case "--kort":
                    brief = true;
                    break;
                case "--taal" when i + 1 < args.Length:
                    languageCode = args[++i];
                    break;
                case "--rules" when i + 1 < args.Length:
                    rulesDirectory = args[++i];
                    break;
                case "--taal" or "--rules":
                    return Fail(error, $"{args[i]} needs a value");
                case var option when option.StartsWith('-') && option != "-":
                    return Fail(error, $"unknown option {option}, see watbrak --help");
                case var path when file is null:
                    file = path;
                    break;
                default:
                    return Fail(error, "only one file at a time");
            }
        }

        if (!Language.Codes.Contains(languageCode))
        {
            return Fail(error, $"unknown language {languageCode}, choose from: {string.Join(", ", Language.Codes)}");
        }

        var language = Language.Load(languageCode);

        if (help)
        {
            output.WriteLine(language.Help);
            return Explained;
        }

        if (file is null && !inputRedirected)
        {
            error.WriteLine(language.Help);
            return Failed;
        }

        if (Directory.Exists(file))
        {
            return Fail(error, $"{file} is a folder, not a file");
        }

        try
        {
            var rules = RuleLoader.LoadBuiltIn();

            if (rulesDirectory is not null)
            {
                rules = RuleLoader.Merge(rules, RuleLoader.LoadDirectory(rulesDirectory));
            }

            var scanner = new LogScanner(rules, language);
            using var reader = file is null or "-" ? null : new StreamReader(file);

            if (json)
            {
                while ((reader ?? input).ReadLine() is { } line)
                {
                    scanner.Read(line);
                }

                Output.WriteJson(output, scanner.Findings);
            }
            else if (reader is not null)
            {
                Explain(reader, scanner, language, brief, output, echo: false);
            }
            else
            {
                Explain(input, scanner, language, brief, output, echo: true);
            }

            return scanner.Findings.Count > 0 ? Explained : NoMatch;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or RuleException)
        {
            return Fail(error, exception.Message);
        }
    }

    private static void Explain(
        TextReader log,
        LogScanner scanner,
        Language language,
        bool brief,
        TextWriter output,
        bool echo)
    {
        var explained = false;

        void ExplainFirst()
        {
            Output.WriteFinding(output, scanner.Findings[0], language, brief);
            explained = true;
        }

        while (true)
        {
            string? line;

            if (echo && !explained && scanner.Findings.Count > 0)
            {
                var next = Task.Run(log.ReadLine);

                if (!next.Wait(QuietPause))
                {
                    ExplainFirst();
                }

                line = next.GetAwaiter().GetResult();
            }
            else
            {
                line = log.ReadLine();
            }

            if (line is null)
            {
                break;
            }

            if (echo)
            {
                output.WriteLine(line);
                output.Flush();
            }

            scanner.Read(line);
        }

        if (scanner.Findings.Count == 0)
        {
            Output.WriteUnknown(output, scanner.Suspect, language);
            return;
        }

        if (!explained)
        {
            ExplainFirst();
        }

        if (scanner.Findings.Count > 1)
        {
            Output.WriteMore(output, scanner.Findings.Count - 1, language);
        }
    }

    private static int Fail(TextWriter error, string message)
    {
        error.WriteLine($"watbrak: {message}");
        return Failed;
    }

    private static string Version() =>
        typeof(Cli).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
}
