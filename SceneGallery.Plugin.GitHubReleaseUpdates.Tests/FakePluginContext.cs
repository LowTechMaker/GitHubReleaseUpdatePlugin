using SceneGallery.PluginSdk;

namespace SceneGallery.Plugin.GitHubReleaseUpdates.Tests;

/// <summary>An <see cref="IPluginContext"/> that records what the plugin registers and logs. Settings, user interaction and browser profiles are not used by this plugin and fail loudly if touched.</summary>
internal sealed class FakePluginContext : IPluginContext
{
    private readonly CancellationTokenSource _stopping = new();

    public PluginManifest Manifest { get; } = new(
        "github-release-updates", "GitHub Release Updates", "0.0.0-test", null, null,
        new Version(2, 0), null, []);

    public string StorageDirectory => throw new NotSupportedException();

    public string Language => "en-US";

    public RecordingLog Log { get; } = new();

    IPluginLog IPluginContext.Log => Log;

    public IPluginSettings Settings => throw new NotSupportedException();

    public IUserInteraction User => throw new NotSupportedException();

    public IBrowserProfiles Browser => throw new NotSupportedException();

    public CancellationToken Stopping => _stopping.Token;

    public List<IPluginCapability> Registered { get; } = [];

    public List<Type> RegisteredAs { get; } = [];

    public List<PluginAction> Actions { get; } = [];

    public void Stop() => _stopping.Cancel();

    public void Register<T>(T capability) where T : class, IPluginCapability
    {
        Registered.Add(capability);
        RegisteredAs.Add(typeof(T));
    }

    public void AddAction(PluginAction action) => Actions.Add(action);

    internal sealed class RecordingLog : IPluginLog
    {
        public List<string> Messages { get; } = [];

        public void Info(string message) => Messages.Add(message);

        public void Warn(string message) => Messages.Add(message);

        public void Error(string message, Exception? exception = null) => Messages.Add(message);
    }
}
