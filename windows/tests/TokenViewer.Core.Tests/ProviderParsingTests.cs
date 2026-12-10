using System.Text.Json.Nodes;
using TokenViewer.Core.Models;
using TokenViewer.Core.Providers;
using TokenViewer.Core.Services;

namespace TokenViewer.Core.Tests;

public class ClaudeParsingTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly ClaudeOrganization Org = new("org-1", "Sechun's Org", "default_claude_max_20x", ["chat"]);

    [Fact]
    public void PercentScale_IsConvertedToRemainingFraction()
    {
        const string json = """
            {"five_hour":{"utilization":82.0,"resets_at":"2026-11-22T14:00:00.123456+00:00"},
             "seven_day":{"utilization":46,"resets_at":"2026-11-26T00:00:00Z"},
             "seven_day_opus":null}
            """;

        var snap = ClaudeProvider.ParseUsage(json, Org, Now);

        Assert.Equal(2, snap.Windows.Count);
        Assert.Equal("five_hour", snap.Windows[0].Id);
        Assert.Equal(18, snap.Windows[0].RemainingPercent);
        Assert.Equal(54, snap.Windows[1].RemainingPercent);
        Assert.Equal(new DateTimeOffset(2026, 11, 22, 14, 0, 0, TimeSpan.Zero), snap.Windows[0].ResetsAt!.Value.AddTicks(-1234560));
        Assert.Equal("Claude Max (20x)", snap.PlanName);
        Assert.Equal("Sechun's Org", snap.AuthStatus.Detail);
    }

    [Fact]
    public void FractionScale_IsDetected()
    {
        const string json = """{"five_hour":{"utilization":0.25},"seven_day":{"utilization":0.5}}""";
        var snap = ClaudeProvider.ParseUsage(json, Org, Now);
        Assert.Equal(75, snap.Windows[0].RemainingPercent);
        Assert.Equal(50, snap.Windows[1].RemainingPercent);
    }

    [Fact]
    public void IntegerZeroOrOne_DefaultsToPercentScale()
    {
        const string json = """{"five_hour":{"utilization":1},"seven_day":{"utilization":0}}""";
        var snap = ClaudeProvider.ParseUsage(json, Org, Now);
        Assert.Equal(99, snap.Windows[0].RemainingPercent);
        Assert.Equal(100, snap.Windows[1].RemainingPercent);
    }

    [Fact]
    public void HtmlOrganizationsResponse_MeansNotAuthenticated()
    {
        var e = Assert.Throws<ProviderException>(() => ClaudeProvider.ParseOrganizations("<html>login</html>"));
        Assert.Equal(ProviderErrorKind.NotAuthenticated, e.Kind);
    }

    [Theory]
    [InlineData("default_claude_max_5x", "Claude Max (5x)")]
    [InlineData("claude_pro", "Claude Pro")]
    [InlineData("claude_team_tier", "Claude Team")]
    [InlineData("enterprise_custom", "Claude Enterprise")]
    [InlineData("special_custom", "Special Custom")]
    [InlineData(null, null)]
    public void FormatTierName(string? tier, string? expected) =>
        Assert.Equal(expected, ClaudeProvider.FormatTierName(tier));
}

public class CodexParsingTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ParsesPrimaryAndSecondaryWindows()
    {
        const string json = """
            {"plan_type":"plus","rate_limit":{"allowed":true,"limit_reached":false,
              "primary_window":{"used_percent":22,"limit_window_seconds":18000,"reset_after_seconds":3600},
              "secondary_window":{"used_percent":39,"limit_window_seconds":604800,"reset_at":1795000000}}}
            """;

        var snap = CodexProvider.ParseWhamUsage(json, "me@example.com", Now);

        Assert.Equal("ChatGPT Plus", snap.PlanName);
        Assert.Equal("me@example.com", snap.AuthStatus.Detail);
        Assert.Equal("5시간 윈도우", snap.Windows[0].Label);
        Assert.Equal(78, snap.Windows[0].RemainingPercent);
        Assert.Equal(Now.AddHours(1), snap.Windows[0].ResetsAt);
        Assert.Equal("7일 주간 한도", snap.Windows[1].Label);
        Assert.Equal(61, snap.Windows[1].RemainingPercent);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1795000000), snap.Windows[1].ResetsAt);
    }

    [Fact]
    public void ParseSession_ExtractsTokenAndEmail()
    {
        var (token, email) = CodexProvider.ParseSession("""{"accessToken":"abc","user":{"email":"a@b.c"}}""");
        Assert.Equal("abc", token);
        Assert.Equal("a@b.c", email);

        Assert.Equal((null, null), CodexProvider.ParseSession("{}"));
        Assert.Equal((null, null), CodexProvider.ParseSession("not json"));
    }
}

public class AntigravityParsingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ReportKeepsSeparateGeminiCadencesAndZero()
    {
        var result = AntigravityQuotaService.ParseReport("""
            {"status":"SUCCESS","command":{"name":"usage","data":{"groups":[
              {"name":"Gemini Models","buckets":[
                {"id":"gemini-weekly","window":"weekly","remaining_fraction":0.9521,"reset_time":"2026-12-13T11:25:56Z"},
                {"id":"gemini-5h","window":"5h","remaining_fraction":0},
                {"id":"gemini-missing","window":"5h"},
                {"id":"gemini-disabled","window":"5h","remaining_fraction":0,"disabled":true}
              ]},
              {"name":"Claude and GPT models","buckets":[{"id":"3p-5h","remaining_fraction":1}]}
            ]}}}
            """, Now);

        Assert.Equal(Now, result.FetchedAt);
        Assert.Equal(["gemini-5h", "gemini-weekly"], result.Windows.Select(w => w.Id));
        Assert.Equal(0, result.Windows[0].RemainingPercent);
        Assert.Equal(95, result.Windows[1].RemainingPercent);
        Assert.Equal(new DateTimeOffset(2026, 12, 13, 11, 25, 56, TimeSpan.Zero), result.Windows[1].ResetsAt);
    }

    [Fact]
    public void StatusLineUsesStableIdsAndDoesNotTreatMissingFractionAsZero()
    {
        var result = AntigravityQuotaService.ParseStatusLine("""
            {"gemini-weekly":{"remaining_fraction":0.95},
             "gemini-5h":{"remaining_fraction":0.15},
             "gemini-argon-weekly":{"remaining_fraction":0.78},
             "gemini-missing":{"remaining_amount":12},
             "3p-5h":{"remaining_fraction":1}}
            """, Now);

        Assert.Equal(["gemini-5h", "gemini-weekly", "gemini-argon-weekly"], result.Windows.Select(w => w.Id));
        Assert.Equal("Gemini · 5시간", result.Windows[0].Label);
        Assert.Equal("Gemini Argon · 주간", result.Windows[2].Label);
    }

    [Fact]
    public void FailedReportDoesNotProduceAnEmptySuccessfulSnapshot()
    {
        Assert.Throws<InvalidDataException>(() =>
            AntigravityQuotaService.ParseReport("""{"status":"ERROR","error":"authentication required"}""", Now));
    }
}
