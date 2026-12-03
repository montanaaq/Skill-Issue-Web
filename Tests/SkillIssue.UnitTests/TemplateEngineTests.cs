using SkillIssue.Templates;
using Xunit;

namespace SkillIssue.UnitTests;

public sealed class TemplateEngineTests : IDisposable
{
    private readonly string _folder = $"unit-{Guid.NewGuid():N}";
    private readonly string _directory;

    public TemplateEngineTests()
    {
        _directory = Path.Combine(AppContext.BaseDirectory, "Templates", _folder);
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public async Task ShouldPreserveStaticTemplateContent()
    {
        string file = await WriteTemplateAsync("<h1>Welcome</h1>\n<p>Find a team.</p>");

        string html = await TemplateEngine.RenderAsync(file, null, default);

        Assert.Equal("<h1>Welcome</h1>\n<p>Find a team.</p>", html);
    }

    [Fact]
    public async Task ShouldRenderParametersWithoutTheirDeclarations()
    {
        string file = await WriteTemplateAsync("{{#param title string}}<h1>{{title}}</h1>");
        var data = new TemplateData(new() { ["title"] = "Find a team" });

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal("<h1>Find a team</h1>", html);
    }

    [Fact]
    public async Task ShouldEscapeHtmlInDynamicValues()
    {
        string file = await WriteTemplateAsync("<p>{{value}}</p>");
        var data = new TemplateData(new() { ["value"] = "<script>\"x\" & 'y'</script>" });

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal("<p>&lt;script&gt;&quot;x&quot; &amp; &#39;y&#39;&lt;/script&gt;</p>", html);
    }

    [Fact]
    public async Task ShouldRenderNullValuesAsEmptyText()
    {
        string file = await WriteTemplateAsync("<p>{{value}}</p>");
        var data = new TemplateData(new() { ["value"] = null });

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal("<p></p>", html);
    }

    [Fact]
    public async Task ShouldReadNestedPropertiesAndPublicFields()
    {
        string file = await WriteTemplateAsync("{{user.Profile.Name}}:{{role.Item1}}");
        var data = new TemplateData(
            new()
            {
                ["user"] = new { Profile = new { Name = "Alice" } },
                ["role"] = ("Captain", 42),
            }
        );

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal("Alice:Captain", html);
    }

    [Theory]
    [InlineData(true, "visible")]
    [InlineData(false, "hidden")]
    public async Task ShouldSelectBooleanConditionBranches(bool show, string expected)
    {
        string file = await WriteTemplateAsync("{{#if show}}visible{{else}}hidden{{/if}}");
        var data = new TemplateData(new() { ["show"] = show });

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal(expected, html);
    }

    [Theory]
    [InlineData(true, "visible")]
    [InlineData(false, "")]
    public async Task ShouldSupportConditionsWithoutElse(bool show, string expected)
    {
        string file = await WriteTemplateAsync("{{#if show}}visible{{/if}}");
        var data = new TemplateData(new() { ["show"] = show });

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal(expected, html);
    }

    [Theory]
    [InlineData("Captain", "Captain", "captain")]
    [InlineData("Member", "Captain", "member")]
    [InlineData("captain", "Captain", "member")]
    [InlineData("", "", "captain")]
    [InlineData("Member", "", "member")]
    public async Task ShouldCompareStringConditionsCaseSensitively(
        string role,
        string literal,
        string expected
    )
    {
        string file = await WriteTemplateAsync(
            "{{#if role == \"" + literal + "\"}}captain{{else}}member{{/if}}"
        );
        var data = new TemplateData(new() { ["role"] = role });

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal(expected, html);
    }

    [Theory]
    [InlineData(true, true, "both")]
    [InlineData(true, false, "outer")]
    [InlineData(false, true, "neither")]
    public async Task ShouldMatchNestedConditionalBlocks(bool outer, bool inner, string expected)
    {
        string file = await WriteTemplateAsync(
            "{{#if outer}}{{#if inner}}both{{else}}outer{{/if}}{{else}}neither{{/if}}"
        );
        var data = new TemplateData(new() { ["outer"] = outer, ["inner"] = inner });

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal(expected, html);
    }

    [Fact]
    public async Task ShouldSkipValueLookupsAndIncludesInHiddenBranches()
    {
        string file = await WriteTemplateAsync(
            "{{#if show}}{{missing}}{{#foreach item in missing}}{{item}}{{/foreach}}"
                + "{{#include "
                + _folder
                + "/Missing.html}}{{else}}hidden{{/if}}"
        );
        var data = new TemplateData(new() { ["show"] = false });

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal("hidden", html);
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(2, "<b>1</b><b>2</b>")]
    public async Task ShouldRenderEveryCollectionItemInOrder(int count, string expected)
    {
        string file = await WriteTemplateAsync(
            "{{#foreach item in items}}<b>{{item}}</b>{{/foreach}}"
        );
        var data = new TemplateData(new() { ["items"] = Enumerable.Range(1, count).ToArray() });

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal(expected, html);
    }

    [Theory]
    [InlineData("{{#if show}}inside{{/if}}", "beforeinsideafter")]
    [InlineData("{{#if hide}}inside{{/if}}", "beforeafter")]
    [InlineData("{{#foreach item in items}}{{item}}{{/foreach}}", "before12after")]
    [InlineData("{{#foreach item in empty}}{{item}}{{/foreach}}", "beforeafter")]
    public async Task ShouldPreserveTextAroundControlBlocks(string block, string expected)
    {
        string file = await WriteTemplateAsync("before" + block + "after");
        var data = new TemplateData(
            new()
            {
                ["show"] = true,
                ["hide"] = false,
                ["items"] = new[] { 1, 2 },
                ["empty"] = Array.Empty<int>(),
            }
        );

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal(expected, html);
    }

    [Fact]
    public async Task ShouldRestoreLoopVariablesAfterNestedLoops()
    {
        string file = await WriteTemplateAsync(
            "{{#foreach item in groups}}{{item.Name}}{{#foreach item in item.Values}}{{item}}{{/foreach}}{{item.Name}}{{/foreach}}|{{item}}"
        );
        var data = new TemplateData(
            new()
            {
                ["groups"] = new[]
                {
                    new { Name = "A", Values = new[] { 1, 2 } },
                    new { Name = "B", Values = new[] { 3 } },
                },
                ["item"] = "root",
            }
        );

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal("A12AB3B|root", html);
    }

    [Fact]
    public async Task ShouldRemoveLoopLocalsAfterTheLoop()
    {
        string file = await WriteTemplateAsync(
            "{{#foreach item in items}}{{item}}{{/foreach}}{{item}}"
        );
        var data = new TemplateData(new() { ["items"] = new[] { 1 } });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TemplateEngine.RenderAsync(file, data, default)
        );
    }

