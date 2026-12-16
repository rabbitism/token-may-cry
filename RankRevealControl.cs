using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Rabbitism.TokenMayCry;

/// <summary>
/// The whole show: a fully custom-drawn, animated Stylish Rank reveal (rank roll, slam,
/// shockwaves, sparks, style meter and breakdown). No images or XAML required.
/// </summary>
internal sealed class RankRevealControl : Control
{
    private const double DesignWidth = 620;
    private const double DesignHeight = 430;
    private const double StageScale = 0.70;
    public const double StageWidth = DesignWidth * StageScale;
    public const double StageHeight = DesignHeight * StageScale;
    public const double TotalSeconds = 7.2;

    private const double FadeOutStart = 6.55;
    private const double RollStart = 0.07;
    private const double TitleDelay = 0.08;
    private const double ScoreDelay = 0.22;
    private const double PanelRight = 604;
    private const double PanelBottom = 414;
    private const double ColumnLeft = 40;
    private const double ColumnRight = 170;
    private const double ColumnDividerX = 186;
    private const double MainCenterX = 402;
    private const double MeterX = 206;
    private const double MeterY = 354;
    private const double MeterWidth = 380;
    private const double MeterHeight = 13;
    private const double MagicalCornerRadius = 34;

    private static readonly Point RankCenter = new(MainCenterX, 146);
    private static readonly Rect MagicalPanelRect = new(16, 16, 588, 398);

    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("zh-CN");

    private static readonly Typeface Impact = new(new FontFamily("Impact"), FontStyle.Normal, FontWeight.Normal);
    private static readonly Typeface MagicalRankFace = new(new FontFamily("Arial Rounded MT Bold"), FontStyle.Normal, FontWeight.Bold);
    private static readonly Typeface YaHei = new(new FontFamily("Microsoft YaHei UI"), FontStyle.Normal, FontWeight.Normal);
    private static readonly Typeface YaHeiBold = new(new FontFamily("Microsoft YaHei UI"), FontStyle.Normal, FontWeight.Bold);
    private static readonly Typeface YaHeiBlack = new(new FontFamily("Microsoft YaHei UI"), FontStyle.Italic, FontWeight.Black);
    private static readonly Typeface Tech = new(new FontFamily("Bahnschrift"), FontStyle.Normal, FontWeight.SemiBold);
    private static readonly Typeface TechBold = new(new FontFamily("Bahnschrift"), FontStyle.Normal, FontWeight.Bold);

    private static readonly Geometry PanelGeometry = Polygon(
        (70, 16), (PanelRight, 16), (PanelRight, 366), (554, PanelBottom), (16, PanelBottom), (16, 62));
    private static readonly Geometry SparkleGeometry = Polygon(
        (0, -1), (0.28, -0.28), (1, 0), (0.28, 0.28), (0, 1), (-0.28, 0.28), (-1, 0), (-0.28, -0.28));

    private static readonly Geometry MainSlashBand = Polygon((96, 330), (566, 52), (604, 104), (140, 380));
    private static readonly Geometry ThinSlashBand = Polygon((150, 364), (588, 100), (PanelRight, 116), (172, 382));

    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _stopwatch = new();
    private readonly List<Spark> _sparks = [];
    private readonly List<Ember> _embers = [];

    private ScorePresentation? _presentation;
    private TimeSpan _elapsed;
    private bool _playing;
    private RevealStyle _style = RevealStyle.Dmc;
    private double _lockTime;
    private StyleRank[] _rollRanks = [];

