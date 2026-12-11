using System;
using System.Drawing;
using System.Drawing.Drawing2D;

internal sealed class SnowmanScene
{
    public static readonly Size CanvasSize = new Size(610, 280);
    private const int BuildEnd = 2550;
    private const int WalkStart = 4250;
    private const float WalkSpeed = 174;
    private readonly Rectangle source;
    private readonly Rectangle destination;
    private readonly PointF[] route;
    private readonly float[] distances;
    private readonly int direction;

    public SnowmanScene(Rectangle[] monitors, int startIndex, bool faceRight)
    {
        source = monitors[startIndex];
        destination = source;
        float best = float.MaxValue;
        for (int index = 0; index < monitors.Length; index++)
        {
            Rectangle candidate = monitors[index];
            if (index == startIndex)
                continue;
            int horizontalGap = Math.Max(0, Math.Max(source.Left - candidate.Right, candidate.Left - source.Right));
            int verticalGap = Math.Max(0, Math.Max(source.Top - candidate.Bottom, candidate.Top - source.Bottom));
            float score = horizontalGap + verticalGap + 0.01f * Distance(Center(source), Center(candidate));
            if (score >= best)
                continue;
            best = score;
            destination = candidate;
        }

        PointF from = Center(source);
        PointF to = Center(destination);
        bool single = source == destination;
        bool vertical = !single && Math.Abs(to.Y - from.Y) / (source.Height + destination.Height) >
            Math.Abs(to.X - from.X) / (source.Width + destination.Width);
        direction = single || to.X == from.X ? (faceRight ? 1 : -1) : Math.Sign(to.X - from.X);
        if (single)
        {
            float start = from.X - direction * Math.Min(240, source.Width * 0.22f);
            route = new[] { new PointF(start, source.Bottom - 19), new PointF(2 * from.X - start, source.Bottom - 19) };
        }
        else if (vertical)
        {
            PointF exit = new PointF(from.X, to.Y > from.Y ? source.Bottom : source.Top);
            PointF entry = new PointF(to.X, to.Y > from.Y ? destination.Top : destination.Bottom);
            route = new[] { new PointF(from.X - direction * Math.Min(245, source.Width * 0.22f), source.Bottom - 19),
                exit, entry, new PointF(to.X + direction * Math.Min(245, destination.Width * 0.22f), destination.Bottom - 19) };
        }
        else
        {
            float exit = direction > 0 ? source.Right : source.Left;
            float entry = direction > 0 ? destination.Left : destination.Right;
            route = new[] { new PointF(exit - direction * Math.Min(310, source.Width * 0.38f), source.Bottom - 19),
                new PointF(exit, source.Bottom - 19), new PointF(entry, destination.Bottom - 19),
                new PointF(entry + direction * Math.Min(300, destination.Width * 0.37f), destination.Bottom - 19) };
        }

        distances = new float[route.Length];
        for (int index = 1; index < route.Length; index++)
            distances[index] = distances[index - 1] + Distance(route[index - 1], route[index]);
    }

    private float RouteLength { get { return distances[distances.Length - 1]; } }
    private double WalkEnd { get { return WalkStart + 1000 * RouteLength / WalkSpeed; } }
    public double Duration { get { return WalkEnd + 950; } }
    public Point SnowSource { get { return Point.Round(route[0]); } }

    public bool CollectsSnow(double elapsed)
    {
        return elapsed >= 250 && elapsed < BuildEnd;
    }

    private float Travel(double elapsed)
    {
        return Math.Min(RouteLength, Math.Max(0, (float)(elapsed - WalkStart) * WalkSpeed / 1000));
    }

    public PointF Position(double elapsed)
    {
        return PointOnRoute(Travel(elapsed));
    }

    public Point CanvasOrigin(double elapsed)
    {
        PointF feet = Position(elapsed);
        return new Point((int)Math.Floor(feet.X) - CanvasSize.Width / 2, (int)Math.Floor(feet.Y) - 210);
    }

    private PointF PointOnRoute(float distance)
    {
        for (int index = 1; index < route.Length; index++)
        {
            if (distances[index] >= distance && distances[index] > distances[index - 1])
            {
                float t = (distance - distances[index - 1]) / (distances[index] - distances[index - 1]);
                PointF from = route[index - 1];
                PointF to = route[index];
                return new PointF(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t);
            }
        }
        return route[route.Length - 1];
    }

