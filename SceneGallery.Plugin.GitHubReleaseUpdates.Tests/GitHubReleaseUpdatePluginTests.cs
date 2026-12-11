using System.Net;
using System.Text;
using System.Text.Json;
using SceneGallery.PluginSdk;

namespace SceneGallery.Plugin.GitHubReleaseUpdates.Tests;

public sealed class GitHubReleaseUpdatePluginTests
{
    [Fact]
    public async Task CanCheck_AcceptsGitHubRepositoryUrl()
    {
        await using var plugin = new GitHubReleaseUpdatePlugin();
        var request = new PluginUpdateRequest(
            "Pixiv Authors",
            "1.0.0",
            "https://github.com/LowTechMaker/pixiv-data-plugin");

        Assert.True(plugin.CanCheck(request));
    }

    [Fact]
    public async Task InitializeAsync_RegistersItselfAsTheOnlyUpdateSource()
    {
        var context = new FakePluginContext();
        await using var plugin = new GitHubReleaseUpdatePlugin();

        await plugin.InitializeAsync(context, CancellationToken.None);

        Assert.Same(plugin, Assert.Single(context.Registered));
        Assert.Equal([typeof(IUpdateSource)], context.RegisteredAs);
        Assert.Empty(context.Actions);
    }

    [Fact]
    public void BuiltManifest_DeclaresIdentityUpdateAddressAndRequirements()
    {
        // The SDK build targets write plugin.json from the csproj; the test project
        // receives it next to the plugin assembly. The host reads only this file.
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json")));
        var root = document.RootElement;

        Assert.Equal("github-release-updates", root.GetProperty("id").GetString());
        Assert.Equal("GitHub Release Updates", root.GetProperty("name").GetString());
        Assert.Equal("SceneGallery.Plugin.GitHubReleaseUpdates.dll", root.GetProperty("assembly").GetString());
        Assert.Equal("2.0", root.GetProperty("requires").GetProperty("sdk").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("requires").GetProperty("core").ValueKind);
        Assert.Equal("https://github.com/LowTechMaker/GitHubReleaseUpdatePlugin",
            root.GetProperty("update").GetProperty("url").GetString());
        Assert.Empty(root.GetProperty("browserProfiles").EnumerateArray());

        // The entry type named there must be a loadable IPlugin with a parameterless constructor.
        var entry = typeof(GitHubReleaseUpdatePlugin).Assembly.GetType(root.GetProperty("entryType").GetString()!, throwOnError: true)!;
        Assert.True(typeof(IPlugin).IsAssignableFrom(entry));
        Assert.NotNull(entry.GetConstructor(Type.EmptyTypes));
    }

    [Fact]
    public async Task CheckAsync_NormalizesTagAndSelectsExactAssemblyAsset()
    {
        const string expectedUrl = "https://example.test/SceneGallery.Plugin.BepisDb.dll";
        await using var plugin = CreatePlugin(
            "v1.2.3",
            ("SceneGallery.Plugin.BepisDb.dll", expectedUrl));

        var result = await plugin.CheckAsync(
            Request("BepisDB"),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("1.2.3", result.Version);
        Assert.Equal(expectedUrl, result.DownloadUrl);
    }

    [Fact]
    public async Task CheckAsync_MultipleDlls_SelectsVersionedPluginAssembly()
    {
        const string expectedUrl = "https://example.test/SceneGallery.Plugin.PixivAuthors-2.3.4.dll";
        await using var plugin = CreatePlugin(
            "2.3.4",
            ("Dependency.dll", "https://example.test/Dependency.dll"),
            ("SceneGallery.Plugin.Helper.dll", "https://example.test/SceneGallery.Plugin.Helper.dll"),
            ("SceneGallery.Plugin.PixivAuthors-2.3.4.dll", expectedUrl));

        var result = await plugin.CheckAsync(
            Request("Pixiv Authors"),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(expectedUrl, result.DownloadUrl);
    }

    [Fact]
    public async Task CheckAsync_NoMatchingAsset_LogsAndSkipsUpdate()
    {
        var context = new FakePluginContext();
        await using var plugin = CreatePlugin(
            "3.0.0",
            ("Dependency.dll", "https://example.test/Dependency.dll"),
            ("release.zip", "https://example.test/SceneGallery.Plugin.Fanbox.dll"));
        await plugin.InitializeAsync(context, CancellationToken.None);

        var result = await plugin.CheckAsync(
            Request("Fanbox"),
            CancellationToken.None);

        Assert.Null(result);
        Assert.Contains(context.Log.Messages, message => message.Contains("No usable asset", StringComparison.Ordinal));
    }

    private static GitHubReleaseUpdatePlugin CreatePlugin(
        string tag,
        params (string Name, string Url)[] assets)
    {
        var json = JsonSerializer.Serialize(new
        {
            tag_name = tag,
            html_url = "https://example.test/releases/latest",
            draft = false,
            assets = assets.Select(asset => new
            {
                name = asset.Name,
                browser_download_url = asset.Url,
            }),
        });
        return new GitHubReleaseUpdatePlugin(new StubHttpMessageHandler(json));
    }

    private static PluginUpdateRequest Request(string pluginName)
        => new(pluginName, "1.0.0", "https://github.com/example/plugin");

    private sealed class StubHttpMessageHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
    }
}
