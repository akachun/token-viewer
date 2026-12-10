using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using TokenViewer.Core.Models;
using TokenViewer.Core.Providers;

namespace TokenViewer.Core.Services;

public sealed record AntigravityQuotaResult(IReadOnlyList<UsageWindow> Windows, DateTimeOffset FetchedAt);

/// <summary>Reads quota from the official CLI or its documented statusLine payload.</summary>
public static class AntigravityQuotaService
{
    private const int MaxResultSize = 256_000;
    public static string StatusFile => Path.Combine(AppPaths.LocalDir, "antigravity-status.json");

    private sealed record Bucket(
        string? Id, string? Window,
        [property: JsonPropertyName("remaining_fraction")] double? RemainingFraction,
        [property: JsonPropertyName("reset_time")] string? ResetTime,
        bool? Disabled);

    private sealed record Group(string Name, Bucket[] Buckets);
    private sealed record ReportData(Group[]? Groups);
    private sealed record Command(string Name, ReportData? Data);
    private sealed record Report(string Status, Command? Command);

    public static AntigravityQuotaResult ParseReport(string json, DateTimeOffset date)
    {
        var report = JsonSerializer.Deserialize<Report>(json, JsonDefaults.Options);
        if (report is not { Status: "SUCCESS", Command: { Name: "usage", Data.Groups: { } groups } })
            throw new InvalidDataException("Antigravity CLI 사용량 보고서를 받지 못했습니다.");

        return Result(groups.SelectMany(group => group.Buckets.Select(
            bucket => MakeWindow(bucket.Id, bucket, group.Name))), date);
    }

    public static AntigravityQuotaResult ParseStatusLine(string json, DateTimeOffset date)
    {
        var buckets = JsonSerializer.Deserialize<Dictionary<string, Bucket?>>(json, JsonDefaults.Options) ?? [];
        return Result(buckets.Select(entry => entry.Value is { } bucket ? MakeWindow(entry.Key, bucket, null) : null), date);
    }

    private static UsageWindow? MakeWindow(string? id, Bucket bucket, string? group)
    {
        if (id is null || (id != "gemini" && !id.StartsWith("gemini-", StringComparison.Ordinal))
            || bucket.Disabled == true || bucket.RemainingFraction is not (>= 0 and <= 1))
            return null;

        var cadence = bucket.Window ?? id[(id.LastIndexOf('-') + 1)..];
        var name = group == "Gemini Models" ? "Gemini" : group;
        if (name is null)
        {
            var suffix = "-" + cadence;
            var modelId = id.EndsWith(suffix, StringComparison.Ordinal) ? id[..^suffix.Length] : id;
            name = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(modelId.Replace('-', ' '));
        }
        var label = cadence switch
        {
            "5h" => $"{name} · 5시간",
            "weekly" => $"{name} · 주간",
            _ => name,
        };
        return new UsageWindow(id, label, bucket.RemainingFraction.Value, DateParser.ParseIso8601(bucket.ResetTime));
    }

    private static AntigravityQuotaResult Result(IEnumerable<UsageWindow?> windows, DateTimeOffset date) =>
        new(windows.OfType<UsageWindow>().OrderBy(w => w.Id switch
        {
            "gemini-5h" => 0,
            "gemini-weekly" => 1,
            _ => 2,
        }).ThenBy(w => w.Id, StringComparer.Ordinal).ToList(), date);

    public static AntigravityQuotaResult? ReadStatusLine(DateTimeOffset enabledAt)
    {
        try
        {
            using var stream = new FileStream(StatusFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var written = new DateTimeOffset(File.GetLastWriteTimeUtc(stream.SafeFileHandle));
            if (written < enabledAt || stream.Length >= MaxResultSize) return null;

            using var reader = new StreamReader(stream);
            var result = ParseStatusLine(reader.ReadToEnd(), written);
            return result.Windows.Count > 0 ? result : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public static async Task<AntigravityQuotaResult> FetchQuotaAsync()
    {
        var executable = FindExecutable() ?? throw new InvalidOperationException(
            "Antigravity CLI를 설치한 뒤 터미널에서 agy를 실행해 주세요.");
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(executable)
            {
                ArgumentList = { "usage", "--json" },
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8,
                WorkingDirectory = AppPaths.LocalDir,
            }
        };
        Directory.CreateDirectory(AppPaths.LocalDir);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            process.Start();
            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errors = process.StandardError.BaseStream.CopyToAsync(Stream.Null, timeout.Token);
            await Task.WhenAll(process.WaitForExitAsync(timeout.Token), output, errors);
            if (process.ExitCode != 0 || output.Result.Length >= MaxResultSize)
                throw new InvalidDataException();
            return ParseReport(output.Result, DateTimeOffset.UtcNow);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception) { }
            throw new TimeoutException("Antigravity CLI 조회 시간이 초과되었습니다.");
        }
        catch (Exception e) when (e is Win32Exception or IOException or JsonException)
        {
            throw new InvalidOperationException(
                "Antigravity CLI 조회에 실패했습니다. 터미널에서 agy 버전과 Google 로그인을 확인해 주세요.");
        }
    }

    private static string? FindExecutable()
    {
        var installedDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "agy", "bin");
        return new[] { installedDir }
            .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
                .Select(path => Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'))))
            .Where(Path.IsPathFullyQualified)
            .Select(path => Path.Combine(path, "agy.exe"))
            .FirstOrDefault(File.Exists);
    }
}
