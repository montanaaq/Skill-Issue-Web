using SkillIssue.Http;
using SkillIssue.Http.Routing;
using SkillIssue.Modules.Users.Models;
using Xunit;

namespace SkillIssue.UnitTests;

public sealed class RouterTests
{
    [Theory]
    [InlineData("/", "/")]
    [InlineData("/teams", "/teams")]
    [InlineData("/teams/", "//teams//")]
    public void ShouldMatchRegisteredRoutes(string template, string path)
    {
        var router = new Router();
        RequestDelegate handler = _ => Task.CompletedTask;
        router.Map("get", template, handler);

        var match = router.Match("GET", path);

        Assert.NotNull(match);
        Assert.Same(handler, match.Handler);
        Assert.Empty(match.Values);
        Assert.Empty(match.AllowedMethods);
        Assert.Equal([UserRole.User, UserRole.Admin], match.AllowedRoles);
    }

    [Theory]
    [InlineData("alice", "alice")]
    [InlineData("%D0%90%D0%BD%D0%BD%D0%B0", "Анна")]
    [InlineData("a%2Fb", "a/b")]
    [InlineData("a%252Fb", "a%2Fb")]
    public void ShouldDecodeRouteParametersOnce(string encodedName, string expectedName)
    {
        var router = new Router();
        router.Map("GET", "/teams/{teamId}/members/{name}", _ => Task.CompletedTask);

        var match = router.Match("GET", $"/teams/42/members/{encodedName}");

        Assert.NotNull(match);
        Assert.Equal(2, match.Values.Count);
        Assert.Equal("42", match.Values["teamId"]);
        Assert.Equal(expectedName, match.Values["name"]);
    }

    [Fact]
    public void ShouldPreferStaticRoutesOverParameters()
    {
        var router = new Router();
        static Task parameterHandler(RequestContext _) => Task.CompletedTask;
        RequestDelegate staticHandler = _ => Task.CompletedTask;
        router.Map("GET", "/teams/{id}", parameterHandler);
        router.Map("GET", "/teams/mine", staticHandler);

        var match = router.Match("GET", "/teams/mine");

        Assert.NotNull(match);
        Assert.Same(staticHandler, match.Handler);
        Assert.Empty(match.Values);
    }

    [Theory]
    [InlineData("/unknown")]
    [InlineData("/teams/42/members")]
    [InlineData("/teams")]
    [InlineData("/Teams/42")]
    public void ShouldReturnNoMatchForUnknownPaths(string path)
    {
        var router = new Router();
        router.Map("GET", "/teams/{id}", _ => Task.CompletedTask);

        Assert.Null(router.Match("GET", path));
    }

    [Fact]
    public void ShouldReportAllowedMethodsForKnownPaths()
    {
        var router = new Router();
        router.Map("POST", "/teams/{teamId}", _ => Task.CompletedTask);
        router.Map("GET", "/teams/{id}", _ => Task.CompletedTask);
        router.Map("HEAD", "/teams/{id}", _ => Task.CompletedTask);
        router.Map("DELETE", "/other", _ => Task.CompletedTask);

        var match = router.Match("PUT", "/teams/42");

        Assert.NotNull(match);
        Assert.Null(match.Handler);
        Assert.Equal(["GET", "HEAD", "POST"], match.AllowedMethods);
        Assert.Empty(match.Values);
        Assert.Empty(match.AllowedRoles);
    }

    [Fact]
    public void ShouldUseTheGetHandlerForHeadRequests()
    {
        var router = new Router();
        RequestDelegate handler = _ => Task.CompletedTask;
        router.Map("GET", "/teams/{id}", handler, UserRole.Guest);

        var match = router.Match("HEAD", "/teams/42");

        Assert.NotNull(match);
        Assert.Same(handler, match.Handler);
        Assert.Equal("42", match.Values["id"]);
        Assert.Equal(new[] { UserRole.Guest }, match.AllowedRoles);
    }

    [Fact]
    public void ShouldRejectHeadWhenOnlyPostIsRegistered()
    {
        var router = new Router();
        router.Map("POST", "/teams", _ => Task.CompletedTask);

        var match = router.Match("HEAD", "/teams");

        Assert.NotNull(match);
        Assert.Null(match.Handler);
        Assert.Equal(new[] { "POST" }, match.AllowedMethods);
        Assert.Empty(match.Values);
        Assert.Empty(match.AllowedRoles);
    }

    [Fact]
    public void ShouldPreferAnExplicitHeadHandler()
    {
        var router = new Router();
        static Task getHandler(RequestContext _) => Task.CompletedTask;
        RequestDelegate headHandler = _ => Task.CompletedTask;
        router.Map("GET", "/teams/{id}", getHandler);
        router.Map("HEAD", "/teams/{id}", headHandler, UserRole.Admin);

        var match = router.Match("HEAD", "/teams/42");

        Assert.NotNull(match);
        Assert.Same(headHandler, match.Handler);
        Assert.Equal("42", match.Values["id"]);
        Assert.Equal([UserRole.Admin], match.AllowedRoles);
    }

    [Fact]
    public void ShouldCopyExplicitRolesWhenRegisteringRoutes()
    {
        var router = new Router();
        UserRole[] roles = [UserRole.Guest];
        router.Map("GET", "/teams", _ => Task.CompletedTask, roles);
        roles[0] = UserRole.Admin;

        var match = router.Match("GET", "/teams");

        Assert.NotNull(match);
        Assert.Equal([UserRole.Guest], match.AllowedRoles);
    }

    [Theory]
    [InlineData("GET", "/teams/{id}")]
    [InlineData("get", "/teams/{name}")]
    [InlineData("GET", "//teams/{name}//")]
    public void ShouldRejectDuplicateRoutePatterns(string method, string template)
    {
        var router = new Router();
        router.Map("GET", "/teams/{id}", _ => Task.CompletedTask);

        Assert.Throws<InvalidOperationException>(() =>
            router.Map(method, template, _ => Task.CompletedTask)
        );
    }

    [Theory]
    [InlineData("teams")]
    [InlineData("/teams?name=value")]
    [InlineData("/teams#details")]
    public void ShouldRejectInvalidRouteTemplates(string template)
    {
        var router = new Router();

        var exception = Assert.Throws<ArgumentException>(() =>
            router.Map("GET", template, _ => Task.CompletedTask)
        );

        Assert.Equal("template", exception.ParamName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void ShouldRequireAMethodAndTemplate(string? value)
    {
        var router = new Router();

        Assert.ThrowsAny<ArgumentException>(() =>
            router.Map(value!, "/teams", _ => Task.CompletedTask)
        );
        Assert.ThrowsAny<ArgumentException>(() =>
            router.Map("GET", value!, _ => Task.CompletedTask)
        );
    }

    [Fact]
    public void ShouldRejectNullRouteDependencies()
    {
        var router = new Router();

        Assert.Throws<ArgumentNullException>(() => router.Map("GET", "/teams", null!));
        Assert.Throws<ArgumentNullException>(() =>
            router.Map("GET", "/teams", _ => Task.CompletedTask, null!)
        );
    }
}
