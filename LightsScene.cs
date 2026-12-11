using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

internal sealed class LightsScene
{
    private const int Entrance = 350;
    private const int Pause = 1580;
    private const int Ending = 560;
    private const float PixelsPerMillisecond = 0.42f;
    private readonly Leg[] legs;
    private readonly float distance;
    private readonly double crossing;

    private struct Leg
    {
        public Rectangle Bounds;
        public int StartX, EndX;
        public float Offset;
    }

    public LightsScene(Rectangle[] monitors)
    {
        if (monitors.Length == 0)
            throw new ArgumentException("At least one display is required.", "monitors");
        var remaining = new List<Rectangle>(monitors);
        remaining.Sort((a, b) => a.Left != b.Left ? a.Left.CompareTo(b.Left) : a.Top.CompareTo(b.Top));
        legs = new Leg[monitors.Length];
        var current = new Point(remaining[0].Left, remaining[0].Top);
        float offset = 0;
        for (int index = 0; index < legs.Length; index++)
        {
            int next = 0;
            bool reverse = false;
            if (index > 0)
            {
                float best = float.MaxValue;
                for (int candidate = 0; candidate < remaining.Count; candidate++)
                {
                    Rectangle bounds = remaining[candidate];
                    float left = Gap(current, bounds.Left, bounds.Top);
                    float right = Gap(current, bounds.Right, bounds.Top);
                    if (Math.Min(left, right) >= best)
                        continue;
                    best = Math.Min(left, right);
                    next = candidate;
                    reverse = right < left;
                }
            }

            Rectangle monitor = remaining[next];
            remaining.RemoveAt(next);
            int start = reverse ? monitor.Right : monitor.Left;
            int end = reverse ? monitor.Left : monitor.Right;
            offset += Gap(current, start, monitor.Top);
            legs[index] = new Leg { Bounds = monitor, StartX = start, EndX = end, Offset = offset };
            offset += monitor.Width;
            current = new Point(end, monitor.Top);
        }
        distance = offset;
        crossing = distance / PixelsPerMillisecond;
    }

    public double ReturnStart { get { return Entrance + crossing + Pause; } }
    public double Duration { get { return ReturnStart + crossing + Ending; } }

    public float BulbDistance(Rectangle monitor, int localX)
    {
        foreach (Leg leg in legs)
        {
            if (leg.Bounds == monitor)
                return leg.Offset + Math.Abs((monitor.Left + localX) - leg.StartX);
        }
        throw new ArgumentException("Display is outside the scene route.", "monitor");
    }

    public int BulbDrop(float along, double elapsed, int bulbIndex, int floor)
    {
        double fall = elapsed - Entrance - along / PixelsPerMillisecond;
        if (fall < 0)
            return 0;
        double restore = elapsed - ReturnStart - (distance - along) / PixelsPerMillisecond - 175;
        if (restore >= 0)
        {
            double lift = Math.Min(1, restore / 380);
            return (int)Math.Round(floor * (1 - lift * lift * (3 - 2 * lift)));
        }

        // Use normalized fall time so even a tall portrait display reaches its floor before the return.
        double landing = 790 + (bulbIndex % 5) * 48;
        double progress = Math.Min(1, fall / landing);
        if (progress < 1)
            return (int)Math.Round(floor * progress * progress);
        double bounce = (fall - landing) / 235;
        return bounce >= 1 ? floor : Math.Max(0, floor - (int)Math.Round(Math.Sin(Math.PI * bounce) * (1 - bounce) * 34));
    }

    public Point ActorLocation(double elapsed)
    {
        bool reindeer;
        float sign;
        PointF point = ActorPosition(elapsed, out reindeer, out sign);
        return new Point((int)Math.Floor(point.X) - 240, (int)Math.Floor(point.Y) - 22);
    }

    private PointF ActorPosition(double elapsed, out bool reindeer, out float sign)
    {
        reindeer = elapsed >= ReturnStart - 260;
        double travelTime = reindeer ? elapsed - ReturnStart : elapsed - Entrance;
        float travelled = (float)Math.Max(0, Math.Min(distance, travelTime * PixelsPerMillisecond));
        float along = reindeer ? distance - travelled : travelled;
        int direction;
        PointF point = Position(along, out direction);
        sign = reindeer ? -direction : direction;
        float edge = (float)(travelTime < 0 ? travelTime * 0.24 : Math.Max(0, travelTime - crossing) * 0.34);
        return new PointF(point.X + sign * edge, point.Y);
    }

