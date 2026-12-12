using Avalonia.Media;

using AvCharts.Series;

using AvCharts.Transforms;


namespace AvCharts.Drawing;

/// <summary>
/// The layer that paints a chart's series.
/// </summary>
/// <remarks>
/// The series are models rather than visuals, so this one visual stands in for all of them: it hands each
/// series the same context and lets it paint. A series that changes asks for a repaint of this layer and
/// nothing else - which is the whole reason the drawing model is shaped this way.
/// </remarks>
public class SeriesLayer : ChartLayer
{
    private readonly List<SeriesBase> _series = [];

    /// <summary>The transform the series read their positions from; the chart sets it during layout.</summary>
    public DataTransform? Transform { get; set; }

    /// <summary>
    /// Where the series drawn in bands stand within their slots; the chart sets it during layout, and it is null
    /// when the chart has no such series.
    /// </summary>
    public BandLayout? Bands { get; set; }

    /// <summary>The series this layer paints, in the order they are drawn.</summary>
    public IReadOnlyList<SeriesBase> Series => _series;

    /// <summary>Starts painting a series. Adding the same one twice does nothing.</summary>
    /// <param name="series">The series.</param>
    public void Add(SeriesBase series)
    {
        ArgumentNullException.ThrowIfNull(series);

        if (_series.Contains(series))
        {
            return;
        }

        _series.Add(series);
        series.Invalidated += OnSeriesInvalidated;
        InvalidateVisual();
    }

    /// <summary>Stops painting a series.</summary>
    /// <param name="series">The series.</param>
    public void Remove(SeriesBase series)
    {
        ArgumentNullException.ThrowIfNull(series);

        if (_series.Remove(series))
        {
            series.Invalidated -= OnSeriesInvalidated;
            InvalidateVisual();
        }
    }

    /// <inheritdoc />
    protected override void DrawLayer(DrawingContext context)
    {
        var transform = Transform;

        if (transform is null)
        {
            return;
        }

        var renderContext = new SeriesRenderContext(transform, PlotBounds, RenderScaling, Bands);

        // Nothing a series draws leaves the plot. A reading outside the window still has a place on the chart -
        // the line that continues past the edge, the column a window cut through - and painting that place puts
        // ink in the axis' gutter, over its labels, where it reads as a fault rather than as data.
        using (context.PushClip(PlotBounds))
        {
            // Read by index rather than copied: painting can finish a lazy update, but it cannot add or remove a
            // series, and a frame should not pay for a copy of the list it almost never needs.
            for (var index = 0; index < _series.Count; index++)
            {
                var series = _series[index];

                // A hidden series stays on this layer's list - it is still the chart's series - and paints nothing.
                if (!series.Visible)
                {
                    continue;
                }

                series.Paint(context, renderContext);
            }
        }
    }

    private void OnSeriesInvalidated(object? sender, EventArgs e) => InvalidateVisual();
}
