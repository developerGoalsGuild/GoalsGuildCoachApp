using System.Text.Json;
using Coach.Core.Config;
using Microsoft.Extensions.Logging;

namespace Coach.Core.Core;

public sealed class SessionManager
{
    private readonly EventBus _eventBus;
    private readonly Settings _settings;
    private readonly ILicenseGuard _licenseGuard;
    private readonly ILogger<SessionManager> _logger;
    private MeetingSession? _currentSession;

    public SessionManager(
        EventBus eventBus,
        Settings settings,
        ILicenseGuard? licenseGuard = null,
        ILogger<SessionManager>? logger = null)
    {
        _eventBus = eventBus;
        _settings = settings;
        _licenseGuard = licenseGuard ?? new NullLicenseGuard();
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<SessionManager>.Instance;
    }

    public MeetingSession? CurrentSession => _currentSession;

    public bool HasActiveSession => _currentSession?.State == SessionState.Active;

    public async Task<MeetingSession?> StartSessionAsync(
        CallSource source,
        string? title = null,
        CancellationToken cancellationToken = default)
    {
        if (_currentSession?.State == SessionState.Active)
            return null;

        if (_currentSession is not null)
            _currentSession = null;

        if (source == CallSource.Manual && string.IsNullOrWhiteSpace(title))
            return null;

        var session = new MeetingSession();
        session.Start(source, _settings.SessionsDir, title ?? "", _licenseGuard);
        _currentSession = session;
        WriteInitialSessionManifest(session);

        await _eventBus.PublishAsync(EventTopics.SessionStarted, session, cancellationToken)
            .ConfigureAwait(false);
        _logger.LogInformation("Session {SessionId} started ({Source})", session.Id, source);
        return session;
    }

    public async Task EndSessionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentSession is null)
            return;

        _currentSession.End();
        var payload = new Dictionary<string, object?>
        {
            ["session"] = _currentSession,
            ["full_transcript"] = _currentSession.FullTranscript,
            ["session_metadata"] = _currentSession.Metadata(),
            ["language"] = _currentSession.DetectedLanguage
        };

        await _eventBus.PublishAsync(EventTopics.SessionEnded, payload, cancellationToken)
            .ConfigureAwait(false);
        _logger.LogInformation("Session {SessionId} ended", _currentSession.Id);
    }

    public void ClearCurrentSession()
    {
        _currentSession = null;
    }

    public static void WriteInitialSessionManifest(MeetingSession session)
    {
        var outputDir = session.OutputDir;
        if (string.IsNullOrWhiteSpace(outputDir))
            return;

        try
        {
            var meta = session.Metadata();
            var name = (meta.GetValueOrDefault("name")?.ToString() ?? "").Trim();
            var stub = new Dictionary<string, object?>
            {
                ["generated_at"] = DateTimeOffset.UtcNow.ToString("O"),
                ["name"] = name,
                ["session_metadata"] = meta,
                ["summary"] = new Dictionary<string, object?>(),
                ["actions"] = Array.Empty<object>(),
                ["feedback"] = new Dictionary<string, object?>()
            };

            Directory.CreateDirectory(outputDir);
            var manifestPath = Path.Combine(outputDir, "manifest.json");
            File.WriteAllText(manifestPath,
                JsonSerializer.Serialize(stub, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            // Match Python: fail quietly on manifest write errors.
            _ = ex;
        }
    }
}
