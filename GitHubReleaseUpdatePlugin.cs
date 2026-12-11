using SceneGallery.PluginSdk;

namespace SceneGallery.Plugin.GitHubReleaseUpdates;

/// <summary>
/// Entry point: registers one <see cref="IUpdateSource"/> (itself) that reads the
/// latest GitHub release of a plugin's repository. Name, version and update
/// address come from plugin.json, which the SDK build targets generate from
/// the csproj.
/// </summary>
public sealed class GitHubReleaseUpdatePlugin : IPlugin, IUpdateSource
{
    private readonly GitHubReleaseClient _client;

    private IPluginLog? _log;
    private CancellationToken _stopping;

    public GitHubReleaseUpdatePlugin()
        : this(new HttpClientHandler())
    {
    }

    internal GitHubReleaseUpdatePlugin(HttpMessageHandler handler)
    {
        _client = new GitHubReleaseClient(handler);
    }

    public Task InitializeAsync(IPluginContext context, CancellationToken ct)
    {
        _log = context.Log;
        _stopping = context.Stopping;
        context.Register<IUpdateSource>(this);
        return Task.CompletedTask;
    }

    public bool CanCheck(PluginUpdateRequest request)
        => GitHubReleasePolicy.TryGetLatestReleaseApiUrl(request.UpdateUrl, out _);

    public async Task<PluginUpdateResult?> CheckAsync(PluginUpdateRequest request, CancellationToken ct)
    {
        if (!GitHubReleasePolicy.TryGetLatestReleaseApiUrl(request.UpdateUrl, out var apiUrl))
            return null;

        // A caller's token and the host's shutdown both end the request; either
        // surfaces as OperationCanceledException, never as "no update".
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _stopping);
        try
        {
            var release = await _client.FetchAsync(apiUrl, linked.Token).ConfigureAwait(false);
            if (release is null || release.Draft || string.IsNullOrWhiteSpace(release.TagName))
                return null;

            var version = GitHubReleasePolicy.NormalizeTag(release.TagName);
            var downloadUrl = GitHubReleasePolicy.PickDownloadUrl(release, request.PluginName, version);
            if (downloadUrl is null)
            {
                _log?.Warn($"No usable asset for {request.PluginName} in GitHub release {release.TagName}.");
                return null;
            }

            return new PluginUpdateResult(
                version,
                downloadUrl,
                GitHubReleasePolicy.TrimChangelog(release.Body));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log?.Warn($"GitHub release check failed for {request.PluginName}: {ex.Message}");
            return null;
        }
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