    [Fact]
    public async Task ShouldIncludePartialsWithSharedParametersAndLoopVariables()
    {
        string partial = await WriteTemplateAsync("{{item}}:{{title}};", "Part.html");
        string file = await WriteTemplateAsync(
            "{{#foreach item in items}}{{#include " + partial + "}}{{/foreach}}"
        );
        var data = new TemplateData(new() { ["items"] = new[] { 1, 2 }, ["title"] = "Team" });

        string html = await TemplateEngine.RenderAsync(file, data, default);

        Assert.Equal("1:Team;2:Team;", html);
    }

    [Theory]
    [InlineData("../Secret.html")]
    [InlineData("/Secret.html")]
    [InlineData("components/../Secret.html")]
    [InlineData("components\\Secret.html")]
    [InlineData("Secret.txt")]
    public async Task ShouldRejectPathsOutsideTheTemplateSyntax(string path)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TemplateEngine.RenderAsync(path, null, default)
        );

        Assert.StartsWith("Invalid template path:", exception.Message);
    }

    [Fact]
    public async Task ShouldRejectInvalidIncludePaths()
    {
        string file = await WriteTemplateAsync("{{#include ../Secret.html}}");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TemplateEngine.RenderAsync(file, null, default)
        );

        Assert.Contains(file, exception.Message);
        Assert.Contains("{{#include ../Secret.html}}", exception.Message);
    }

    [Fact]
    public async Task ShouldRejectCircularIncludes()
    {
        string partial = await WriteTemplateAsync(
            "{{#include " + _folder + "/Main.html}}",
            "Part.html"
        );
        string file = await WriteTemplateAsync("{{#include " + partial + "}}");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TemplateEngine.RenderAsync(file, null, default)
        );

        Assert.Equal($"Circular include: {file}", exception.Message);
    }

    [Fact]
    public async Task ShouldReportMissingTemplateFiles()
    {
        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            TemplateEngine.RenderAsync($"{_folder}/Missing.html", null, default)
        );
    }

    [Theory]
    [InlineData("{{missing}}")]
    [InlineData("{{value.Missing}}")]
    [InlineData("{{value.Child.Name}}")]
    public async Task ShouldRejectMissingTemplateValues(string template)
    {
        string file = await WriteTemplateAsync(template);
        var data = new TemplateData(new() { ["value"] = new { Child = (object?)null } });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TemplateEngine.RenderAsync(file, data, default)
        );

        Assert.Contains(file, exception.Message);
        Assert.Contains(template, exception.Message);
    }

    [Theory]
    [InlineData("{{#if value}}yes{{/if}}")]
    [InlineData("{{#if value == \"Captain\"}}yes{{/if}}")]
    public async Task ShouldRejectConditionsWithIncorrectValueTypes(string template)
    {
        string file = await WriteTemplateAsync(template);
        var data = new TemplateData(new() { ["value"] = 42 });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TemplateEngine.RenderAsync(file, data, default)
        );
    }

    [Theory]
    [InlineData(null)]
    [InlineData("text")]
    [InlineData(42)]
    public async Task ShouldRejectValuesThatAreNotLoopCollections(object? value)
    {
        string file = await WriteTemplateAsync("{{#foreach item in items}}{{item}}{{/foreach}}");
        var data = new TemplateData(new() { ["items"] = value });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TemplateEngine.RenderAsync(file, data, default)
        );
    }

    [Theory]
    [InlineData("{{", false)]
    [InlineData("{{}}", false)]
    [InlineData("{{#unknown value}}", false)]
    [InlineData("{{#param title}}", false)]
    [InlineData("{{else}}", false)]
    [InlineData("{{/if}}", false)]
    [InlineData("{{/foreach}}", false)]
    [InlineData("{{#if show}}unclosed", false)]
    [InlineData("{{#foreach item in items}}unclosed", false)]
    [InlineData("{{#if show}}{{/foreach}}", false)]
    [InlineData("{{#unknown value}}", true)]
    public async Task ShouldRejectMalformedTagsAndUnbalancedBlocks(string template, bool hidden)
    {
        if (hidden)
        {
            template = "{{#if show}}" + template + "{{/if}}";
        }

        string file = await WriteTemplateAsync(template);
        var data = new TemplateData(new() { ["show"] = !hidden, ["items"] = new[] { 1 } });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TemplateEngine.RenderAsync(file, data, default)
        );

        Assert.Contains(file, exception.Message);
        Assert.Contains("offset", exception.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldHonorRenderCancellation(bool cancelBeforeStart)
    {
        string file = await WriteTemplateAsync("{{#foreach item in items}}{{item}}{{/foreach}}");
        using var cancellation = new CancellationTokenSource();
        bool enumerationStarted = false;
        var data = new TemplateData(new() { ["items"] = ReadItems() });

        if (cancelBeforeStart)
        {
            cancellation.Cancel();
        }

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            TemplateEngine.RenderAsync(file, data, cancellation.Token)
        );

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        Assert.Equal(!cancelBeforeStart, enumerationStarted);

        IEnumerable<int> ReadItems()
        {
            enumerationStarted = true;
            yield return 1;
            cancellation.Cancel();
            yield return 2;
        }
    }

    private async Task<string> WriteTemplateAsync(string template, string name = "Main.html")
    {
        await File.WriteAllTextAsync(Path.Combine(_directory, name), template);
        return $"{_folder}/{name}";
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    private sealed class TemplateData(Dictionary<string, object?> values) : ITemplateData
    {
        public (bool Found, object? Value) ReadValue(string name)
        {
            bool found = values.TryGetValue(name, out object? value);
            return (found, value);
        }
    }
}
