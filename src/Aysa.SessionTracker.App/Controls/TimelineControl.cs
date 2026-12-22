using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Aysa.SessionTracker.Core;
using Aysa.SessionTracker.Core.News;

namespace Aysa.SessionTracker.App.Controls;

/// <summary>Draws the 24-hour session timeline (Forex Factory style) from a <see cref="TimelineModel"/>.</summary>
public sealed class TimelineControl : Control
{
    private const double LabelCol = 84, Gap = 10, TickRow = 18, GroupRow = 20, LaneH = 20, LaneGap = 5;

    private TimelineModel? _model;
    public bool Compact { get; init; }

    /// <summary>Raised with every news event whose dot is under the click (dots at the same time overlap).</summary>
    public event Action<IReadOnlyList<NewsEvent>>? NewsClicked;

    /// <summary>News lane centre line and x mapping of the last render, for hit-testing the dots.</summary>
    private double _newsY = -1, _x0, _lw;
    private const double HitRadius = 7;

    private List<NewsEvent> EventsAt(Point p)
    {
        if (_model is null || _newsY < 0 || Compact || Math.Abs(p.Y - _newsY) > LaneH / 2 + 2) return [];
        return _model.News.Where(n => n.Event is not null && Math.Abs(_x0 + n.At * _lw - p.X) <= HitRadius)
            .Select(n => n.Event!).OrderBy(n => n.TimeUtc).ThenByDescending(n => n.Impact).ToList();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var hit = EventsAt(e.GetPosition(this));
        Cursor = hit.Count > 0 ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
        ToolTip.SetTip(this, hit.Count == 0 ? null : string.Join("\n", hit.Select(n => $"{n.Currency} {n.Title}")) + "\nClick for details");
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton != MouseButton.Left) return;
        var hit = EventsAt(e.GetPosition(this));
        if (hit.Count > 0) NewsClicked?.Invoke(hit);
    }

    public void Update(TimelineModel model)
    {
        var relayout = _model is null || _model.Lanes.Count != model.Lanes.Count ||
                       !_model.Lanes.Select(l => l.GroupTitle).SequenceEqual(model.Lanes.Select(l => l.GroupTitle));
        _model = model;
        if (relayout) InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Compact) return new Size(0, 22);
        if (_model is null) return new Size(0, 200);
        double h = TickRow;
        string? group = null;
        foreach (var lane in _model.Lanes)
        {
            if (lane.GroupTitle != group && lane.GroupTitle.Length > 0) { h += GroupRow; group = lane.GroupTitle; }
            h += LaneH + LaneGap;
        }
        return new Size(0, h + 4);
    }

    private static readonly Typeface Face = new(Ui.Inter);
    private static readonly Typeface FaceBold = new(Ui.Inter, FontStyle.Normal, FontWeight.SemiBold);

    private static FormattedText Text(string s, double size, IBrush brush, bool bold = false) =>
        new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, bold ? FaceBold : Face, size, brush);

    /// <summary>Closed segments come from the model as TimelineBuilder.GreyFill; draw them in the theme's grey.</summary>
    private static Color SegColor(string c) => c == TimelineBuilder.GreyFill ? Ui.GreyFill : Color.Parse(c);

    public override void Render(DrawingContext ctx)
    {
        var m = _model;
        if (m is null) return;
        if (Compact) { RenderCompact(ctx, m); return; }
        // Transparent fill: makes the whole control hit-testable, so clicks near a dot (not only on it) arrive.
        ctx.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));

        var w = Bounds.Width;
        var x0 = LabelCol + Gap;
        var lw = Math.Max(10, w - x0);
        double X(double f) => x0 + f * lw;

        // Ticks
        var muted = Ui.B(Ui.Muted2);
        foreach (var (at, label) in m.Ticks)
            ctx.DrawText(Text(label, 11, muted), new Point(X(at), 0));

        _x0 = x0; _lw = lw; _newsY = -1;
        var y = TickRow;
        double lanesTop = y, lanesBottom = y;
        string? group = null;
        var laneBg = Ui.B(Ui.Lane);
        foreach (var lane in m.Lanes)
        {
            if (lane.GroupTitle != group && lane.GroupTitle.Length > 0)
            {
                ctx.DrawText(Text(lane.GroupTitle, 11, muted, bold: true), new Point(x0, y + 3));
                y += GroupRow;
                group = lane.GroupTitle;
            }
            var name = Text(lane.Label, 12, Ui.B(Ui.Muted));
            ctx.DrawText(name, new Point(LabelCol - name.Width, y + (LaneH - name.Height) / 2));

            var laneRect = new Rect(x0, y, lw, LaneH);
            if (lane.IsNews)
            {
                _newsY = y + LaneH / 2;
                var dash = new Pen(Ui.B(Ui.LineStrong), 1, new DashStyle([3, 3], 0));
                ctx.DrawLine(dash, new Point(x0, y), new Point(x0 + lw, y));
                foreach (var n in m.News)
                {
                    var c = Ui.ImpactColor(n.Impact);
                    var brush = new SolidColorBrush(c, n.Past ? 0.45 : 1);
                    ctx.DrawEllipse(brush, null, new Point(X(n.At), y + LaneH / 2), 5, 5);
                }
            }
            else
            {
                ctx.DrawRectangle(laneBg, null, laneRect, 4, 4);
                foreach (var s in lane.Segments)
                {
                    var r = new Rect(X(s.From), y, Math.Max(1, (s.To - s.From) * lw), LaneH);
                    ctx.DrawRectangle(Ui.B(SegColor(s.Color)), null, r, 4, 4);
                    if (s.Label.Length > 0 && r.Width > 24)
                    {
                        var fg = s.Active ? Ui.B(Ui.SegmentInk) : Ui.B(Ui.TimelineLabel);
                        var t = Text(s.Label, 11, fg, bold: true);
                        t.MaxTextWidth = r.Width - 8;
                        t.MaxLineCount = 1;
                        t.Trimming = TextTrimming.CharacterEllipsis;
                        using (ctx.PushClip(r))
                            ctx.DrawText(t, new Point(r.X + 6, y + (LaneH - t.Height) / 2));
                    }
                }
            }
            y += LaneH + LaneGap;
            lanesBottom = y - LaneGap;
        }

        // Key-range band across all lanes
        var gold = Ui.Gold;
        var bandPen = new Pen(new SolidColorBrush(gold, 0.6), 1, new DashStyle([3, 3], 0));
        foreach (var (from, to) in m.KeyBands)
        {
            var r = new Rect(X(from), lanesTop, (to - from) * lw, lanesBottom - lanesTop);
            ctx.DrawRectangle(new SolidColorBrush(gold, 0.10), null, r);
            ctx.DrawLine(bandPen, r.TopLeft, r.BottomLeft);
            ctx.DrawLine(bandPen, r.TopRight, r.BottomRight);
        }

        // Market close/open edges
        var edgePen = new Pen(Ui.B(Ui.Muted2), 1, new DashStyle([3, 3], 0));
        foreach (var e in m.MarketEdges)
            ctx.DrawLine(edgePen, new Point(X(e), lanesTop), new Point(X(e), lanesBottom));

        // Now line
        var nx = X(m.Now);
        ctx.DrawLine(new Pen(new SolidColorBrush(Ui.NowLine, 0.35), 6), new Point(nx, lanesTop - 4), new Point(nx, lanesBottom + 4));
        ctx.DrawLine(new Pen(Ui.B(Ui.NowLine), 2), new Point(nx, lanesTop - 4), new Point(nx, lanesBottom + 4));
    }

    /// <summary>Mini mode: Forex Factory sessions in two thin rows, key band and now line.</summary>
    private void RenderCompact(DrawingContext ctx, TimelineModel m)
    {
        var r = new Rect(Bounds.Size);
        ctx.DrawRectangle(Ui.B(Ui.Lane), null, r, 4, 4);
        using var _ = ctx.PushClip(new RoundedRect(r, 4));
        var lanes = m.Lanes.Where(l => !l.IsNews && l.GroupTitle.StartsWith("FOREX", StringComparison.Ordinal)).ToList();
        if (lanes.Count == 0) lanes = m.Lanes.Where(l => !l.IsNews && l.GroupTitle.StartsWith("MY", StringComparison.Ordinal)).ToList();
        var half = r.Height / 2;
        for (var i = 0; i < lanes.Count; i++)
        {
            var top = (i % 2) * half;
            foreach (var s in lanes[i].Segments)
                ctx.DrawRectangle(new SolidColorBrush(SegColor(s.Color), s.Active ? 0.85 : 0.9), null,
                    new Rect(s.From * r.Width, top, (s.To - s.From) * r.Width, half));
        }
        foreach (var (from, to) in m.KeyBands)
        {
            var b = new Rect(from * r.Width, 0, (to - from) * r.Width, r.Height);
            ctx.DrawRectangle(new SolidColorBrush(Ui.Gold, 0.35), new Pen(Ui.B(Ui.Gold), 1), b);
        }
        ctx.DrawLine(new Pen(Ui.B(Ui.NowLine), 2), new Point(m.Now * r.Width, 0), new Point(m.Now * r.Width, r.Height));
    }
}