    public RankRevealControl()
    {
        ClipToBounds = true;
        IsHitTestVisible = false;
        Focusable = false;

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(15), DispatcherPriority.Render, OnTick);
    }

    public bool IsPlaying => _playing;
    public bool IsExpired => _elapsed.TotalSeconds >= TotalSeconds;

    public RevealStyle Style
    {
        get => _style;
        set
        {
            if (_style == value) return;
            _style = value;
            if (_presentation is not null)
            {
                BuildSparks(_presentation.Result.Rank);
                BuildEmbers(_presentation.Result.Rank);
            }
            InvalidateVisual();
        }
    }

    private bool IsMagical => _style == RevealStyle.Magical;

    public void Play(ScorePresentation presentation)
    {
        _presentation = presentation;
        _elapsed = TimeSpan.Zero;
        _lockTime = presentation.Result.Rank == StyleRank.D ? 0.24 : 0.62;
        _rollRanks = BuildRollSequence(presentation.Result.Rank);
        BuildSparks(presentation.Result.Rank);
        BuildEmbers(presentation.Result.Rank);
        _stopwatch.Restart();
        _playing = true;
        if (!_timer.IsEnabled) _timer.Start();
        InvalidateVisual();
    }

    public void Stop()
    {
        _playing = false;
        _timer.Stop();
        _stopwatch.Stop();
        _presentation = null;
        _sparks.Clear();
        _embers.Clear();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (!_playing) return;
        _elapsed = _stopwatch.Elapsed;
        if (_elapsed.TotalSeconds >= TotalSeconds)
        {
            _playing = false;
            _elapsed = TimeSpan.FromSeconds(TotalSeconds);
            _timer.Stop();
        }

        InvalidateVisual();
    }

    private static StyleRank[] BuildRollSequence(StyleRank finalRank)
    {
        var f = (int)finalRank;
        if (f <= 0) return [];

        // Slot-machine roll through every lower tier (twice for the higher grades),
        // always leaving the final rank for the dramatic slam.
        var steps = new List<StyleRank>();
        var cycles = f switch { 1 => 3, 2 => 3, 3 => 2, _ => 2 };
        var last = f >= 5 ? f + 1 : f;
        for (var c = 0; c < cycles; c++)
        {
            for (var i = 0; i < last; i++)
            {
                var value = i % (f + 1);
                if (value == f) value = 0;
                steps.Add((StyleRank)value);
            }
        }

        return [.. steps];
    }

    private void BuildSparks(StyleRank rank)
    {
        _sparks.Clear();
        var count = rank switch
        {
            StyleRank.SSS => 78,
            StyleRank.SS => 52,
            StyleRank.S => 36,
            StyleRank.A => 22,
            StyleRank.B => 12,
            StyleRank.C => 6,
            _ => 3
        };
        var rng = new Random(7919 + (int)rank * 131);
        for (var i = 0; i < count; i++)
        {
            var angle = rng.NextDouble() * Math.PI * 2;
            var speed = 170 + rng.NextDouble() * (rank >= StyleRank.S ? 560 : 330);
            var palette = RankPalette.For(rank, _style);
            var color = (i % 5) switch
            {
                0 => Colors.White,
                1 => palette.Light,
                2 => palette.Glow,
                3 => palette.Primary,
                _ => palette.Accent
            };
            _sparks.Add(new Spark(
                angle,
                speed,
                2.0 + rng.NextDouble() * 5.5,
                0.42 + rng.NextDouble() * 0.72,
                rng.NextDouble() * 0.06,
                color,
                0.75 + rng.NextDouble() * 0.6,
                IsMagical ? i % 3 : 0));
        }
    }

    private void BuildEmbers(StyleRank rank)
    {
        _embers.Clear();
        if (!IsMagical && rank < StyleRank.S) return;
        var palette = RankPalette.For(rank, _style);
        var count = IsMagical
            ? (rank >= StyleRank.SS ? 24 : 16)
            : (rank >= StyleRank.SSS ? 34 : rank >= StyleRank.SS ? 26 : 18);
        var rng = new Random(104729 + (int)rank * 37);
        for (var i = 0; i < count; i++)
        {
            _embers.Add(new Ember(
                MainCenterX - 190 + rng.NextDouble() * 380,
                IsMagical ? 170 + rng.NextDouble() * 210 : 180 + rng.NextDouble() * 190,
                IsMagical ? 110 + rng.NextDouble() * 150 : 70 + rng.NextDouble() * 150,
                IsMagical ? 1.7 + rng.NextDouble() * 1.8 : 1.3 + rng.NextDouble() * 1.9,
                rng.NextDouble() * 2.0,
                8 + rng.NextDouble() * 22,
                IsMagical ? 4 + rng.NextDouble() * 5.5 : 0.9 + rng.NextDouble() * 2.2,
                1.6 + rng.NextDouble() * 2.6,
                (i % 4) switch
                {
                    0 => palette.Primary,
                    1 => palette.Accent,
                    2 => palette.Glow,
                    _ => Colors.White
                }));
        }
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var p = _presentation;
        if (p == null) return;

        var t = _elapsed.TotalSeconds;
        var fade = 1.0 - EaseInCubic(Clamp01((t - FadeOutStart) / (TotalSeconds - FadeOutStart)));
        if (fade <= 0.001) return;

        var enter = EaseOutCubic(Clamp01(t / 0.24));
        var enterX = (1.0 - enter) * 46.0;
        var exitY = (1.0 - fade) * 14.0;
        var palette = RankPalette.For(p.Result.Rank, _style);
        var burstAge = t - _lockTime;

        using (context.PushOpacity(fade))
        using (context.PushTransform(Matrix.CreateScale(StageScale, StageScale) * Matrix.CreateTranslation(enterX, exitY)))
        {
            if (IsMagical)
            {
                DrawMagicalPanel(context, palette, t, burstAge);
                using (context.PushClip(new RoundedRect(MagicalPanelRect, MagicalCornerRadius)))
                {
                    DrawMagicalDecor(context, palette, p.Result.Rank, t, burstAge);
                    DrawShockwaves(context, palette, p.Result.Rank, burstAge);
                    DrawMagicalHearts(context, palette, t, burstAge);
                }
            }
            else
            {
                DrawPanel(context, palette);

                using (context.PushGeometryClip(PanelGeometry))
                {
                    DrawCardTexture(context, palette, t);
                    DrawRays(context, palette, p.Result.Rank, t, burstAge);
                    DrawPreSlashWipe(context, palette, t, _lockTime);
                    DrawSlashBands(context, palette, t, burstAge);
                    DrawShockwaves(context, palette, p.Result.Rank, burstAge);
                    DrawEmbers(context, palette, t, burstAge);
                }
            }

            DrawHeader(context, p, palette, t);
            DrawBreakdown(context, p, palette, t);
            DrawRank(context, p, palette, t);
            DrawTitles(context, p, palette, t);
            DrawScore(context, p, palette, t);
            DrawBadges(context, p, palette, t);

            DrawSparks(context, palette, burstAge);
            DrawFlash(context, palette, burstAge);
        }
    }

    private static void DrawPanel(DrawingContext context, RankPalette palette)
    {
        // Soft drop shadow.
        using (context.PushTransform(Matrix.CreateTranslation(0, 7)))
        {
            context.DrawGeometry(new SolidColorBrush(Colors.Black, 0.55), null, PanelGeometry);
        }

        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0xF4, 0x17, 0x16, 0x1C), 0),
                new GradientStop(Color.FromArgb(0xF4, 0x0B, 0x0B, 0x0F), 1)
            }
        };
        context.DrawGeometry(fill, null, PanelGeometry);

        // Theme wash on the right half.
        var wash = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.4, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(palette.Dark.WithAlpha(0), 0),
                new GradientStop(palette.Dark.WithAlpha(87), 1)
            }
        };
        context.DrawGeometry(wash, null, PanelGeometry);

        // Crisp border + a hot accent on the cut corner.
        context.DrawGeometry(null, new Pen(Brush(palette.Primary, 0.58), 1.6), PanelGeometry);
        context.DrawLine(new Pen(Brush(palette.Accent, 0.95), 3.0), new Point(24, 62), new Point(72, 22));
        context.DrawLine(new Pen(Brush(palette.Primary, 0.65), 2.0), new Point(16, 70), new Point(74, 16));
        context.DrawLine(new Pen(Brush(Colors.White, 0.10), 1.0), new Point(104, 26), new Point(PanelRight - 14, 26));
    }

    private static void DrawCardTexture(DrawingContext context, RankPalette palette, double t)
    {
        var pen = new Pen(Brush(Colors.White, 0.028), 1);
        for (var x = 40.0; x < DesignWidth + 160; x += 34)
        {
            context.DrawLine(pen, new Point(x, 16), new Point(x - 120, PanelBottom));
        }

        // Slow light sweep across the card.
        var sweep = (t * 0.16) % 1.6 - 0.3;
        if (sweep is > 0 and < 1)
        {
            var a = Math.Sin(Math.PI * Clamp01(sweep)) * 0.05;
            var sx = -120 + sweep * 860;
            context.DrawGeometry(
                Brush(palette.Light, a),
                null,
                Polygon((sx, 16), (sx + 46, 16), (sx - 74, PanelBottom), (sx - 120, PanelBottom)));
        }
    }

    private static void DrawRays(DrawingContext context, RankPalette palette, StyleRank rank, double t, double burstAge)
    {
        if (rank < StyleRank.A || burstAge <= 0) return;
        var reveal = EaseOutCubic(Clamp01(burstAge / 0.45));
        var alive = Math.Max(0, 1.0 - Clamp01((burstAge - 3.4) / 1.6));
        var opacity = reveal * alive;
        if (opacity <= 0.001) return;

        var count = rank switch
        {
            StyleRank.SSS => 20,
            StyleRank.SS => 16,
            StyleRank.S => 12,
            _ => 8
        };
        var baseAlpha = (rank >= StyleRank.S ? 0.11 : 0.065) * opacity * (0.82 + 0.18 * Math.Sin(t * 3.1));
        var rotation = t * (rank >= StyleRank.SSS ? 0.32 : 0.18);
        DrawRayLayer(context, palette, rotation, count, baseAlpha, 0.058);

        if (rank >= StyleRank.SS)
        {
            DrawRayLayer(context, palette, -rotation * 0.7 + 0.2, rank == StyleRank.SSS ? 13 : 10, baseAlpha * 0.62, 0.040);
        }
    }

    private static void DrawRayLayer(
        DrawingContext context,
        RankPalette palette,
        double rotation,
        int count,
        double alpha,
        double halfAngle)
    {
        for (var i = 0; i < count; i++)
        {
            var angle = rotation + i * Math.PI * 2 / count;
            var brush = i % 2 == 0
                ? Brush(palette.Primary, alpha)
                : Brush(palette.Accent, alpha * 0.72);
            context.DrawGeometry(brush, null, Wedge(RankCenter, angle, 108, 560, halfAngle));
        }
    }

    private static void DrawPreSlashWipe(DrawingContext context, RankPalette palette, double t, double lockTime)
    {
        var p = Clamp01(t / Math.Max(0.2, lockTime * 0.95));
        if (p >= 1) return;
        var a = Math.Sin(Math.PI * p) * 0.56;
        var x = -190 + p * 940;
        context.DrawGeometry(Brush(palette.Light, a * 0.55), null,
            Polygon((x, 16), (x + 58, 16), (x - 70, PanelBottom), (x - 128, PanelBottom)));
        context.DrawGeometry(Brush(palette.Accent, a), null,
            Polygon((x - 16, 16), (x - 5, 16), (x - 133, PanelBottom), (x - 144, PanelBottom)));
    }

    private static void DrawSlashBands(DrawingContext context, RankPalette palette, double t, double burstAge)
    {
        var reveal = EaseOutCubic(Clamp01(burstAge / 0.3));
        if (reveal <= 0) return;
        var pulse = 0.78 + 0.22 * Math.Sin(t * 3.6);
        using (context.PushOpacity(reveal))
        {
            var bandFill = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(palette.Accent.WithAlpha(0), 0),
                    new GradientStop(palette.Accent.WithAlpha((byte)(0xDA * pulse)), 0.22),
                    new GradientStop(palette.Primary.WithAlpha((byte)(0xCE * pulse)), 0.62),
                    new GradientStop(palette.Accent.WithAlpha(0), 1)
                }
            };
            context.DrawGeometry(bandFill, null, MainSlashBand);
            context.DrawGeometry(Brush(palette.Light, 0.55 * pulse), null, ThinSlashBand);
        }
    }

    private static void DrawShockwaves(DrawingContext context, RankPalette palette, StyleRank rank, double burstAge)
    {
        if (burstAge <= 0) return;
        var rings = rank switch
        {
            StyleRank.SSS => 3,
            >= StyleRank.S => 2,
            _ => 1
        };
        for (var i = 0; i < rings; i++)
        {
            var age = burstAge - i * 0.075;
            if (age <= 0 || age >= 0.58) continue;
            var q = age / 0.58;
            var radius = 64 + (rank >= StyleRank.SS ? 390 : 310) * EaseOutCubic(q);
            var a = Math.Pow(1 - q, 1.6) * (rank >= StyleRank.S ? 0.7 : 0.42);
            var color = i == 1 ? palette.Light : (i == 2 ? palette.Accent : palette.Glow);
            context.DrawEllipse(null, new Pen(Brush(color, a), 1.0 + 5.5 * (1 - q)), RankCenter, radius, radius);
        }
    }

    private void DrawEmbers(DrawingContext context, RankPalette palette, double t, double burstAge)
    {
        if (burstAge <= 0 || _embers.Count == 0) return;
        var reveal = Clamp01(burstAge / 0.5);
        foreach (var e in _embers)
        {
            var raw = (t - _lockTime + e.Offset) / e.Period;
            var life = raw - Math.Floor(raw);
            var alpha = Math.Sin(Math.PI * life) * 0.72 * reveal;
            if (alpha <= 0.01) continue;
            var x = e.X + Math.Sin((t + e.Offset) * 1.7) * e.Wobble;
            var y = e.Y - life * e.Rise;
            context.DrawEllipse(Brush(e.Color, alpha), null, new Point(x, y), e.Size, e.Size);
        }
    }

    // ------------------------------------------------------------- magical style

    private static void DrawMagicalPanel(DrawingContext context, RankPalette palette, double t, double burstAge)
    {
        var rect = MagicalPanelRect;

        // Soft plum drop shadow.
        using (context.PushTransform(Matrix.CreateTranslation(0, 7)))
        {
            context.DrawRectangle(Brush(Rgb(0x5A2A6E), 0.24), null, rect, MagicalCornerRadius, MagicalCornerRadius);
        }

        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0xFA, 0xFF, 0xFF, 0xFF), 0),
                new GradientStop(Color.FromArgb(0xFA, 0xFF, 0xF2, 0xFC), 0.55),
                new GradientStop(Color.FromArgb(0xFA, 0xF2, 0xF6, 0xFF), 1)
            }
        };
        context.DrawRectangle(fill, new Pen(Brush(palette.Primary, 0.95), 2.4), rect, MagicalCornerRadius, MagicalCornerRadius);

        var inner = new Rect(rect.X + 4.5, rect.Y + 4.5, rect.Width - 9, rect.Height - 9);
        context.DrawRectangle(null, new Pen(Brush(Colors.White, 0.88), 1.3), inner, MagicalCornerRadius - 4, MagicalCornerRadius - 4);
    }

    private void DrawMagicalDecor(DrawingContext context, RankPalette palette, StyleRank rank, double t, double burstAge)
    {
        // Pastel bokeh blobs.
        context.DrawEllipse(Brush(Rgb(0xFF9AD8), 0.16), null, new Point(528, 74), 150, 150);
        context.DrawEllipse(Brush(Rgb(0x8FE3FF), 0.17), null, new Point(84, 392), 132, 132);
        context.DrawEllipse(Brush(Rgb(0xFFE58A), 0.20), null, new Point(566, 352), 98, 98);
        context.DrawEllipse(Brush(Rgb(0xC9B4FF), 0.14), null, new Point(226, 62), 88, 88);

        // Pre-lock pastel wipe.
        var wipe = Clamp01(t / Math.Max(0.2, _lockTime * 0.95));
        if (wipe < 1)
        {
            var a = Math.Sin(Math.PI * wipe) * 0.55;
            var x = -190 + wipe * 940;
            context.DrawGeometry(Brush(Colors.White, a * 0.72), null,
                Polygon((x, 16), (x + 62, 16), (x - 66, PanelBottom), (x - 128, PanelBottom)));
            context.DrawGeometry(Brush(palette.Primary, a), null,
                Polygon((x - 16, 16), (x - 4, 16), (x - 132, PanelBottom), (x - 144, PanelBottom)));
        }

        if (burstAge > 0)
        {
            var reveal = EaseOutCubic(Clamp01(burstAge / 0.45));
            var alive = Math.Max(0, 1.0 - Clamp01((burstAge - 3.8) / 1.6));
            var opacity = reveal * alive;
            if (opacity > 0.001)
            {
                const int count = 12;
                var baseAlpha = (rank >= StyleRank.S ? 0.12 : 0.085) * opacity * (0.82 + 0.18 * Math.Sin(t * 3.0));
                var rotation = t * (rank >= StyleRank.SS ? 0.30 : 0.20);
                for (var i = 0; i < count; i++)
                {
                    var angle = rotation + i * Math.PI * 2 / count;
                    var brush = (i % 3) switch
                    {
                        0 => Brush(palette.Primary, baseAlpha),
                        1 => Brush(palette.Accent, baseAlpha * 0.85),
                        _ => Brush(Rgb(0xFFE36B), baseAlpha * 0.80)
                    };
                    context.DrawGeometry(brush, null, Wedge(RankCenter, angle, 98, 560, 0.085));
                }
            }
        }

        // Iridescent diagonal ribbons behind the rank.
        var bandReveal = EaseOutCubic(Clamp01(burstAge / 0.3));
        if (bandReveal > 0)
        {
            var pulse = 0.84 + 0.16 * Math.Sin(t * 3.4);
            using (context.PushOpacity(bandReveal))
            {
                var bandFill = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                    GradientStops =
                    {
                        new GradientStop(palette.Accent.WithAlpha(0), 0),
                        new GradientStop(palette.Accent.WithAlpha((byte)(0xB0 * pulse)), 0.20),
                        new GradientStop(palette.Primary.WithAlpha((byte)(0xB8 * pulse)), 0.58),
                        new GradientStop(Rgb(0x7FE7FF).WithAlpha((byte)(0x92 * pulse)), 0.84),
                        new GradientStop(palette.Accent.WithAlpha(0), 1)
                    }
                };
                context.DrawGeometry(bandFill, null, MainSlashBand);
                context.DrawGeometry(Brush(Colors.White, 0.52 * pulse), null, ThinSlashBand);
                context.DrawGeometry(Brush(palette.Primary, 0.20 * pulse), null,
                    Polygon((118, 342), (574, 76), (590, 94), (134, 360)));
            }
        }

        // Twinkling sparkles scattered around the card.
        var twinkleReveal = Clamp01(t / 0.4);
        if (twinkleReveal > 0)
        {
            (double X, double Y, double Size, double Speed, double Phase, int ColorIndex)[] stars =
            [
                (262, 74, 11, 4.2, 0.2, 2), (558, 88, 9, 5.1, 1.4, 0), (566, 236, 8, 4.6, 2.6, 1),
                (236, 262, 7, 5.4, 0.9, 3), (346, 64, 6, 4.8, 3.2, 0), (582, 326, 7, 4.3, 1.9, 2),
                (250, 342, 8, 5.0, 2.2, 1), (196, 192, 5, 4.4, 0.5, 0), (596, 176, 5, 4.9, 2.9, 3)
            ];
            foreach (var star in stars)
            {
                var twinkle = 0.35 + 0.65 * (0.5 + 0.5 * Math.Sin(t * star.Speed + star.Phase));
                var color = star.ColorIndex switch
                {
                    0 => Colors.White,
                    1 => palette.Primary,
                    2 => Rgb(0xFFE36B),
                    _ => Rgb(0x7FE7FF)
                };
                DrawSparkle(context, new Point(star.X, star.Y), star.Size, color, 0.9 * twinkle * twinkleReveal, t * 0.5 + star.Phase);
            }
        }
    }

    private void DrawMagicalHearts(DrawingContext context, RankPalette palette, double t, double burstAge)
    {
        if (burstAge <= 0 || _embers.Count == 0) return;
        var reveal = Clamp01(burstAge / 0.5);
        for (var i = 0; i < _embers.Count; i++)
        {
            var e = _embers[i];
            var raw = (t - _lockTime + e.Offset) / e.Period;
            var life = raw - Math.Floor(raw);
            var alpha = Math.Sin(Math.PI * life) * 0.84 * reveal;
            if (alpha <= 0.01) continue;
            var x = e.X + Math.Sin((t + e.Offset) * 1.8) * e.Wobble;
            var y = e.Y - life * e.Rise;
            if (i % 3 == 1)
            {
                DrawSparkle(context, new Point(x, y), e.Size * 1.15, e.Color, Clamp01(alpha), (t + e.Offset) * 0.9);
            }
            else
            {
                DrawHeart(context, new Point(x, y), e.Size * 1.45, e.Color, Clamp01(alpha), Math.Sin((t + e.Offset) * 1.1) * 0.28);
            }
        }
    }

    private void DrawHeader(DrawingContext context, ScorePresentation p, RankPalette palette, double t)
    {
        if (IsMagical)
        {
            // Heart-star badge + gradient wordmark (matches the mod icon).
            DrawMagicBadge(context, new Point(82, 41), 31, t);
            DrawText(context, "TOKEN MAY CRY", Impact, 24, MagicalTitleBrush(t), 107, 25);
            DrawText(context, p.MissionText, Tech, 10.5, Brush(Rgb(0x9A7DB0)), 107, 54);
        }
        else
        {
            // Accent tick + wordmark.
            context.DrawRectangle(Brush(palette.Accent, 0.95), null, new Rect(79, 29, 4, 22), 1.5, 1.5);
            DrawText(context, "TOKEN MAY CRY", Impact, 24, Brush(Color.FromArgb(0xFF, 0xF5, 0xF2, 0xEA)), 90, 25);
            DrawText(context, p.MissionText, Tech, 10.5, Brush(Color.FromArgb(0xFF, 0x9A, 0xA5, 0xB4)), 90, 54);
        }

        // Recent rank history (oldest -> newest, current highlighted).
        var history = p.History;
        if (history.Count == 0) return;
        var count = Math.Min(history.Count, 6);
        var startIndex = history.Count - count;
        const double boxW = 30;
        const double boxH = 27;
        const double gap = 4;
        var x = PanelRight - 12 - (count * boxW + (count - 1) * gap);
        const double y = 29;
        for (var i = 0; i < count; i++)
        {
            var rank = history[startIndex + i];
            var isCurrent = i == count - 1;
            var rp = RankPalette.For(rank, _style);
            var alpha = isCurrent ? 1.0 : 0.72;
            var label = StyleRanks.Key(rank);
            var size = label.Length >= 3 ? 12.5 : label.Length == 2 ? 14.5 : 16;
            if (IsMagical)
            {
                context.DrawRectangle(
                    Brush(isCurrent ? rp.Primary : rp.Light, isCurrent ? 0.96 : 0.86),
                    new Pen(Brush(rp.Primary, isCurrent ? 1.0 : 0.55), isCurrent ? 2.0 : 1.2),
                    new Rect(x, y, boxW, boxH),
                    8, 8);
                DrawCentered(context, label, Impact, size,
                    Brush(isCurrent ? Colors.White : rp.Dark, isCurrent ? 1.0 : 0.90), x + boxW / 2, y + 3.5);
            }
            else
            {
                context.DrawRectangle(
                    Brush(rp.Primary, isCurrent ? 0.32 : 0.12),
                    new Pen(Brush(rp.Primary, isCurrent ? 0.98 : 0.45), isCurrent ? 2.0 : 1.1),
                    new Rect(x, y, boxW, boxH),
                    3, 3);
                DrawCentered(context, label, Impact, size, Brush(isCurrent ? Colors.White : rp.Light, alpha), x + boxW / 2, y + 3.5);
            }
            x += boxW + gap;
        }
    }

    private void DrawBreakdown(DrawingContext context, ScorePresentation p, RankPalette palette, double t)
    {
        var divider = IsMagical ? Rgb(0x6B4A8A) : Colors.White;
        var dividerBase = IsMagical ? 0.16 : 0.10;

        // Divider between the stats column and the main show.
        context.DrawLine(new Pen(Brush(divider, dividerBase), 1), new Point(ColumnDividerX, 80), new Point(ColumnDividerX, PanelBottom - 14));

        DrawText(context, "STYLE BREAKDOWN", Tech, 10, Brush(IsMagical ? Rgb(0x8E6FA8) : Rgb(0x8C97A7)), ColumnLeft, 78);
        context.DrawLine(new Pen(Brush(divider, dividerBase + 0.02), 1), new Point(ColumnLeft, 95), new Point(ColumnRight, 95));

        var lines = p.Result.Lines;
        const double lineHeight = 19.5;
        var y = 101.0;
        for (var i = 0; i < lines.Count; i++)
        {
            var appear = Clamp01((t - (0.1 + i * 0.025)) / 0.2);
            if (appear <= 0) break;
            var line = lines[i];
            var alpha = appear;
            var slide = (1 - EaseOutCubic(appear)) * 6;

            DrawText(context, line.Label, YaHei, 11, Brush(IsMagical ? Rgb(0x6B4C82) : Rgb(0xA9B4C4), alpha), ColumnLeft - slide, y);
            var isPositive = line.Value >= 0;
            var value = Math.Round(Math.Abs(line.Value)).ToString("0", CultureInfo.InvariantCulture);
            var text = (isPositive ? "+" : "-") + value;
            var color = isPositive
                ? (IsMagical ? Rgb(0x0E9F6E) : Rgb(0x7DF2A0))
                : (IsMagical ? Rgb(0xD9435A) : Rgb(0xFF6B6B));
            DrawRight(context, text, TechBold, 12, Brush(color, alpha), ColumnRight + slide, y + 0.5);
            y += lineHeight;
        }

        // Stats block.
        var statsTop = Math.Max(y + 7, 150);
        var statsReveal = Clamp01((t - (ScoreDelay + 0.18)) / 0.3);
        if (statsReveal <= 0) return;
        context.DrawLine(new Pen(Brush(divider, (dividerBase + 0.02) * statsReveal), 1), new Point(ColumnLeft, statsTop), new Point(ColumnRight, statsTop));

        var stats = new (string Label, string Value, bool Highlight)[]
        {
            ("风格倍率", "×" + p.Result.Multiplier.ToString("0.00", CultureInfo.InvariantCulture), true),
            ("生成耗时", p.GenerationSeconds.ToString("0.0", CultureInfo.InvariantCulture) + "s", false),
            ("生成速度", p.Result.TokensPerSecond.ToString("0", CultureInfo.InvariantCulture) + " t/s", false),
            ("调用/工具", FormatCalls(p), false),
            ("输入/输出", FormatTokens(p) , false)
        };
        var sy = statsTop + 8;
        foreach (var (label, value, highlight) in stats)
        {
            if (sy > PanelBottom - 20) break;
            DrawText(context, label, YaHei, 10.5, Brush(IsMagical ? Rgb(0x8A6BA3) : Rgb(0x8E99A9), statsReveal), ColumnLeft, sy);
            DrawRight(context, value, highlight ? TechBold : Tech, 11.5,
                highlight ? Brush(palette.Primary, statsReveal) : Brush(IsMagical ? Rgb(0x4A2A5C) : Rgb(0xE8ECF2), statsReveal),
                ColumnRight, sy);
            sy += lineHeight;
        }
    }

    private static string FormatCalls(ScorePresentation p)
    {
        return $"{p.AssistantMessageCount} / {p.ToolCallCount}";
    }

    private static string FormatTokens(ScorePresentation p)
    {
        return $"{ShortTokens(p.InputTokens)} / {ShortTokens(p.OutputTokens)}";
    }

    private static string ShortTokens(long value)
    {
        if (value >= 1_000_000) return (value / 1_000_000.0).ToString("0.0", CultureInfo.InvariantCulture) + "M";
        if (value >= 1_000) return Math.Round(value / 1_000.0).ToString("0", CultureInfo.InvariantCulture) + "k";
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private void DrawRank(DrawingContext context, ScorePresentation p, RankPalette palette, double t)
    {
        var finalRank = p.Result.Rank;
        var lockTime = _lockTime;
        StyleRank shownRank;
        double scale, rotationDeg, alpha, glow;
        bool rolling;

        if (t < lockTime - 0.001)
        {
            if (_rollRanks.Length == 0) return;
            var rp = Clamp01((t - RollStart) / Math.Max(0.01, lockTime - RollStart));
            var index = Math.Min(_rollRanks.Length - 1, (int)(rp * _rollRanks.Length));
            shownRank = _rollRanks[index];
            rolling = true;
            var jitter = Math.Sin(index * 12.9898) * 0.5 + Math.Sin(index * 4.1414) * 0.5;
            scale = 0.76 + 0.035 * jitter;
            rotationDeg = -2.5 + 1.8 * jitter;
            alpha = 0.42 + 0.12 * jitter;
            glow = 0;
        }
        else
        {
            shownRank = finalRank;
            rolling = false;
            var u = t - lockTime;
            var st = Clamp01(u / 0.26);
            var back = EaseOutBack(st);
            scale = 2.15 + (1.0 - 2.15) * back;
            rotationDeg = -10.0 + 7.5 * EaseOutCubic(st);
            alpha = Clamp01(u / 0.045);
            glow = EaseOutCubic(Clamp01(u / 0.22));

            if (finalRank >= StyleRank.S)
            {
                scale *= 1.0 + 0.010 * Math.Sin(t * 3.4);
            }

            if (finalRank == StyleRank.SSS)
            {
                var shake = Math.Exp(-u * 9.0);
                rotationDeg += Math.Sin(t * 83.0) * 0.45 * shake;
            }
        }

        if (rolling)
        {
            var bandY = RankCenter.Y + 4;
            var brush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(palette.Primary.WithAlpha(0), 0),
                    new GradientStop(palette.Primary.WithAlpha(0xA0), 0.5),
                    new GradientStop(palette.Primary.WithAlpha(0), 1)
                }
            };
            context.DrawRectangle(brush, null, new Rect(212, bandY - 4, 380, 8), 4, 4);
        }

        DrawRankGlyph(context, shownRank, RankCenter, scale, rotationDeg, alpha, glow, !rolling, t, lockTime);
    }

    private void DrawRankGlyph(
        DrawingContext context,
        StyleRank rank,
        Point center,
        double scale,
        double rotationDeg,
        double alpha,
        double glow,
        bool isFinal,
        double t,
        double lockTime)
    {
        var magical = IsMagical;
        var label = StyleRanks.Key(rank);
        var fontSize = magical
            ? label.Length switch { 1 => 176, 2 => 160, _ => 146 }
            : label.Length switch { 1 => 172, 2 => 164, _ => 156 };
        var geometry = BuildCenteredGeometry(label, fontSize, magical ? MagicalRankFace : Impact);
        var pal = RankPalette.For(rank, _style);

        var matrix =
            Matrix.CreateScale(scale, scale) *
            Matrix.CreateSkew(magical ? -0.07 : -0.17, 0) *
            Matrix.CreateRotation(rotationDeg * Math.PI / 180.0) *
            Matrix.CreateTranslation(center.X, center.Y);

        using (context.PushOpacity(alpha))
        using (context.PushTransform(matrix))
        {
            if (!isFinal)
            {
                context.DrawGeometry(magical ? Brush(pal.Primary, 0.72) : Brush(pal.Light, 0.95), null, geometry);
                return;
            }

            if (magical)
            {
                // Soft plum sticker shadow.
                using (context.PushTransform(Matrix.CreateTranslation(4.5, 5.5)))
                {
                    context.DrawGeometry(Brush(Rgb(0x5A2A6E), 0.26), null, geometry);
                }

                if (glow > 0)
                {
                    var pulse = 0.84 + 0.16 * Math.Sin(t * 4.4);
                    DrawGlow(context, geometry, pal.Glow, 32, 0.10 * glow * pulse);
                    DrawGlow(context, geometry, pal.Glow, 17, 0.16 * glow * pulse);
                    DrawGlow(context, geometry, pal.Primary, 9, 0.25 * glow * pulse);
                    if (rank == StyleRank.SSS)
                    {
                        DrawGlow(context, geometry, Rgb(0x7FE7FF), 42, 0.10 * glow * pulse);
                    }
                }

                var magicalFill = BuildRankFill(rank, t, pal);
                var magicalOutline = new Pen(Brush(Colors.White, 0.98), rank >= StyleRank.SS ? 4.8 : 3.8)
                {
                    LineJoin = PenLineJoin.Round
                };
                context.DrawGeometry(magicalFill, magicalOutline, geometry);
                context.DrawGeometry(null, new Pen(Brush(pal.Primary, 0.45 * glow), 1.2) { LineJoin = PenLineJoin.Round }, geometry);

                // Sticker-style sparkles around the letters.
                if (glow > 0)
                {
                    var k = fontSize / 160.0;
                    var sparkleAlpha = (0.55 + 0.45 * Math.Sin(t * 5.2)) * glow;
                    DrawSparkle(context, new Point(-128 * k, -68 * k), 15 * k, Colors.White, 0.85 * sparkleAlpha, t * 1.1);
                    DrawSparkle(context, new Point(132 * k, -54 * k), 12 * k, Rgb(0xFFE86B), 0.85 * sparkleAlpha, -t * 0.9 + 0.4);
                    DrawSparkle(context, new Point(138 * k, 58 * k), 10 * k, pal.Accent, 0.80 * sparkleAlpha, t * 1.3 + 0.8);
                    DrawSparkle(context, new Point(-116 * k, 62 * k), 9 * k, pal.Primary, 0.80 * sparkleAlpha, -t * 1.05 + 0.2);
                    if (rank >= StyleRank.SS)
                    {
                        DrawSparkle(context, new Point(8 * k, -98 * k), 11 * k, Colors.White, 0.85 * sparkleAlpha, t * 0.8 + 0.5);
                    }
                }
            }
            else
            {
                // Chunky offset shadow for that arcade-logo look.
                using (context.PushTransform(Matrix.CreateTranslation(6, 8)))
                {
                    context.DrawGeometry(Brush(Colors.Black, 0.62), null, geometry);
                }

                if (glow > 0)
                {
                    var pulse = 0.84 + 0.16 * Math.Sin(t * 4.2);
                    DrawGlow(context, geometry, pal.Glow, 34, 0.075 * glow * pulse);
                    DrawGlow(context, geometry, pal.Glow, 20, 0.13 * glow * pulse);
                    DrawGlow(context, geometry, pal.Primary, 11, 0.24 * glow * pulse);
                    if (rank == StyleRank.SSS)
                    {
                        DrawGlow(context, geometry, pal.Light, 50, 0.065 * glow * pulse);
                    }
                }

                var fill = BuildRankFill(rank, t, pal);
                var outline = new Pen(Brush(pal.Outline, 0.94), rank >= StyleRank.SS ? 2.9 : 2.2)
                {
                    LineJoin = PenLineJoin.Round
                };
                context.DrawGeometry(fill, outline, geometry);
            }

            // Bright diagonal shine sweep clipped inside the letter shapes.
            var sinceLock = t - lockTime;
            if (sinceLock >= 0)
            {
                var period = rank >= StyleRank.S ? 1.45 : 2.3;
                var sweep = (sinceLock % period) / 0.55;
                if (sweep is >= 0 and <= 1)
                {
                    var shine = Math.Sin(Math.PI * Clamp01(sweep));
                    using (context.PushGeometryClip(geometry))
                    using (context.PushTransform(Matrix.CreateRotation(-0.34)))
                    {
                        var bx = -250 + sweep * 500;
                        context.DrawRectangle(Brush(Colors.White, 0.46 * shine), null, new Rect(bx, -300, 26, 600));
                        context.DrawRectangle(Brush(pal.Light, 0.28 * shine), null, new Rect(bx + 32, -300, 10, 600));
                    }
                }
            }

            // A thin hot rim on the very top grades.
            if (!magical && rank >= StyleRank.SS)
            {
                using (context.PushTransform(Matrix.CreateTranslation(-2.5, -2.5)))
                {
                    context.DrawGeometry(null, new Pen(Brush(Colors.White, 0.38 * glow), 1.4), geometry);
                }
            }
        }
    }

    private static void DrawGlow(DrawingContext context, Geometry geometry, Color color, double thickness, double alpha)
    {
        if (alpha <= 0.001) return;
        var pen = new Pen(Brush(color, Clamp01(alpha)), thickness)
        {
            LineJoin = PenLineJoin.Round,
            LineCap = PenLineCap.Round
        };
        context.DrawGeometry(null, pen, geometry);
    }

    private IBrush BuildRankFill(StyleRank rank, double t, RankPalette pal)
    {
        if (IsMagical)
        {
            var sweep = 0.5 + 0.5 * Math.Sin(t * 2.4);
            if (rank == StyleRank.SSS)
            {
                return new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0.04, 0.16 + 0.12 * sweep, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(0.96, 0.84 - 0.12 * sweep, RelativeUnit.Relative),
                    GradientStops =
                    {
                        new GradientStop(Colors.White, 0),
                        new GradientStop(Rgb(0xFF8BE0), 0.20),
                        new GradientStop(Rgb(0xB48CFF), 0.42),
                        new GradientStop(Rgb(0x6FE3FF), 0.62),
                        new GradientStop(Rgb(0xFFE86B), 0.82),
                        new GradientStop(Colors.White, 1)
                    }
                };
            }

            return new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0.12, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0.88, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Colors.White, 0),
                    new GradientStop(pal.Light, 0.20),
                    new GradientStop(pal.Primary, 0.55),
                    new GradientStop(pal.Accent, 1)
                }
            };
        }

        if (rank == StyleRank.SSS)
        {
            var s = 0.5 + 0.5 * Math.Sin(t * 2.8);
            return new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0.02 + 0.1 * s, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0.96 - 0.12 * s, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF), 0),
                    new GradientStop(pal.Primary, 0.24 + 0.06 * s),
                    new GradientStop(pal.Accent, 0.54),
                    new GradientStop(pal.Dark, 0.78),
                    new GradientStop(pal.Primary, 1)
                }
            };
        }

        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.15, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.85, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(pal.Light, 0),
                new GradientStop(pal.Primary, 0.46),
                new GradientStop(pal.Dark, 1)
            }
        };
    }

    private void DrawTitles(DrawingContext context, ScorePresentation p, RankPalette palette, double t)
    {
        var start = _lockTime + TitleDelay;
        var q = Clamp01((t - start) / 0.24);
        if (q <= 0) return;
        var eased = EaseOutCubic(q);
        var slide = (1 - eased) * 12;

        using (context.PushOpacity(q))
        {
            // Record / streak banner squeezed above the rank.
            var hasRecord = p.IsNewRecord;
            var hasStreak = p.Streak >= 2;
            if (hasRecord || hasStreak)
            {
                var pulse = 0.78 + 0.22 * Math.Sin(t * 6.0);
                var texts = new List<(string Text, Color Color)>(3);
                if (IsMagical)
                {
                    if (hasRecord) texts.Add(("NEW RECORD!", Rgb(0xFF3D9A)));
                    if (hasRecord && hasStreak) texts.Add(("  ·  ", Rgb(0xB9A3CE)));
                    if (hasStreak) texts.Add(($"STYLE STREAK ×{p.Streak}", Rgb(0x7B4BFF)));
                }
                else
                {
                    if (hasRecord) texts.Add(("NEW RECORD!", Color.FromArgb(0xFF, 0xFF, 0xD2, 0x3F)));
                    if (hasRecord && hasStreak) texts.Add(("  ·  ", Colors.White));
                    if (hasStreak) texts.Add(($"STYLE STREAK ×{p.Streak}", Color.FromArgb(0xFF, 0xFF, 0x7A, 0x1A)));
                }

                var totalWidth = 0.0;
                foreach (var (text, _) in texts)
                {
                    totalWidth += Measure(text, Impact, 15.5);
                }

                const double by = 67;
                var pillX = MainCenterX - totalWidth / 2 - 14;
                if (IsMagical)
                {
                    context.DrawRectangle(Brush(Colors.White, 0.94),
                        new Pen(Brush(palette.Primary, 0.95), 1.5),
                        new Rect(pillX, 63, totalWidth + 28, 24), 12, 12);
                }
                else
                {
                    context.DrawRectangle(Brush(Color.FromArgb(0xD9, 0x0B, 0x0B, 0x0F), 0.92),
                        new Pen(Brush(palette.Primary, 0.78), 1.2),
                        new Rect(pillX, 63, totalWidth + 28, 24), 4, 4);
                }

                var bx = MainCenterX - totalWidth / 2;
                foreach (var (text, color) in texts)
                {
                    var ft = MakeText(text, Impact, 15.5, Brush(color, IsMagical ? 0.92 + 0.08 * pulse : 0.95 * pulse));
                    if (!IsMagical) context.DrawText(ft, new Point(bx + 1.2, by + 1.4));
                    bx += ft.Width;
                }

                // Second pass on top so the bright text reads over its own shadow.
                bx = MainCenterX - totalWidth / 2;
                foreach (var (text, color) in texts)
                {
                    var ft = MakeText(text, Impact, 15.5, Brush(color, IsMagical ? 0.92 + 0.08 * pulse : 0.95 * pulse));
                    context.DrawText(ft, new Point(bx, by - 0.8));
                    bx += ft.Width;
                }
            }

            // Chinese title, big and italic, with a soft shadow for contrast over the slash.
            var title = StyleRanks.TitleZh(p.Result.Rank);
            if (IsMagical)
            {
                // Sticker-style white outline around a pink -> violet gradient title.
                for (var ox = -1; ox <= 1; ox++)
                for (var oy = -1; oy <= 1; oy++)
                {
                    if (ox == 0 && oy == 0) continue;
                    DrawCentered(context, title, YaHeiBlack, 29, Brush(Colors.White, 0.96),
                        MainCenterX + ox * 1.7, 224 + slide + oy * 1.7);
                }
                DrawCentered(context, title, YaHeiBlack, 29, MagicalTitleBrush(t), MainCenterX, 224 + slide);
            }
            else
            {
                DrawCentered(context, title, YaHeiBlack, 29,
                    Brush(Colors.Black, 0.60), MainCenterX + 2.0, 226 + slide);
                DrawCentered(context, title, YaHeiBlack, 29,
                    Brush(Color.FromArgb(0xFF, 0xF9, 0xF6, 0xEF)), MainCenterX, 224 + slide);
            }

            // English DMC-style subtitle flanked by accent rules.
            var en = StyleRanks.TitleEn(p.Result.Rank);
            var enWidth = Measure(en, Impact, 16);
            var enY = 260 + slide * 0.6;
            if (IsMagical)
            {
                DrawCentered(context, en, Impact, 16, Brush(palette.Dark), MainCenterX, enY);
                var rulePen = new Pen(Brush(palette.Primary, 0.90), 2.0) { LineCap = PenLineCap.Round };
                var leftStart = MainCenterX - enWidth / 2 - 70;
                var rightEnd = MainCenterX + enWidth / 2 + 70;
                context.DrawLine(rulePen, new Point(leftStart, enY + 10), new Point(MainCenterX - enWidth / 2 - 16, enY + 10));
                context.DrawLine(rulePen, new Point(MainCenterX + enWidth / 2 + 16, enY + 10), new Point(rightEnd, enY + 10));
                DrawSparkle(context, new Point(leftStart - 8, enY + 10), 5.5, palette.Accent, 0.95, t * 0.9);
                DrawSparkle(context, new Point(rightEnd + 8, enY + 10), 5.5, palette.Accent, 0.95, -t * 0.8);
            }
            else
            {
                DrawCentered(context, en, Impact, 16, Brush(Colors.Black, 0.55), MainCenterX + 1.5, enY + 1.8);
                DrawCentered(context, en, Impact, 16, Brush(palette.Primary), MainCenterX, enY);
                var rulePen = new Pen(Brush(palette.Primary, 0.62), 2.0);
                context.DrawLine(rulePen, new Point(MainCenterX - enWidth / 2 - 74, enY + 10), new Point(MainCenterX - enWidth / 2 - 14, enY + 10));
                context.DrawLine(rulePen, new Point(MainCenterX + enWidth / 2 + 14, enY + 10), new Point(MainCenterX + enWidth / 2 + 74, enY + 10));
            }

            // Taunt line.
            var taunt = StyleRanks.PickTaunt(p.Result.Rank);
            if (IsMagical)
            {
                DrawCentered(context, taunt, YaHei, 12, Brush(Rgb(0x6B4C82), 0.96), MainCenterX, 284 + slide * 0.3);
            }
            else
            {
                DrawCentered(context, taunt, YaHei, 12, Brush(Colors.Black, 0.50), MainCenterX + 1.2, 285.5 + slide * 0.3);
                DrawCentered(context, taunt, YaHei, 12,
                    Brush(Color.FromArgb(0xFF, 0xCB, 0xD4, 0xE0), 0.96), MainCenterX, 284 + slide * 0.3);
            }
        }
    }

    private void DrawScore(DrawingContext context, ScorePresentation p, RankPalette palette, double t)
    {
        var start = _lockTime + ScoreDelay;
        var q = Clamp01((t - start) / 0.75);
        if (q <= 0) return;
        var eased = EaseOutCubic(q);
        var shownScore = q >= 1 ? p.Result.Score : (int)Math.Round(p.Result.Score * eased, MidpointRounding.AwayFromZero);
        var alpha = Clamp01(q * 2.5);

        using (context.PushOpacity(alpha))
        {
            if (IsMagical)
            {
                DrawText(context, "STYLE PTS", TechBold, 10, Brush(Rgb(0xE84A9A)), MeterX, 298);
                DrawText(context, shownScore.ToString(CultureInfo.InvariantCulture), Impact, 33, MagicalTitleBrush(t), MeterX, 310);
            }
            else
            {
                DrawText(context, "STYLE PTS", TechBold, 10, Brush(palette.Primary), MeterX, 298);
                DrawText(context, shownScore.ToString(CultureInfo.InvariantCulture), Impact, 33, Brush(Colors.Black, 0.6), MeterX + 2.4, 312.0);
                DrawText(context, shownScore.ToString(CultureInfo.InvariantCulture), Impact, 33, Brush(Color.FromArgb(0xFF, 0xFB, 0xF8, 0xF0)), MeterX, 310);
            }

            // Best score, right-aligned above the meter.
            var best = "BEST " + p.BestScore.ToString(CultureInfo.InvariantCulture);
            DrawRight(context, best, Tech, 10.5,
                IsMagical ? Brush(Rgb(0x9A7DB0), 0.95) : Brush(Color.FromArgb(0xFF, 0x99, 0xA4, 0xB3), 0.9),
                MeterX + MeterWidth, 315);
        }

        // Meter frame.
        if (IsMagical)
        {
            context.DrawRectangle(Brush(Colors.White, 0.82), new Pen(Brush(palette.Primary, 0.72), 1.3),
                new Rect(MeterX, MeterY, MeterWidth, MeterHeight), 6.5, 6.5);
        }
        else
        {
            context.DrawRectangle(Brush(Colors.White, 0.10), new Pen(Brush(Colors.White, 0.20), 1.0),
                new Rect(MeterX, MeterY, MeterWidth, MeterHeight), 6, 6);
        }

        var progress = Clamp01(shownScore / StyleRanks.MeterMax);
        var fillWidth = Math.Max(0, MeterWidth * progress);
        if (fillWidth > 0.5)
        {
            LinearGradientBrush fillBrush;
            if (IsMagical)
            {
                fillBrush = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                    GradientStops =
                    {
                        new GradientStop(Rgb(0xFF6FC7), 0),
                        new GradientStop(Rgb(0xA98BFF), 0.36),
                        new GradientStop(Rgb(0x5FD8FF), 0.68),
                        new GradientStop(Rgb(0xFFE06B), 1)
                    }
                };
            }
            else
            {
                fillBrush = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                    GradientStops =
                    {
                        new GradientStop(palette.Dark, 0),
                        new GradientStop(palette.Primary, 0.55),
                        new GradientStop(palette.Light, 1)
                    }
                };
            }
            context.DrawRectangle(fillBrush, null, new Rect(MeterX, MeterY, Math.Max(6, fillWidth), MeterHeight), 6, 6);
            if (p.Result.Rank >= StyleRank.S)
            {
                var glowAlpha = 0.16 + 0.08 * Math.Sin(t * 5.0);
                if (IsMagical)
                {
                    using (context.PushOpacity(1.0))
                    {
                        context.DrawRectangle(Brush(palette.Primary, glowAlpha * 0.8), null,
                            new Rect(MeterX - 3, MeterY - 3, Math.Max(10, fillWidth + 6), MeterHeight + 6), 9, 9);
                    }
                }
                else
                {
                    context.DrawRectangle(Brush(palette.Glow, glowAlpha), null,
                        new Rect(MeterX - 2, MeterY - 2, Math.Max(8, fillWidth + 4), MeterHeight + 4), 8, 8);
                }
            }
        }

        // Rank tick marks.
        foreach (var threshold in StyleRanks.Thresholds)
        {
            var x = MeterX + MeterWidth * Clamp01(threshold / StyleRanks.MeterMax);
            if (IsMagical)
            {
                context.DrawLine(new Pen(Brush(Rgb(0x6B4A8A), 0.36), 1.3), new Point(x, MeterY - 3), new Point(x, MeterY + MeterHeight + 2));
            }
            else
            {
                context.DrawLine(new Pen(Brush(Colors.Black, 0.55), 1.6), new Point(x, MeterY + 1), new Point(x, MeterY + MeterHeight - 1));
                context.DrawLine(new Pen(Brush(Colors.White, 0.40), 1.0), new Point(x, MeterY - 3), new Point(x, MeterY + MeterHeight + 2));
            }
        }
    }

    private void DrawBadges(DrawingContext context, ScorePresentation p, RankPalette palette, double t)
    {
        var q = Clamp01((t - (_lockTime + ScoreDelay + 0.22)) / 0.32);
        if (q <= 0) return;
        var eased = EaseOutCubic(q);
        var x = MeterX;
        const double y = 377;
        var shown = 0;
        using (context.PushOpacity(q))
        {
            foreach (var badge in p.Result.Badges)
            {
                if (shown >= 4) break;
                var width = Measure(badge, YaHeiBold, 11) + 20;
                if (x + width > MeterX + MeterWidth + 1) break;
                var dy = (1 - eased) * 6;
                if (IsMagical)
                {
                    context.DrawRectangle(Brush(Colors.White, 0.88), new Pen(Brush(palette.Primary, 0.92), 1.3),
                        new Rect(x, y + dy, width, 22), 11, 11);
                    DrawText(context, badge, YaHeiBold, 11, Brush(Rgb(0x5A3378), 0.98), x + 10, y + dy + 2.5);
                }
                else
                {
                    context.DrawRectangle(Brush(palette.Primary, 0.16), new Pen(Brush(palette.Primary, 0.68), 1.1),
                        new Rect(x, y + dy, width, 22), 4, 4);
                    DrawText(context, badge, YaHeiBold, 11, Brush(Color.FromArgb(0xFF, 0xF3, 0xF5, 0xF9), 0.96), x + 10, y + dy + 2.5);
                }
                x += width + 6;
                shown++;
            }
        }
    }

    private void DrawSparks(DrawingContext context, RankPalette palette, double burstAge)
    {
        if (burstAge <= 0) return;
        var magical = IsMagical;
        foreach (var spark in _sparks)
        {
            var age = burstAge - spark.Delay;
            if (age <= 0 || age >= spark.Life) continue;

            var drag = 2.6;
            var travel = spark.Speed * (1 - Math.Exp(-drag * age)) / drag;
            var dx = Math.Cos(spark.Angle);
            var dy = Math.Sin(spark.Angle);
            var x = RankCenter.X + dx * travel;
            var y = RankCenter.Y + dy * travel + 0.5 * 380 * age * age;

            var q = age / spark.Life;
            var alpha = Math.Pow(1 - q, 1.5) * spark.Brightness;
            if (alpha <= 0.01) continue;

            if (magical)
            {
                var center = new Point(x, y);
                switch (spark.Shape)
                {
                    case 1:
                        DrawSparkle(context, center, spark.Size * 1.35, spark.Color, Clamp01(alpha), age * 5.0);
                        break;
                    case 2:
                        DrawHeart(context, center, spark.Size * 0.95, spark.Color, Clamp01(alpha), Math.Sin(age * 7 + spark.Angle) * 0.35);
                        break;
                    default:
                        context.DrawEllipse(Brush(spark.Color, Clamp01(alpha)), null, center, spark.Size * 0.6, spark.Size * 0.6);
                        break;
                }
                continue;
            }

            var vx = dx * spark.Speed * Math.Exp(-drag * age);
            var vy = dy * spark.Speed * Math.Exp(-drag * age) + 380 * age;
            var tail = 0.022;
            context.DrawLine(
                new Pen(Brush(spark.Color, Clamp01(alpha * 0.75)), Math.Max(1.0, spark.Size * 0.55)) { LineCap = PenLineCap.Round },
                new Point(x, y),
                new Point(x - vx * tail, y - vy * tail));
            context.DrawEllipse(Brush(spark.Color, Clamp01(alpha)), null, new Point(x, y), spark.Size * 0.55, spark.Size * 0.55);
        }
    }

    private void DrawFlash(DrawingContext context, RankPalette palette, double burstAge)
    {
        if (burstAge < 0 || burstAge > 0.24) return;
        var q = burstAge / 0.24;
        if (IsMagical)
        {
            var magicalAlpha = (1 - q) * 0.24;
            context.DrawRectangle(Brush(Colors.White, magicalAlpha), null, MagicalPanelRect, MagicalCornerRadius, MagicalCornerRadius);
            return;
        }
        var alpha = (1 - q) * 0.30;
        using (context.PushGeometryClip(PanelGeometry))
        {
            context.DrawRectangle(Brush(palette.Light, alpha), null, new Rect(0, 0, DesignWidth, DesignHeight));
        }
    }

    // ---------------------------------------------------------------- helpers

    private static Geometry BuildCenteredGeometry(string text, double fontSize, Typeface face)
    {
        var ft = MakeText(text, face, fontSize, Brushes.White);
        var first = ft.BuildGeometry(new Point(0, 0));
        var bounds = first.Bounds;
        return ft.BuildGeometry(new Point(-(bounds.X + bounds.Width / 2), -(bounds.Y + bounds.Height / 2)));
    }

    private static FormattedText MakeText(string text, Typeface face, double size, IBrush brush) =>
        new(text, Culture, FlowDirection.LeftToRight, face, size, brush);

    private static double Measure(string text, Typeface face, double size) =>
        MakeText(text, face, size, Brushes.White).Width;

    private static void DrawText(DrawingContext context, string text, Typeface face, double size, IBrush brush, double x, double y) =>
        context.DrawText(MakeText(text, face, size, brush), new Point(x, y));

    private static void DrawCentered(DrawingContext context, string text, Typeface face, double size, IBrush brush, double centerX, double y)
    {
        var ft = MakeText(text, face, size, brush);
        context.DrawText(ft, new Point(centerX - ft.Width / 2, y));
    }

    private static void DrawRight(DrawingContext context, string text, Typeface face, double size, IBrush brush, double rightX, double y)
    {
        var ft = MakeText(text, face, size, brush);
        context.DrawText(ft, new Point(rightX - ft.Width, y));
    }

    private static Color Rgb(uint value) =>
        Color.FromArgb(0xFF, (byte)(value >> 16), (byte)(value >> 8), (byte)value);

    private static IBrush MagicalTitleBrush(double t)
    {
        var shift = 0.5 + 0.5 * Math.Sin(t * 1.8);
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Rgb(0xFF42A0), 0),
                new GradientStop(Rgb(0x9B5CFF), 0.42 + 0.10 * shift),
                new GradientStop(Rgb(0x3FC8FF), 1)
            }
        };
    }

    private static void DrawSparkle(DrawingContext context, Point center, double size, Color color, double alpha, double rotationRad)
    {
        if (alpha <= 0.001 || size <= 0.01) return;
        var matrix =
            Matrix.CreateScale(size, size) *
            Matrix.CreateRotation(rotationRad) *
            Matrix.CreateTranslation(center.X, center.Y);
        using (context.PushTransform(matrix))
        {
            context.DrawGeometry(Brush(color, Clamp01(alpha)), null, SparkleGeometry);
        }
    }

    private static void DrawMagicBadge(DrawingContext context, Point center, double size, double t)
    {
        var rect = new Rect(center.X - size / 2, center.Y - size * 0.48, size, size * 0.96);
        var radius = size * 0.32;

        using (context.PushTransform(Matrix.CreateTranslation(0, 1.6)))
        {
            context.DrawRectangle(Brush(Rgb(0x4B2466), 0.26), null, rect, radius, radius);
        }

        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Rgb(0xFF8FD0), 0),
                new GradientStop(Rgb(0xB58CFF), 0.55),
                new GradientStop(Rgb(0x74DDFF), 1)
            }
        };
        context.DrawRectangle(fill, new Pen(Brush(Colors.White, 0.96), 2.0), rect, radius, radius);

        DrawHeart(context, new Point(center.X, center.Y + size * 0.03), size * 0.54, Colors.White, 0.98, Math.Sin(t * 2.4) * 0.10);
        DrawSparkle(context, new Point(center.X + size * 0.30, center.Y - size * 0.34), size * 0.17, Rgb(0xFFE86B), 0.95, t * 1.2);
    }

    private static void DrawHeart(DrawingContext context, Point center, double size, Color color, double alpha, double angleRad)
    {
        if (alpha <= 0.001 || size <= 0.01) return;
        var brush = Brush(color, Clamp01(alpha));
        var matrix =
            Matrix.CreateTranslation(-center.X, -center.Y) *
            Matrix.CreateRotation(angleRad) *
            Matrix.CreateTranslation(center.X, center.Y);
        using (context.PushTransform(matrix))
        {
            var r = size * 0.30;
            context.DrawEllipse(brush, null, new Point(center.X - size * 0.30, center.Y - size * 0.16), r, r);
            context.DrawEllipse(brush, null, new Point(center.X + size * 0.30, center.Y - size * 0.16), r, r);
            context.DrawGeometry(brush, null, Polygon(
                (center.X - size * 0.56, center.Y - size * 0.04),
                (center.X + size * 0.56, center.Y - size * 0.04),
                (center.X, center.Y + size * 0.66)));
            context.DrawEllipse(Brush(Colors.White, Clamp01(alpha * 0.62)), null,
                new Point(center.X - size * 0.36, center.Y - size * 0.24), size * 0.10, size * 0.10);
        }
    }

    private static SolidColorBrush Brush(Color color, double alpha = 1.0) =>
        new(color, Clamp01(alpha));

    private static double Clamp01(double value) => value < 0 ? 0 : value > 1 ? 1 : value;

    private static double EaseOutCubic(double x)
    {
        var inv = 1 - Clamp01(x);
        return 1 - inv * inv * inv;
    }

    private static double EaseInCubic(double x)
    {
        var v = Clamp01(x);
        return v * v * v;
    }

    private static double EaseOutBack(double x)
    {
        const double c1 = 1.70158;
        const double c3 = c1 + 1;
        var v = Clamp01(x) - 1;
        return 1 + c3 * v * v * v + c1 * v * v;
    }

    private static Geometry Polygon(params (double X, double Y)[] points)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(points[0].X, points[0].Y), true);
            for (var i = 1; i < points.Length; i++)
            {
                ctx.LineTo(new Point(points[i].X, points[i].Y));
            }
            ctx.EndFigure(true);
        }
        return geometry;
    }

    private static Geometry Wedge(Point center, double angle, double r0, double r1, double halfAngle)
    {
        var c0 = Math.Cos(angle);
        var s0 = Math.Sin(angle);
        var a1 = angle - halfAngle;
        var a2 = angle + halfAngle;
        return Polygon(
            (center.X + c0 * r0, center.Y + s0 * r0),
            (center.X + Math.Cos(a1) * r1, center.Y + Math.Sin(a1) * r1),
            (center.X + Math.Cos(a2) * r1, center.Y + Math.Sin(a2) * r1));
    }

    private readonly record struct Spark(
        double Angle, double Speed, double Size, double Life, double Delay, Color Color, double Brightness, int Shape);

    private readonly record struct Ember(
        double X, double Y, double Rise, double Period, double Offset, double Wobble, double Size, double WobbleSpeed, Color Color);
}

