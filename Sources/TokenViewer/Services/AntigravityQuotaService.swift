import Foundation

struct AntigravityQuotaResult: Codable {
    let windows: [UsageWindow]
    let fetchedAt: Date
}

/// Reads quota from the official CLI or its documented statusLine payload.
enum AntigravityQuotaService {
    static let statusFile = FileManager.default.homeDirectoryForCurrentUser
        .appendingPathComponent("Library/Application Support/TokenViewer/antigravity-status.json")

    struct Bucket: Decodable {
        var id: String?
        var window: String?
        var remaining_fraction: Double?
        var reset_time: String?
        var disabled: Bool?
    }

    private struct Report: Decodable {
        struct Command: Decodable {
            struct ReportData: Decodable {
                struct Group: Decodable {
                    let name: String
                    let buckets: [Bucket]
                }
                let groups: [Group]
            }
            let name: String
            let data: ReportData?
        }
        let status: String
        let command: Command?
    }

    static func parseReport(_ data: Data, at date: Date) throws -> AntigravityQuotaResult {
        let report = try JSONDecoder().decode(Report.self, from: data)
        guard report.status == "SUCCESS", report.command?.name == "usage",
              let groups = report.command?.data?.groups else { throw CLIError.usageFailed }
        return AntigravityQuotaResult(windows: sorted(groups.flatMap { group in
            group.buckets.compactMap { makeWindow(id: $0.id, bucket: $0, group: group.name) }
        }), fetchedAt: date)
    }

    static func parseStatusLine(_ data: Data, at date: Date) throws -> AntigravityQuotaResult {
        let buckets = try JSONDecoder().decode([String: Bucket].self, from: data)
        return AntigravityQuotaResult(windows: sorted(buckets.compactMap {
            makeWindow(id: $0.key, bucket: $0.value, group: nil)
        }), fetchedAt: date)
    }

    private static func makeWindow(id: String?, bucket: Bucket, group: String?) -> UsageWindow? {
        guard let id, id == "gemini" || id.hasPrefix("gemini-"), bucket.disabled != true,
              let fraction = bucket.remaining_fraction, (0...1).contains(fraction) else { return nil }
        let cadence = bucket.window ?? id.split(separator: "-").last.map(String.init)
        let name: String
        if let group {
            name = group == "Gemini Models" ? "Gemini" : group
        } else if let cadence, id.hasSuffix("-" + cadence) {
            name = id.dropLast(cadence.count + 1).replacingOccurrences(of: "-", with: " ").capitalized
        } else {
            name = id.replacingOccurrences(of: "-", with: " ").capitalized
        }
        let period = ["5h": "5시간", "weekly": "주간"][cadence ?? ""]
        return UsageWindow(id: id, label: period.map { "\(name) · \($0)" } ?? name,
                           remainingFraction: fraction, resetsAt: DateParser.parseISO8601(bucket.reset_time))
    }

    private static func sorted(_ windows: [UsageWindow]) -> [UsageWindow] {
        func priority(_ id: String) -> Int { id == "gemini-5h" ? 0 : id == "gemini-weekly" ? 1 : 2 }
        return windows.sorted { (priority($0.id), $0.id) < (priority($1.id), $1.id) }
    }

    static func readStatusLine(since enabledAt: Date) -> AntigravityQuotaResult? {
        guard let values = try? statusFile.resourceValues(forKeys: [.contentModificationDateKey, .fileSizeKey]),
              let date = values.contentModificationDate, date >= enabledAt,
              let size = values.fileSize, size < 256_000,
              let data = try? Data(contentsOf: statusFile),
              let result = try? parseStatusLine(data, at: date), !result.windows.isEmpty else { return nil }
        return result
    }

    static func fetchQuota() async throws -> AntigravityQuotaResult {
        try await Task.detached(priority: .utility) {
            try parseReport(runUsage(), at: Date())
        }.value
    }

    private static func runUsage() throws -> Data {
        let home = FileManager.default.homeDirectoryForCurrentUser
        let path = ProcessInfo.processInfo.environment["PATH"] ?? ""
        let searchPaths = [home.appendingPathComponent(".local/bin").path, "/opt/homebrew/bin", "/usr/local/bin"]
            + path.split(separator: ":").map(String.init).filter { $0.hasPrefix("/") }
        guard let executable = searchPaths.map({ URL(fileURLWithPath: $0).appendingPathComponent("agy") })
            .first(where: { FileManager.default.isExecutableFile(atPath: $0.path) }) else {
            throw CLIError.notInstalled
        }

        let directory = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: false,
                                                attributes: [.posixPermissions: 0o700])
        defer { try? FileManager.default.removeItem(at: directory) }
        let output = directory.appendingPathComponent("usage.json")
        try Data().write(to: output)
        let handle = try FileHandle(forWritingTo: output)
        defer { try? handle.close() }

        let process = Process()
        process.executableURL = executable
        process.arguments = ["usage", "--json"]
        process.currentDirectoryURL = directory
        process.standardInput = FileHandle.nullDevice
        process.standardOutput = handle
        process.standardError = FileHandle.nullDevice
        try process.run()

        let deadline = ProcessInfo.processInfo.systemUptime + 20
        while process.isRunning && ProcessInfo.processInfo.systemUptime < deadline {
            Thread.sleep(forTimeInterval: 0.05)
        }
        if process.isRunning {
            process.terminate()
            throw CLIError.timeout
        }
        guard process.terminationStatus == 0,
              let size = try output.resourceValues(forKeys: [.fileSizeKey]).fileSize, size < 256_000 else {
            throw CLIError.usageFailed
        }
        return try Data(contentsOf: output)
    }

    enum CLIError: LocalizedError {
        case notInstalled, timeout, usageFailed
        var errorDescription: String? {
            switch self {
            case .notInstalled: return "Antigravity CLI를 설치한 뒤 터미널에서 agy를 실행해 주세요."
            case .timeout: return "Antigravity CLI 조회 시간이 초과되었습니다."
            case .usageFailed: return "Antigravity CLI 조회에 실패했습니다. 터미널에서 agy 사용 버전과 Google 로그인을 확인해 주세요."
            }
        }
    }
}
