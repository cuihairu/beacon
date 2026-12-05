namespace Beacon.Core.Services;

/// <summary>
/// Gradient history colors (2026-12-05 user request: "board status colors are too coarse —
/// add transition shades between the existing colors so history changes do not look abrupt").
/// History rows no longer snap between three hard buckets (green/yellow/red); they sample a
/// continuous scale keyed to the percent captured at event time. Pure functions (Linux-testable):
/// this file only computes the 0..1 progress and RGB interpolation. The anchor colors themselves
/// still come from the existing SeverityColor chain (theme palette + user config overrides),
/// so no color values are duplicated here.
/// </summary>
public static class TimelineGradient
{
    /// <summary>
    /// Gradient progress at event time, 0..1: 0 = Success anchor, 0.5 = Warning anchor,
    /// 1 = Error anchor. Returns null when percent or thresholds are missing (non-quota
    /// widgets) — callers fall back to the plain severity color instead of inventing one.
    /// Piecewise linear: low segment [0, warn) maps to 0..0.5, high segment [warn, error]
    /// maps to 0.5..1; values past error clamp to 1. Broken thresholds (warn &lt;= 0,
    /// error &lt;= warn) clamp fail-safe instead of throwing.
    /// </summary>
    public static double? ProgressOf(double? percent, double warnPercent, double errorPercent)
    {
        if (percent is null)
        {
            return null;
        }

        var value = percent.Value;
        if (value <= 0)
        {
            return 0;
        }

        if (warnPercent <= 0)
        {
            return 0.5; // broken threshold fallback: warn=0 means already at the yellow anchor
        }

        if (errorPercent <= warnPercent)
        {
            return 1; // broken threshold fallback: no valid high segment, go straight to red anchor
        }

        if (value < warnPercent)
        {
            return 0.5 * value / warnPercent;
        }

        var high = (value - warnPercent) / (errorPercent - warnPercent);
        return high >= 1 ? 1 : 0.5 + 0.5 * high;
    }

    /// <summary>Linear interpolation between two RGB tuples (per channel, rounded; t clamped to 0..1).</summary>
    public static (byte R, byte G, byte B) LerpRgb(
        (byte R, byte G, byte B) from, (byte R, byte G, byte B) to, double t)
    {
        if (t <= 0)
        {
            return from;
        }

        if (t >= 1)
        {
            return to;
        }

        return (
            (byte)Math.Round(from.R + (to.R - from.R) * t),
            (byte)Math.Round(from.G + (to.G - from.G) * t),
            (byte)Math.Round(from.B + (to.B - from.B) * t));
    }
}