internal sealed class RankPalette
{
    public required Color Primary { get; init; }
    public required Color Light { get; init; }
    public required Color Dark { get; init; }
    public required Color Glow { get; init; }
    public required Color Accent { get; init; }
    public required Color Outline { get; init; }

    public static RankPalette For(StyleRank rank, RevealStyle style)
    {
        if (style == RevealStyle.Magical)
        {
            return rank switch
            {
                StyleRank.D => MagicalD,
                StyleRank.C => MagicalC,
                StyleRank.B => MagicalB,
                StyleRank.A => MagicalA,
                StyleRank.S => MagicalS,
                StyleRank.SS => MagicalSs,
                _ => MagicalSss
            };
        }

        return rank switch
        {
            StyleRank.D => PaletteD,
            StyleRank.C => PaletteC,
            StyleRank.B => PaletteB,
            StyleRank.A => PaletteA,
            StyleRank.S => PaletteS,
            StyleRank.SS => PaletteSs,
            _ => PaletteSss
        };
    }

    private static readonly RankPalette MagicalD = new()
    {
        Primary = Rgb(0xA7A3B8), Light = Rgb(0xF3F1F8), Dark = Rgb(0x5E5873), Glow = Rgb(0xC9C4E0),
        Accent = Rgb(0x8F8AA8), Outline = Rgb(0xFFFFFF)
    };

