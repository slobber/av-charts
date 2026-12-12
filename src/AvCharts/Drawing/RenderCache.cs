using System.Globalization;

using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AvCharts.Drawing;

/// <summary>
/// The immutable drawing resources a series, an axis or a layer would otherwise recreate every frame: a text
/// layout for a given face and ink, a pen for a given brush and stroke, and a brush for a colour.
/// </summary>
/// <remarks>
/// A chart repaints often - a pan repaints every layer, a pointer moving repaints the crosshair - and a layout
/// that is rebuilt each time is the one thing on that path that is pure: the same words, face and ink always
/// lay out the same. Entries are bounded and the cache clears when it fills, exactly as a control's own small
/// cache would, so a host that writes a new label every frame pays for a clear now and then rather than for
/// growth without end.
/// </remarks>
internal static class RenderCache
{
    private const int Capacity = 512;

    private static readonly Dictionary<TextKey, FormattedText> Texts = [];
    private static readonly Dictionary<PenKey, IPen> Pens = [];
    private static readonly Dictionary<BrushKey, ImmutableSolidColorBrush> SolidBrushes = [];

    /// <summary>A layout for <paramref name="text"/>, reusing one built for the same face, size and ink.</summary>
    /// <param name="text">The words.</param>
    /// <param name="typeface">The face they are set in.</param>
    /// <param name="size">The size, in points.</param>
    /// <param name="brush">The ink, or null for black - what a <see cref="FormattedText"/> uses when it is given none.</param>
    /// <param name="direction">Which way the text runs.</param>
    /// <returns>The laid-out text.</returns>
    internal static FormattedText Text(
        string text,
        Typeface typeface,
        double size,
        IBrush? brush,
        FlowDirection direction = FlowDirection.LeftToRight)
    {
        var key = new TextKey(text, typeface, size, brush, direction, CultureInfo.CurrentCulture.Name);

        if (Texts.TryGetValue(key, out var cached))
        {
            return cached;
        }

        if (Texts.Count >= Capacity)
        {
            Texts.Clear();
        }

        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            direction,
            typeface,
            size,
            brush ?? Brushes.Black);

        Texts[key] = formatted;
        return formatted;
    }

    /// <summary>The pen for a brush, a width and a stroke shape, reused rather than built again.</summary>
    /// <param name="brush">The brush the stroke is drawn in.</param>
    /// <param name="thickness">The width, in logical pixels.</param>
    /// <param name="lineCap">How the ends of an open line are finished.</param>
    /// <param name="lineJoin">How two segments meet.</param>
    /// <param name="dashStyle">How the line is broken into dashes, if it is.</param>
    /// <returns>The pen; immutable when the brush and dash style allow it.</returns>
    internal static IPen Pen(
        IBrush? brush,
        double thickness,
        PenLineCap lineCap = PenLineCap.Flat,
        PenLineJoin lineJoin = PenLineJoin.Miter,
        IDashStyle? dashStyle = null)
    {
        var key = new PenKey(brush, thickness, lineCap, lineJoin, dashStyle);

        if (Pens.TryGetValue(key, out var cached))
        {
            return cached;
        }

        if (Pens.Count >= Capacity)
        {
            Pens.Clear();
        }

        var ink = Solid(brush);

        IPen pen = ink is IImmutableBrush immutable && dashStyle is null or ImmutableDashStyle
            ? new ImmutablePen(immutable, thickness, dashStyle as ImmutableDashStyle, lineCap, lineJoin)
            : new Pen(ink, thickness, dashStyle: dashStyle, lineCap: lineCap, lineJoin: lineJoin);

        Pens[key] = pen;
        return pen;
    }

    /// <summary>A brush of the same colour and opacity, reused rather than built again.</summary>
    /// <param name="brush">A brush, or null.</param>
    /// <returns>An immutable brush of the same colour for a solid brush; the brush itself for anything else.</returns>
    /// <remarks>
    /// Only a solid colour can be rebuilt as an immutable brush - a gradient is left as the host set it. This is
    /// what lets a <see cref="Pen"/> built here stay immutable, which is what keeps the drawing backend from
    /// converting it again on every stroke.
    /// </remarks>
    internal static IBrush? Solid(IBrush? brush) =>
        brush is ISolidColorBrush solid ? Solid(solid.Color, solid.Opacity) : brush;

    /// <summary>An immutable brush for a colour, reused rather than built again.</summary>
    /// <param name="color">The colour.</param>
    /// <param name="opacity">The opacity, 1 for a brush that is as solid as its colour says.</param>
    /// <returns>The brush.</returns>
    internal static ImmutableSolidColorBrush Solid(Color color, double opacity = 1)
    {
        var key = new BrushKey(color.ToUInt32(), opacity);

        if (SolidBrushes.TryGetValue(key, out var cached))
        {
            return cached;
        }

        if (SolidBrushes.Count >= Capacity)
        {
            SolidBrushes.Clear();
        }

        var brush = new ImmutableSolidColorBrush(color, opacity);
        SolidBrushes[key] = brush;
        return brush;
    }

    private readonly record struct TextKey(
        string Text,
        Typeface Typeface,
        double Size,
        IBrush? Brush,
        FlowDirection Direction,
        string Culture);

    private readonly record struct PenKey(
        IBrush? Brush,
        double Thickness,
        PenLineCap LineCap,
        PenLineJoin LineJoin,
        IDashStyle? DashStyle);

    private readonly record struct BrushKey(uint Color, double Opacity);
}
