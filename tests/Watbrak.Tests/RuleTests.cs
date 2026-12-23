namespace Watbrak.Tests;

public class RuleTests
{
    private const string Valid = """
        id: demo
        match: 'boom (?<what>.+)'
        nl:
          say: '{what} is stuk'
          why: 'Iets raakte {what}'
          like: 'Een lekke band'
          do:
            - text: 'Maak {what}'
              run: 'fix {what}'
              warn: 'Kan {what} wissen'
            - text: 'Klaar'
        """;

    [Fact]
    public void Placeholders_are_filled_everywhere()
    {
        var finding = Explain("disk", "nl");

        Assert.Equal("disk is stuk", finding.Say);
        Assert.Equal("Iets raakte disk", finding.Why);
        Assert.Equal("Een lekke band", finding.Like);
        Assert.Equal([new Step("Maak disk", "fix disk", "Kan disk wissen"), new Step("Klaar", null, null)], finding.Do);
        Assert.Equal(7, finding.Line);
    }

    [Fact]
    public void Rule_without_the_chosen_language_uses_one_it_has()
    {
        Assert.Equal("disk is stuk", Explain("disk", "en").Say);
    }

    [Theory]
    [InlineData("src/app.ts", "fix src/app.ts")]
    [InlineData("a b", "fix 'a b'")]
    [InlineData("x; rm -rf ~", "fix 'x; rm -rf ~'")]
    [InlineData("$(whoami)", "fix '$(whoami)'")]
    [InlineData("it's", "fix <zelf invullen>")]
    [InlineData("--force", "fix <zelf invullen>")]
    public void Log_values_are_safe_in_commands(string value, string run)
    {
        Assert.Equal(run, Explain(value, "nl").Do[0].Run);
    }

    [Theory]
    [InlineData("why:", "waarom:", "unknown field 'waarom'")]
    [InlineData("nl:", "dutch:", "unknown field 'dutch'")]
    [InlineData("id: demo", "", "missing field 'id'")]
    [InlineData("  like: 'Een lekke band'", "", "missing field 'like'")]
    [InlineData("(?<what>.+)", "(?<what>.+", "invalid match")]
    [InlineData("fix {what}", "fix {who}", "{who} has no matching group")]
    [InlineData("- text: 'Klaar'", "- Klaar", "every step in 'do' must have named fields")]
    public void Broken_rule_is_reported_with_its_file_name(string find, string replace, string message)
    {
        var exception = Assert.Throws<RuleException>(() => Parse(Valid.Replace(find, replace)));

        Assert.StartsWith("demo.yaml: ", exception.Message);
        Assert.Contains(message, exception.Message);
    }

    [Theory]
    [InlineData("nl", null, "nl_NL.UTF-8")]
    [InlineData("en", null, "en_US.UTF-8", "nl-NL")]
    [InlineData("nl", "", "C.UTF-8", "nl-NL")]
    [InlineData("en", "fr_FR.UTF-8")]
    [InlineData("en", null, "")]
    public void Language_follows_the_system(string expected, params string?[] locales)
    {
        Assert.Equal(expected, Language.Choose(locales));
    }

    private static Finding Explain(string value, string language) =>
        Parse(Valid).Explain("boom " + value, 7, Language.Load(language))!;

    private static Rule Parse(string yaml) => RuleLoader.Parse(new StringReader(yaml), "demo.yaml");
}