    private static readonly RankPalette MagicalC = new()
    {
        Primary = Rgb(0x5BB8FF), Light = Rgb(0xE8F6FF), Dark = Rgb(0x2A6FB8), Glow = Rgb(0x8FD4FF),
        Accent = Rgb(0x7A8CFF), Outline = Rgb(0xFFFFFF)
    };

    private static readonly RankPalette MagicalB = new()
    {
        Primary = Rgb(0x45D6A0), Light = Rgb(0xE9FFF4), Dark = Rgb(0x1A8A64), Glow = Rgb(0x8FF5C8),
        Accent = Rgb(0x50C8FF), Outline = Rgb(0xFFFFFF)
    };

    private static readonly RankPalette MagicalA = new()
    {
        Primary = Rgb(0xFFC94A), Light = Rgb(0xFFF7D9), Dark = Rgb(0xB06B00), Glow = Rgb(0xFFE58A),
        Accent = Rgb(0xFF9F5A), Outline = Rgb(0xFFFFFF)
    };

    private static readonly RankPalette MagicalS = new()
    {
        Primary = Rgb(0xFF8A5C), Light = Rgb(0xFFE9DF), Dark = Rgb(0xC43E1C), Glow = Rgb(0xFFB08F),
        Accent = Rgb(0xFF5FA2), Outline = Rgb(0xFFFFFF)
    };

