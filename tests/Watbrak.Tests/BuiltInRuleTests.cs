namespace Watbrak.Tests;

public class BuiltInRuleTests
{
    private static readonly string LogDirectory = Path.Combine(AppContext.BaseDirectory, "logs");
    private static readonly IReadOnlyList<Rule> Rules = RuleLoader.LoadBuiltIn();

    [Fact]
    public void Every_rule_has_a_unique_id_and_a_test_log()
    {
        var logs = Directory.GetFiles(LogDirectory).Select(path => Path.GetFileNameWithoutExtension(path)).Order();

        Assert.Equal(logs, Rules.Select(rule => rule.Id).Order());
    }

    [Fact]
    public void Every_rule_is_written_in_every_language()
    {
        Assert.All(Rules, rule => Assert.Equal(Language.Codes.Order(), rule.Languages.Order()));
    }

    [Theory]
    [InlineData("port-in-use", "Poort 3000 is al bezet door een ander programma.")]
    [InlineData("node-package-missing", "Je code gebruikt het pakket @scope/tools, maar dat is niet geïnstalleerd.")]
    [InlineData("node-file-missing", "Node zoekt het bestand /app/dist/server.js, maar dat bestaat niet.")]
    [InlineData("npm-missing-script", "Het npm-script devv bestaat niet.")]
    [InlineData("npm-peer-conflict", "Twee pakketten willen elk een andere versie van hetzelfde pakket.")]
    [InlineData("dotnet-port-in-use", "Je .NET-app kan niet starten, want poort 5000 is al bezet.")]
    [InlineData("dotnet-type-missing", "De compiler weet niet wat Foo is.")]
    [InlineData("dotnet-sdk-missing", "Dit project vraagt om .NET SDK 7.0.100, en die heb je niet.")]
    [InlineData("nuget-package-missing", "NuGet kan het pakket Does.Not.Exist nergens vinden.")]
    [InlineData("dotnet-project-missing", "In deze map staat geen .NET-project.")]
    [InlineData("docker-daemon-down", "Docker staat waarschijnlijk niet aan.")]
    [InlineData("docker-port-in-use", "Docker wil poort 8080 gebruiken, maar die is al bezet.")]
    [InlineData("docker-image-missing", "Docker mag of kan de image my-app niet ophalen.")]
    [InlineData("docker-name-in-use", "Er is al een container met de naam web.")]
    [InlineData("disk-full", "De schijf is vol.")]
    [InlineData("git-not-a-repository", "Deze map hoort niet bij een git-project.")]
    [InlineData("git-push-rejected", "Je push naar main is geweigerd, want online staat nieuwer werk.")]
    [InlineData("git-merge-conflict", "Git weet niet welke versie van src/my file.txt het moet bewaren.")]
    [InlineData("git-ssh-denied", "De server herkent je SSH-sleutel niet.")]
    [InlineData("git-no-upstream", "De branch feat staat alleen nog op jouw computer.")]
    [InlineData("vite-already-running", "Vite draait al voor dit project, op http://localhost:5173/.")]
    [InlineData("import-file-missing", "src/app.js importeert ./pryce.js, maar dat bestand is niet te vinden.")]
    [InlineData("import-name-missing", "Je importeert getPryce uit src/price.js, maar dat zit er niet in.")]
    [InlineData("node-export-missing", "Je importeert nope uit fs, maar dat zit er niet in.")]
    [InlineData("require-in-module", "Dit bestand gebruikt require, maar het moet hier met import.")]
    [InlineData("read-from-nothing", "Je code vraagt b op van iets dat leeg is (null).")]
    [InlineData("connection-refused", "Je code kan geen verbinding maken met poort 5432, want daar luistert niemand.")]
    [InlineData("git-workflow-scope", "Je push is geweigerd, want je login mag geen GitHub Actions-bestanden wijzigen.")]
    public void Log_is_explained_by_only_its_own_rule(string id, string say)
    {
        var finding = Assert.Single(Scan(File.ReadAllText(Path.Combine(LogDirectory, id + ".log"))));

        Assert.Equal(id, finding.Id);
        Assert.Equal(say, finding.Say);
    }

    [Theory]
    [InlineData("Error [ERR_MODULE_NOT_FOUND]: Cannot find package 'left-pad' imported from /app/a.mjs", "node-package-missing", "left-pad")]
    [InlineData("Error: Cannot find module './config'", "node-file-missing", "./config")]
    [InlineData(@"Error: Cannot find module 'C:\app\server.js'", "node-file-missing", @"C:\app\server.js")]
    [InlineData("Error: listen EADDRINUSE: address already in use 127.0.0.1:8080", "port-in-use", "8080")]
    [InlineData("npm ERR! Missing script: \"start\"", "npm-missing-script", "start")]
    [InlineData("ports are not available: exposing port TCP 0.0.0.0:5432 -> 0.0.0.0:0: listen tcp 0.0.0.0:5432: bind: address already in use", "docker-port-in-use", "5432")]
    [InlineData(" ! [rejected]        feat -> feat (non-fast-forward)", "git-push-rejected", "feat")]
    public void Other_forms_of_the_same_error_are_explained(string line, string id, string detail)
    {
        var finding = Assert.Single(Scan(line));

        Assert.Equal(id, finding.Id);
        Assert.Contains(detail, finding.Say);
    }

    private static IReadOnlyList<Finding> Scan(string log)
    {
        var scanner = new LogScanner(Rules, Language.Load("nl"));

        foreach (var line in log.Split('\n'))
        {
            scanner.Read(line);
        }

        return scanner.Findings;
    }
}