    public void Draw(Graphics graphics, Point origin, double elapsed)
    {
        using (var visible = new Region(source))
        {
            visible.Union(destination);
            visible.Translate(-origin.X, -origin.Y);
            graphics.SetClip(visible, CombineMode.Replace);
        }
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TranslateTransform(-origin.X, -origin.Y);
        float travel = Travel(elapsed);
        if (elapsed >= WalkStart)
            DrawFootprints(graphics, travel, elapsed);

        PointF feet = PointOnRoute(travel);
        GraphicsState transform = graphics.Save();
        graphics.TranslateTransform(feet.X, feet.Y);
        graphics.ScaleTransform(direction, 1);
        if (elapsed < BuildEnd)
            DrawSnowSwirl(graphics, elapsed);
        if (elapsed < WalkStart + 320)
            DrawElf(graphics, elapsed);

        float phase = travel / 27;
        float pace = Smooth(elapsed, WalkStart, WalkStart + 260) * (1 - Smooth(elapsed, WalkEnd - 210, WalkEnd));
        float bounce = Math.Abs((float)Math.Sin(phase)) * 11 * pace;
        using (var shadow = new SolidBrush(Color.FromArgb((int)(62 * (1 - Smooth(elapsed, WalkEnd, Duration))), 100, 165, 200)))
            graphics.FillEllipse(shadow, -43, -4, 86, 12);
        graphics.TranslateTransform(0, -bounce);
        graphics.RotateTransform(6 * (float)Math.Sin(phase) * pace);
        DrawSnowman(graphics, elapsed, phase, pace, 1 - Smooth(elapsed, WalkEnd, Duration));
        graphics.Restore(transform);
    }

    private void DrawFootprints(Graphics graphics, float travel, double elapsed)
    {
        const int step = 27;
        int last = (int)(travel / step);
        for (int index = Math.Max(1, last - 7); index <= last; index++)
        {
            PointF print = PointOnRoute(index * step);
            Rectangle floor = source.Contains(Point.Round(print)) ? source : destination;
            if (print.Y < floor.Bottom - 30)
                continue;
            float fade = 1 - Smooth(elapsed, WalkEnd, Duration);
            int alpha = (int)(fade * (140 - (last - index) * 14));
            using (var rim = new SolidBrush(Color.FromArgb(alpha, 225, 247, 255)))
            using (var indent = new SolidBrush(Color.FromArgb(alpha, 125, 172, 203)))
            {
                float y = print.Y + 2 + (index % 2) * 7;
                graphics.FillEllipse(rim, print.X - 10, y, 20, 7);
                graphics.FillEllipse(indent, print.X - 7, y + 1, 14, 4);
            }
        }
    }

    private static void DrawSnowSwirl(Graphics graphics, double elapsed)
    {
        using (var snow = new SolidBrush(Color.FromArgb(220, 233, 250, 255)))
        {
            for (int index = 0; index < 38; index++)
            {
                double start = 220 + (index % 12) * 125;
                float takeoff = Smooth(elapsed, start, start + 820);
                if (elapsed < start || takeoff >= 1)
                    continue;
                double angle = index * 2.4 + elapsed / 180;
                float radius = (105 + index % 7 * 6) * (1 - takeoff);
                float x = (float)Math.Sin(angle) * radius;
                float y = -4 - takeoff * (40 + 32 * (index % 3)) + (float)Math.Cos(angle) * radius * 0.19f;
                int size = 2 + index % 4;
                graphics.FillEllipse(snow, x, y, size, size);
            }
        }
    }

    private static void DrawElf(Graphics graphics, double elapsed)
    {
        if (elapsed < 1450)
            return;
        float arrive = Smooth(elapsed, 1450, 2820);
        float leave = Smooth(elapsed, 3620, WalkStart + 320);
        float hand = Smooth(elapsed, 2700, 3180) * (1 - Smooth(elapsed, 3260, 3530));
        GraphicsState state = graphics.Save();
        graphics.TranslateTransform(-175 + 105 * arrive - 130 * leave, 3);
        if (elapsed > 3620)
            graphics.ScaleTransform(-1, 1);
        graphics.TranslateTransform(-42, -94);
        float motion = elapsed < 2820 || elapsed > 3620 ? 1 : 0;
        GrinchSprites.DrawElf(graphics, 2, (float)elapsed / 370, motion, hand, 0, 0);
        graphics.Restore(state);
    }