    private static readonly RankPalette MagicalSs = new()
    {
        Primary = Rgb(0xFF5FA2), Light = Rgb(0xFFE6F2), Dark = Rgb(0xB4186A), Glow = Rgb(0xFF9BC8),
        Accent = Rgb(0xB57BFF), Outline = Rgb(0xFFFFFF)
    };

    private static readonly RankPalette MagicalSss = new()
    {
        Primary = Rgb(0xFF6FD8), Light = Rgb(0xFFFFFF), Dark = Rgb(0x8B2BFF), Glow = Rgb(0xFFD1F4),
        Accent = Rgb(0x5CE1FF), Outline = Rgb(0xFFFFFF)
    };

    private static Color Rgb(uint value) =>
        Color.FromArgb(0xFF, (byte)(value >> 16), (byte)(value >> 8), (byte)value);

    private static readonly RankPalette PaletteD = new()
    {
        Primary = Rgb(0x8D99A8), Light = Rgb(0xE6EDF5), Dark = Rgb(0x434C58), Glow = Rgb(0xA9B6C6),
        Accent = Rgb(0x66717F), Outline = Rgb(0xEAF1F8)
    };

    private static readonly RankPalette PaletteC = new()
    {
        Primary = Rgb(0x4E9BE8), Light = Rgb(0xD4EBFF), Dark = Rgb(0x123E73), Glow = Rgb(0x5DB7FF),
        Accent = Rgb(0x2C6DB5), Outline = Rgb(0xE3F3FF)
    };