    public void Draw(Graphics graphics, Point origin, double elapsed, Bitmap[] bulbs)
    {
        bool reindeer;
        float sign;
        PointF point = ActorPosition(elapsed, out reindeer, out sign);
        if (!reindeer && elapsed > Entrance + crossing + 420)
            return;

        using (var visible = new Region())
        {
            visible.MakeEmpty();
            foreach (Leg leg in legs)
            {
                Rectangle screen = leg.Bounds;
                screen.Offset(-origin.X, -origin.Y);
                visible.Union(screen);
            }
            graphics.SetClip(visible, CombineMode.Intersect);
        }
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (reindeer)
            DrawReindeer(graphics, bulbs, elapsed, point.X - origin.X, point.Y - origin.Y, sign);
        else
            DrawSwing(graphics, bulbs, elapsed, point.X - origin.X, point.Y - origin.Y, sign);
    }

    // Use physical screen coordinates to cross directly between adjacent edges and bridge staggered displays.
    internal PointF Position(float along, out int direction)
    {
        for (int index = 0; index < legs.Length; index++)
        {
            Leg leg = legs[index];
            direction = Math.Sign(leg.EndX - leg.StartX);
            if (along < leg.Offset && index > 0)
            {
                Leg previous = legs[index - 1];
                float previousEnd = previous.Offset + previous.Bounds.Width;
                float progress = (along - previousEnd) / (leg.Offset - previousEnd);
                int horizontal = Math.Sign(leg.StartX - previous.EndX);
                if (horizontal != 0)
                    direction = horizontal;
                return new PointF(previous.EndX + (leg.StartX - previous.EndX) * progress,
                    previous.Bounds.Top + (leg.Bounds.Top - previous.Bounds.Top) * progress);
            }
            if (along <= leg.Offset + leg.Bounds.Width || index == legs.Length - 1)
                return new PointF(leg.StartX + direction * Math.Max(0, Math.Min(leg.Bounds.Width, along - leg.Offset)), leg.Bounds.Top);
        }
        throw new InvalidOperationException("The scene route has no display.");
    }

    private static float Gap(Point from, int x, int y)
    {
        double dx = (double)x - from.X;
        double dy = (double)y - from.Y;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    private static void DrawSwing(Graphics graphics, Bitmap[] bulbs, double time, float x, float y, float sign)
    {
        double phase = time / 315;
        float swing = (float)Math.Sin(phase);
        GraphicsState state = graphics.Save();
        graphics.TranslateTransform(x, y + 5);
        graphics.ScaleTransform(sign, 1);
        graphics.RotateTransform(21 * swing - 6);
        using (var cable = new Pen(Color.FromArgb(255, 103, 155, 73), 2.8f))
            graphics.DrawBezier(cable, 0, 0, 12, 39, -5, 90, 2, 128);
        DrawBulb(graphics, bulbs[5], 3, 69, 0.45f);
        var pose = GrinchSprites.Hanging(phase);
        graphics.TranslateTransform(-60, 108);
        graphics.ScaleTransform(0.91f, 0.91f);
        graphics.TranslateTransform(-24, -8);
        GrinchSprites.DrawGrinch(graphics, pose, 4 * swing, true);
        graphics.Restore(state);
    }

    private static void DrawReindeer(Graphics graphics, Bitmap[] bulbs, double time, float x, float y, float sign)
    {
        double phase = time / 185;
        float bounce = (float)Math.Sin(phase) * 6;
        GraphicsState state = graphics.Save();
        graphics.TranslateTransform(x, y + 102 + bounce);
        graphics.ScaleTransform(sign, 1);
        graphics.ScaleTransform(1.23f, 1.23f);
        float height = (102 + bounce) / 1.23f;
        PointF mouth = GrinchSprites.ReindeerMouth(phase);
        var dip = new PointF(mouth.X + 22, 60);
        var trailing = new PointF(-105, 65);
        var tip = new PointF(-148, -height);
        using (var cable = new Pen(Color.FromArgb(255, 112, 155, 73), 2.4f))
            graphics.DrawBezier(cable, mouth, dip, trailing, tip);
        for (int index = 1; index <= 5; index++)
        {
            float t = index / 6f, u = 1 - t;
            float bx = mouth.X * u * u * u + 3 * dip.X * u * u * t + 3 * trailing.X * u * t * t + tip.X * t * t * t;
            float by = mouth.Y * u * u * u + 3 * dip.Y * u * u * t + 3 * trailing.Y * u * t * t + tip.Y * t * t * t;
            DrawBulb(graphics, bulbs[(index * 3) % bulbs.Length], bx, by, 0.45f);
        }
        GrinchSprites.DrawReindeer(graphics, phase);
        graphics.Restore(state);
    }

    private static void DrawBulb(Graphics graphics, Bitmap image, float x, float y, float scale)
    {
        float width = image.Width * scale;
        graphics.DrawImage(image, x - width / 2, y, width, image.Height * scale);
    }
}