    private static void DrawSnowman(Graphics graphics, double elapsed, float phase, float pace, float opacity)
    {
        DrawSnowball(graphics, -40, -72, 80, 72, Smooth(elapsed, 350, 1100), opacity);
        DrawSnowball(graphics, -33, -114, 66, 62, Smooth(elapsed, 940, 1700), opacity);
        DrawSnowball(graphics, -27, -155, 54, 54, Smooth(elapsed, 1520, BuildEnd), opacity);
        float details = opacity * Smooth(elapsed, 2240, 2820);
        if (details <= 0)
            return;

        float arm = (float)Math.Sin(phase) * pace * 12;
        using (var twig = new Pen(Faded(Color.FromArgb(119, 76, 56), details), 4) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        using (var coal = new SolidBrush(Faded(Color.FromArgb(34, 45, 59), details)))
        using (var carrot = new SolidBrush(Faded(Color.FromArgb(252, 140, 60), details)))
        using (var scarf = new SolidBrush(Faded(Color.FromArgb(186, 32, 57), details)))
        using (var scarfLight = new Pen(Faded(Color.FromArgb(250, 106, 113), details), 3))
        {
            graphics.DrawLines(twig, new[] { new PointF(-28, -94), new PointF(-51, -103 + arm), new PointF(-60, -117 + arm) });
            graphics.DrawLine(twig, -49, -104 + arm, -53, -119 + arm);
            graphics.DrawLines(twig, new[] { new PointF(28, -94), new PointF(51, -105 - arm), new PointF(59, -118 - arm) });
            graphics.DrawLine(twig, 48, -103 - arm, 63, -105 - arm);
            graphics.FillEllipse(scarf, -28, -111, 54, 13);
            graphics.FillPolygon(scarf, new[] { new PointF(-17, -104), new PointF(-7, -100), new PointF(-13, -76), new PointF(-23, -80) });
            graphics.DrawLine(scarfLight, -24, -106, 19, -104);
            graphics.FillEllipse(coal, 0, -140, 5, 6);
            graphics.FillEllipse(coal, 15, -140, 5, 6);
            graphics.FillPolygon(carrot, new[] { new PointF(9, -133), new PointF(34, -128), new PointF(10, -125) });
            for (int index = 0; index < 5; index++)
                graphics.FillEllipse(coal, -3 + index * 4, -121 + (index == 0 || index == 4 ? -2 : 0), 3, 3);
            for (int index = 0; index < 3; index++)
                graphics.FillEllipse(coal, 5, -90 + 17 * index, 6, 7);
        }
        DrawHat(graphics, elapsed, opacity);
    }

    private static void DrawSnowball(Graphics graphics, float x, float y, float width, float height, float growth, float opacity)
    {
        if (growth < 0.015f || opacity <= 0)
            return;
        var ball = new RectangleF(x * growth, y + height * (1 - growth), width * growth, height * growth);
        using (var fill = new LinearGradientBrush(ball, Faded(Color.White, opacity), Faded(Color.FromArgb(148, 198, 228), opacity), 62))
        using (var rim = new Pen(Faded(Color.FromArgb(92, 145, 177), opacity), 1.4f))
        {
            graphics.FillEllipse(fill, ball);
            graphics.DrawEllipse(rim, ball.X, ball.Y, ball.Width, ball.Height);
        }
    }

    private static void DrawHat(Graphics graphics, double elapsed, float opacity)
    {
        if (elapsed < 2750)
            return;
        float drop = Smooth(elapsed, 2750, 3310);
        GraphicsState state = graphics.Save();
        graphics.TranslateTransform(-49 * (1 - drop), -145 - (float)Math.Sin(drop * Math.PI) * 36 + 38 * (1 - drop));
        graphics.RotateTransform(-24 * (1 - drop));
        using (var dark = new SolidBrush(Faded(Color.FromArgb(32, 44, 69), opacity)))
        using (var ribbon = new SolidBrush(Faded(Color.FromArgb(202, 57, 82), opacity)))
        {
            graphics.FillPolygon(dark, new[] { new PointF(-19, 0), new PointF(-22, -34), new PointF(18, -34), new PointF(19, 0) });
            graphics.FillRectangle(ribbon, -19, -10, 37, 8);
            graphics.FillEllipse(dark, -33, -4, 65, 9);
        }
        graphics.Restore(state);
    }

    private static Color Faded(Color color, float opacity)
    {
        return Color.FromArgb((int)(color.A * opacity), color);
    }

    private static float Smooth(double value, double start, double end)
    {
        float t = (float)Math.Max(0, Math.Min(1, (value - start) / (end - start)));
        return t * t * (3 - 2 * t);
    }

    private static PointF Center(Rectangle monitor)
    {
        return new PointF(monitor.Left + monitor.Width / 2f, monitor.Top + monitor.Height / 2f);
    }

    private static float Distance(PointF a, PointF b)
    {
        return (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    }
}
