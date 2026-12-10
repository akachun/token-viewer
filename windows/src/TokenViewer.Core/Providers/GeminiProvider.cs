using TokenViewer.Core.Models;
using TokenViewer.Core.Services;

namespace TokenViewer.Core.Providers;

public sealed class GeminiProvider : IUsageProvider
{
    private const string EnabledKey = "tv.gemini.cliEnabledAt";
    private const string CacheKey = "tv.gemini.cliQuota";
    private readonly IKeyValueStore _state;

    private sealed record Connection(DateTimeOffset EnabledAt);

    public GeminiProvider(ICredentialStore credentials, IKeyValueStore state)
    {
        _state = state;
        foreach (var key in new[] { "tv.gemini.sourceMode", "tv.gemini.antigravityEnabled", "tv.gemini.antigravityCache" })
            state.Remove(key);
        credentials.Delete("gemini.googleOAuthCredentials");
    }

    public ProviderType Type => ProviderType.Gemini;
    private Connection? Session => _state.Get<Connection>(EnabledKey);

    public void Enable()
    {
        if (Session is null) _state.Set(EnabledKey, new Connection(DateTimeOffset.UtcNow));
    }

    public Task<bool> HasStoredSessionAsync() => Task.FromResult(Session is not null);

    public Task SignOutAsync()
    {
        _state.Remove(EnabledKey);
        _state.Remove(CacheKey);
        return Task.CompletedTask;
    }

    public ProviderUsageSnapshot CachedUsage()
    {
        if (Session is not { } session) return ProviderUsageSnapshot.Empty(Type);
        var manual = _state.Get<AntigravityQuotaResult>(CacheKey);
        var local = AntigravityQuotaService.ReadStatusLine(session.EnabledAt);
        return Snapshot(local is not null && (manual is null || local.FetchedAt > manual.FetchedAt) ? local : manual);
    }

    public async Task<ProviderUsageSnapshot> FetchUsageAsync()
    {
        var session = Session ?? throw ProviderException.NotAuthenticated();
        var result = await AntigravityQuotaService.FetchQuotaAsync();
        if (session != Session) throw ProviderException.NotAuthenticated();
        _state.Set(CacheKey, result);
        return Snapshot(result);
    }

    private ProviderUsageSnapshot Snapshot(AntigravityQuotaResult? result) =>
        new(Type, AuthStatus.Authenticated("Antigravity CLI"), null, result?.Windows ?? [],
            result?.FetchedAt, null, false)
        {
            Notice = result is null ? "새로고침을 눌러 사용량을 조회하세요." : "표시할 Gemini 잔여율이 없습니다.",
        };
}
