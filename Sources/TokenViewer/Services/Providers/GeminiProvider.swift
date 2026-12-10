import Foundation

@MainActor
final class GeminiProvider: UsageProvider {
    let type: ProviderType = .gemini

    private let defaults = UserDefaults.standard
    private let enabledKey = "tv.gemini.cliEnabledAt"
    private let cacheKey = "tv.gemini.cliQuota"

    init() {
        for key in ["tv.gemini.sourceMode", "tv.gemini.antigravityEnabled", "tv.gemini.antigravityCache"] {
            defaults.removeObject(forKey: key)
        }
        KeychainStore.delete(account: "gemini.googleOAuthCredentials")
    }

    private var enabledAt: Date? { defaults.object(forKey: enabledKey) as? Date }

    func enable() {
        if enabledAt == nil { defaults.set(Date(), forKey: enabledKey) }
    }

    func hasStoredSession() async -> Bool { enabledAt != nil }

    func signOut() async {
        defaults.removeObject(forKey: enabledKey)
        defaults.removeObject(forKey: cacheKey)
    }

    func cachedUsage() -> ProviderUsageSnapshot {
        guard let enabledAt else { return .empty(for: type) }
        let manual = defaults.data(forKey: cacheKey).flatMap {
            try? JSONDecoder().decode(AntigravityQuotaResult.self, from: $0)
        }
        if let local = AntigravityQuotaService.readStatusLine(since: enabledAt),
           manual.map({ local.fetchedAt > $0.fetchedAt }) ?? true {
            return snapshot(from: local)
        }
        return snapshot(from: manual)
    }

    func fetchUsage() async throws -> ProviderUsageSnapshot {
        guard let start = enabledAt else { throw ProviderError.notAuthenticated }
        let result = try await AntigravityQuotaService.fetchQuota()
        guard enabledAt == start else { throw ProviderError.notAuthenticated }
        if let data = try? JSONEncoder().encode(result) { defaults.set(data, forKey: cacheKey) }
        return snapshot(from: result)
    }

    private func snapshot(from result: AntigravityQuotaResult?) -> ProviderUsageSnapshot {
        ProviderUsageSnapshot(provider: type, authStatus: .authenticated(accountLabel: "Antigravity CLI"),
                              planName: nil, windows: result?.windows ?? [], lastUpdated: result?.fetchedAt,
                              errorMessage: nil, isLoading: false,
                              notice: result == nil ? "새로고침을 눌러 사용량을 조회하세요." : "표시할 Gemini 잔여율이 없습니다.")
    }
}