    private static readonly RankPalette PaletteB = new()
    {
        Primary = Rgb(0x3ED06A), Light = Rgb(0xD9FFE3), Dark = Rgb(0x0F5A29), Glow = Rgb(0x5CFF8B),
        Accent = Rgb(0x27A84D), Outline = Rgb(0xE8FFEE)
    };

    private static readonly RankPalette PaletteA = new()
    {
        Primary = Rgb(0xFFC22E), Light = Rgb(0xFFF5C4), Dark = Rgb(0x7A4B00), Glow = Rgb(0xFFD45C),
        Accent = Rgb(0xFF9A1F), Outline = Rgb(0xFFF6D2)
    };

    private static readonly RankPalette PaletteS = new()
    {
        Primary = Rgb(0xFF7A1A), Light = Rgb(0xFFE2A8), Dark = Rgb(0x8A2200), Glow = Rgb(0xFF9A3D),
        Accent = Rgb(0xFF3D1F), Outline = Rgb(0xFFF0D6)
    };

    private static readonly RankPalette PaletteSs = new()
    {
        Primary = Rgb(0xFF3B3B), Light = Rgb(0xFFD9C9), Dark = Rgb(0x7A0014), Glow = Rgb(0xFF5A5A),
        Accent = Rgb(0xFF7A1A), Outline = Rgb(0xFFF0E6)
    };

    private static readonly RankPalette PaletteSss = new()
    {
        Primary = Rgb(0xFFD23F), Light = Rgb(0xFFFFFF), Dark = Rgb(0xC0112B), Glow = Rgb(0xFFE24A),
        Accent = Rgb(0xFF3347), Outline = Rgb(0xFFF8D9)
    };
}

internal static class ColorExtensions
{
    public static Color WithAlpha(this Color color, byte alpha) =>
        Color.FromArgb(alpha, color.R, color.G, color.B);
}