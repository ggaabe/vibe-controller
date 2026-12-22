using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Vibe;

// Same 1000 × 660 viewBox and control centers as ControllerArtworkView.swift.
sealed class PadOverlay : Control
{
    static readonly IBrush Blue = Brush.Parse("#65B2FF");
    static readonly IBrush Fill = Brush.Parse("#804786FC");
    static readonly Pen Ring = new(Blue, 4);
    Sample sample;
    Pad active, hover;
    public Dictionary<Pad, Rect> Regions { get; private set; } = [];

    public void SetLayout(bool ps)
    {
        static Rect Area(int x, int y, int w = 54, int h = 54) => new(x - w / 2, y - h / 2, w, h);
        int x = ps ? 737 : 743, y = ps ? 280 : 285, dx = ps ? 263 : 390, dy = ps ? 280 : 417;
        Regions = new()
        {
            [Pad.LT] = Area(288, 118, 116, 48), [Pad.RT] = Area(712, 118, 116, 48),
            [Pad.LB] = Area(288, 171, 158, 46), [Pad.RB] = Area(712, 171, 158, 46),
            [Pad.L3] = Area(ps ? 380 : 283, ps ? 420 : 292, 132, 132),
            [Pad.R3] = Area(ps ? 620 : 600, 420, 132, 132),
            [Pad.Home] = Area(500, ps ? 356 : 230),
            [Pad.View] = Area(ps ? 351 : 446, ps ? 232 : 296, 48, 48),
            [Pad.Menu] = Area(ps ? 649 : 554, ps ? 232 : 296, 48, 48),
            [Pad.Y] = Area(x, y - 58), [Pad.A] = Area(x, y + 58),
            [Pad.X] = Area(x - 58, y), [Pad.B] = Area(x + 58, y),
            [Pad.Up] = Area(dx, dy - 36, 36, 42), [Pad.Down] = Area(dx, dy + 36, 36, 42),
            [Pad.Left] = Area(dx - 36, dy, 36, 32), [Pad.Right] = Area(dx + 36, dy, 36, 32),
            [ps ? Pad.Touchpad : Pad.Share] = ps ? Area(500, 241, 230, 104) : Area(500, 333, 56, 48)
        };
        InvalidateVisual();
    }

    double Scale => Math.Min(Bounds.Width / 1000, Bounds.Height / 660);
    Point Origin => new((Bounds.Width - 1000 * Scale) / 2, (Bounds.Height - 660 * Scale) / 2);

    public Pad Hit(Point point)
    {
        foreach (var (key, region) in Regions)
            if (region.Contains((point - Origin) / Scale)) return key;
        return Pad.None;
    }

    public void Update(Sample state, Pad lit, Pad focus)
    {
        if (sample == state && active == lit && hover == focus) return;
        (sample, active, hover) = (state, lit, focus);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        using var transform = context.PushTransform(Matrix.CreateScale(Scale, Scale) *
                                                  Matrix.CreateTranslation(Origin.X, Origin.Y));
        foreach (var (key, rect) in Regions)
        {
            bool pressed = (key & active) != 0;
            if (key is Pad.L3 or Pad.R3)
            {
                var stick = key == Pad.L3 ? sample.Left : sample.Right;
                if (stick.Length() > .08f)
                {
                    var position = rect.Center + new Vector(stick.X * 26, stick.Y * 26);
                    context.DrawEllipse(Fill, Ring, position, 47, 47);
                    context.DrawEllipse(Blue, null, position, 7, 7);
                }
            }
            float pressure = key switch { Pad.LT => sample.LT, Pad.RT => sample.RT, _ => 0 };
            if (pressure > .03f)
                context.DrawRectangle(Blue, null, new Rect(rect.Left, rect.Bottom - 8, rect.Width * pressure, 8), 4, 4);
            if (!pressed && key != hover) continue;
            double radius = rect.Width == rect.Height ? rect.Width / 2 : 12;
            context.DrawRectangle(pressed ? Fill : null, Ring, rect, radius, radius);
        }
    }
}
