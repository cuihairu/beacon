using Beacon.Core.Models;
using Beacon.Core.Services;
using Xunit;

namespace Beacon.Core.Tests;

/// <summary>
/// Gradient history colors (2026-12-05 user request: "add transition shades between the
/// existing status colors so history changes do not look abrupt"). Covers progress mapping
/// (piecewise linear over the warn/error thresholds), RGB interpolation, and the Board()
/// integration that attaches Gradient to each entry (null for non-quota snapshots).
/// </summary>
public sealed class TimelineGradientTests
{
    // ---------- ProgressOf ----------

    [Fact]
    public void Missing_percent_returns_null()
    {
        Assert.Null(TimelineGradient.ProgressOf(null, 60, 90));
    }

    [Fact]
    public void Zero_percent_maps_to_success_anchor()
    {
        Assert.Equal(0.0, TimelineGradient.ProgressOf(0, 60, 90)!.Value);
    }

    [Fact]
    public void Low_percent_is_linear_in_low_segment()
    {
        // 30% with warn=60: halfway to the yellow anchor → 0.25
        Assert.Equal(0.25, TimelineGradient.ProgressOf(30, 60, 90)!.Value, precision: 6);
    }

    [Fact]
    public void Warn_threshold_maps_to_yellow_anchor()
    {
        Assert.Equal(0.5, TimelineGradient.ProgressOf(60, 60, 90)!.Value, precision: 6);
    }

    [Fact]
    public void Mid_segment_is_linear_between_anchors()
    {
        // 75% with warn=60/error=90: halfway through the high segment → 0.75
        Assert.Equal(0.75, TimelineGradient.ProgressOf(75, 60, 90)!.Value, precision: 6);
    }

    [Fact]
    public void Error_threshold_and_beyond_clamp_to_red_anchor()
    {
        Assert.Equal(1, TimelineGradient.ProgressOf(90, 60, 90)!.Value, precision: 6);
        Assert.Equal(1, TimelineGradient.ProgressOf(120, 60, 90)!.Value, precision: 6);
    }

    [Fact]
    public void Broken_thresholds_fail_safe_without_throwing()
    {
        // warn=0 → treat as already at the yellow anchor; error<=warn → straight to red
        Assert.Equal(0.5, TimelineGradient.ProgressOf(10, 0, 90)!.Value, precision: 6);
        Assert.Equal(1, TimelineGradient.ProgressOf(10, 90, 60)!.Value, precision: 6);
    }

    // ---------- LerpRgb ----------

    [Fact]
    public void Lerp_at_zero_returns_from()
    {
        var from = (byte)10;
        var to = (byte)200;
        Assert.Equal((from, from, from), TimelineGradient.LerpRgb((from, from, from), (to, to, to), 0));
    }

    [Fact]
    public void Lerp_at_one_returns_to()
    {
        var from = (byte)10;
        var to = (byte)200;
        Assert.Equal((to, to, to), TimelineGradient.LerpRgb((from, from, from), (to, to, to), 1));
    }

    [Fact]
    public void Lerp_midpoint_is_halfway_per_channel()
    {
        var actual = TimelineGradient.LerpRgb((0, 0, 0), (100, 200, 255), 0.5);
        Assert.Equal<(byte, byte, byte)>((50, 100, 128), actual); // 127.5 rounds to 128
    }

    // ---------- Board() integration ----------

    private static BoardEvent Event(Dictionary<string, string>? payload, Severity severity = Severity.Success)
        => new(
            DateTimeOffset.UtcNow,
            new WidgetState
            {
                WidgetId = "w1",
                WidgetType = "ark.usage",
                ConnectionId = "c1",
                Severity = severity,
                Summary = "s",
                Payload = payload ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                FetchedAt = DateTimeOffset.UtcNow,
            },
            "usage");

    [Fact]
    public void Board_attaches_gradient_for_quota_snapshots()
    {
        var entries = TimelineEntries.Board(
            new[] { Event(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["percent"] = "30" }) },
            thresholds: _ => (60, 90));

        var entry = Assert.Single(entries);
        Assert.Equal(0.25, entry.Gradient!.Value, precision: 6);
        // severity itself unchanged (gradient is extra shading info, not a severity rewrite)
        Assert.Equal(Severity.Success, entry.Severity);
    }

    [Fact]
    public void Board_gradient_null_for_non_quota_snapshots()
    {
        var entries = TimelineEntries.Board(
            new[] { Event(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)) },
            thresholds: _ => (60, 90));

        var entry = Assert.Single(entries);
        Assert.Null(entry.Gradient);
    }

    [Fact]
    public void Board_gradient_null_without_threshold_resolver()
    {
        var entries = TimelineEntries.Board(
            new[] { Event(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["percent"] = "30" }) });

        Assert.Null(Assert.Single(entries).Gradient);
    }
}
