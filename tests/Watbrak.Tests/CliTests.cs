using System.Text.Json;

namespace Watbrak.Tests;

public sealed class CliTests : IDisposable
{
    private const string PortError = "Error: listen EADDRINUSE: address already in use :::3000";
    private const string DiskError = "write /tmp/x: no space left on device";
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("watbrak-");

    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public void Piped_log_is_passed_through_and_explained()
    {
        var (exitCode, output, _) = Run($"start\n{PortError}\n    at stack");

        Assert.Equal(Cli.Explained, exitCode);
        Assert.Equal(
            """
            start
            Error: listen EADDRINUSE: address already in use :::3000
                at stack

            Poort 3000 is al bezet door een ander programma.
            Vaak draait je app nog in een ander terminalvenster.
            Vergelijk het met: Je wilt parkeren, maar er staat al een auto op die plek.

            1. Kijk welk programma de poort gebruikt
               lsof -i :3000
            2. Stop dat programma, of start je app op een andere poort


            """.ReplaceLineEndings(),
            output);
    }

    [Fact]
    public void File_is_explained_without_repeating_it()
    {
        var (exitCode, output, _) = Run(null, Write("app.log", PortError));

        Assert.Equal(Cli.Explained, exitCode);
        Assert.Contains("Poort 3000", output);
        Assert.DoesNotContain("EADDRINUSE", output);
    }

    [Fact]
    public void Brief_shows_the_sentence_and_the_first_step()
    {
        var (_, output, _) = Run(null, "--kort", Write("app.log", PortError));

        Assert.Equal(
            """

            Poort 3000 is al bezet door een ander programma.

            1. Kijk welk programma de poort gebruikt
               lsof -i :3000


            """.ReplaceLineEndings(),
            output);
    }

    [Fact]
    public void Language_can_be_chosen()
    {
        var (_, output, _) = Run(PortError, "--taal", "en");

        Assert.Contains("Port 3000 is already in use by another program.", output);
        Assert.Contains("Compare it to: ", output);
    }

    [Fact]
    public void Only_the_first_error_is_explained_and_the_others_are_counted()
    {
        var (_, output, _) = Run($"{DiskError}\n\e[31m{PortError}\e[0m\n{PortError}");

        Assert.Contains("De schijf is vol.", output);
        Assert.DoesNotContain("Poort 3000", output);
        Assert.Contains("Ook herkend: 1.", output);
    }

    [Fact]
    public async Task Running_program_is_explained_before_it_stops()
    {
        using var stopped = new ManualResetEventSlim();
        using var input = new RunningProgram(PortError, stopped);
        var written = new StringWriter();
        var output = TextWriter.Synchronized(written);

        string Written()
        {
            lock (output)
            {
                return written.ToString();
            }
        }

        var run = Task.Run(() => Cli.Run([], input, true, output, TextWriter.Null, "nl"), TestContext.Current.CancellationToken);
        var explained = SpinWait.SpinUntil(() => Written().Contains("Poort 3000"), TimeSpan.FromSeconds(10));
        stopped.Set();

        Assert.True(explained);
        Assert.Equal(Cli.Explained, await run);
        Assert.Single(Written().Split('\n'), line => line.StartsWith("Poort 3000"));
        Assert.Contains("last line", Written());
    }

    [Theory]
    [InlineData("hello\nfatal: something odd\nerror: later", "Deze regel lijkt het belangrijkst:", "  fatal: something odd")]
    [InlineData("Build failed in 3s\n  [PARSE_ERROR] Expected `}`", "Deze regel lijkt het belangrijkst:", "  [PARSE_ERROR] Expected `}`")]
    [InlineData("start\nSyntaxError: Unexpected token", "Deze regel lijkt het belangrijkst:", "  SyntaxError: Unexpected token")]
    [InlineData("Build done\n0 errors\n0 failed", "Ik zie ook geen regel", "")]
    public void Unknown_error_is_admitted(string log, string message, string suspect)
    {
        var (exitCode, output, _) = Run(null, Write("app.log", log));

        Assert.Equal(Cli.NoMatch, exitCode);
        Assert.Contains("Deze fout ken ik nog niet.", output);
        Assert.Contains(message, output);
        Assert.EndsWith(suspect, output.TrimEnd());
    }

    [Fact]
    public void Json_contains_all_fields_of_all_errors()
    {
        var (exitCode, output, _) = Run($"first line\n{PortError}\n{DiskError}", "--json");
        var findings = JsonDocument.Parse(output).RootElement;
        var port = findings[0];

        Assert.Equal(Cli.Explained, exitCode);
        Assert.Equal(2, findings.GetArrayLength());
        Assert.Equal("port-in-use", port.GetProperty("id").GetString());
        Assert.StartsWith("Poort 3000", port.GetProperty("say").GetString());
        Assert.StartsWith("Vaak draait", port.GetProperty("why").GetString());
        Assert.StartsWith("Je wilt parkeren", port.GetProperty("like").GetString());
        Assert.Equal("lsof -i :3000", port.GetProperty("do")[0].GetProperty("run").GetString());
        Assert.False(port.GetProperty("do")[1].TryGetProperty("run", out _));
        Assert.Equal(2, port.GetProperty("line").GetInt32());
        Assert.StartsWith("Verwijdert", findings[1].GetProperty("do")[2].GetProperty("warn").GetString());
    }

    [Fact]
    public void Json_without_match_is_an_empty_list()
    {
        var (exitCode, output, _) = Run("something odd", "--json");

        Assert.Equal(Cli.NoMatch, exitCode);
        Assert.Equal("[]", output.Trim());
    }

    [Fact]
    public void Custom_rule_replaces_built_in_rule_with_same_id()
    {
        Write("port.yaml", "id: port-in-use\nmatch: EADDRINUSE\nnl:\n  say: Mijn regel\n  why: x\n  like: x\n  do: [{ text: x }]");

        var (_, output, _) = Run(PortError, "--rules", _directory.FullName);

        Assert.Contains("Mijn regel", output);
        Assert.DoesNotContain("Poort 3000", output);
    }

    [Theory]
    [InlineData("--nope")]
    [InlineData("--rules")]
    [InlineData("--taal")]
    [InlineData("--taal", "xx")]
    [InlineData("missing.log")]
    [InlineData(".")]
    [InlineData("--rules", "missing-folder")]
    [InlineData("one.log", "two.log")]
    public void Bad_arguments_fail_with_a_message(params string[] args)
    {
        var (exitCode, output, error) = Run(PortError, args);

        Assert.Equal(Cli.Failed, exitCode);
        Assert.Empty(output);
        Assert.StartsWith("watbrak: ", error);
    }

    [Fact]
    public void Without_input_the_help_is_shown()
    {
        var (exitCode, _, error) = Run(null);

        Assert.Equal(Cli.Failed, exitCode);
        Assert.Contains("Gebruik:", error);
    }

    private string Write(string name, string content)
    {
        var path = Path.Combine(_directory.FullName, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static (int ExitCode, string Output, string Error) Run(string? input, params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = Cli.Run(args, new StringReader(input ?? ""), input is not null, output, error, "nl");
        return (exitCode, output.ToString(), error.ToString());
    }

    private sealed class RunningProgram(string firstLine, ManualResetEventSlim stopped) : TextReader
    {
        private int _line;

        public override string? ReadLine()
        {
            switch (_line++)
            {
                case 0:
                    return firstLine;
                case 1:
                    stopped.Wait();
                    return "last line";
                default:
                    return null;
            }
        }
    }
}
