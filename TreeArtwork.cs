using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;

internal sealed class TreeArtwork : IDisposable
{
    public const int Width = 180;
    public const int Height = 240;

    private readonly Bitmap tree = Load("imgTree");
    private readonly Bitmap[] firstLights = LoadFrames("img1_", 5);
    private readonly Bitmap[] secondLights = LoadFrames("img2_", 5);
    private readonly Bitmap treetopStar = Load("imgStar");
    private readonly Bitmap[] stars = LoadFrames("Star", 6);
    private readonly Bitmap[] dots = LoadFrames("dot", 10);
    private readonly FallingStar[] fallingStars = new FallingStar[50];
    private readonly MovingDot[] movingDots = new MovingDot[25];
    private readonly Random random = new Random();
    private readonly Stopwatch time = Stopwatch.StartNew();
    private long lastLights = -501;
    private long lastTreetop = -1501;
    private int firstFrame;
    private int secondFrame;
    private bool showTreetop;

    public readonly LayeredWindow Surface = new LayeredWindow(Width, Height);

    public void Draw(TreeSettings settings)
    {
        using (var graphics = Graphics.FromImage(Surface.Bitmap))
        {
            graphics.Clear(Color.Transparent);
            graphics.DrawImageUnscaled(tree, 0, 0);
            if (settings.Garland)
                DrawGarland(graphics);
            if (settings.Stars)
                DrawFallingStars(graphics);
            if (settings.Circles)
                DrawMovingDots(graphics);
        }
    }

    private void DrawGarland(Graphics graphics)
    {
        long now = time.ElapsedMilliseconds;
        if (now - lastLights > 500)
        {
            firstFrame = random.Next(firstLights.Length);
            secondFrame = random.Next(secondLights.Length);
            lastLights = now;
        }
        if (now - lastTreetop > 1500)
        {
            showTreetop = !showTreetop;
            lastTreetop = now;
        }
        graphics.DrawImageUnscaled(firstLights[firstFrame], 0, 0);
        graphics.DrawImageUnscaled(secondLights[secondFrame], 0, 0);
        if (showTreetop)
            graphics.DrawImageUnscaled(treetopStar, 71, 3);
    }

    private void DrawFallingStars(Graphics graphics)
    {
        for (int index = 0; index < fallingStars.Length; index++)
        {
            var star = fallingStars[index];
            if (star.X == 0)
            {
                star.X = random.Next(150) + 10;
                star.Y = random.Next(260);
                star.Frame = random.Next(12);
                star.Drift = RandomDrift();
            }
            if (star.Frame >= 11)
                star.Frame = 0;
            if (star.Y >= 215)
            {
                star.X = random.Next(150) + 10;
                star.Y = random.Next(40) - 10;
                star.Frame = 0;
                star.Drift = RandomDrift();
            }
            if (star.Frame == 0)
            {
                if (star.X < 15 || star.X > 160)
                    star.Y = 250;
                if (star.Y > 205)
                    star.Y = 220;
            }

            int frame = star.Frame < 6 ? star.Frame : 11 - star.Frame;
            graphics.DrawImageUnscaled(stars[frame], (int)Math.Round(star.X), (int)Math.Round(star.Y));
            star.Frame++;
            star.Y++;
            star.X += star.Drift;
            fallingStars[index] = star;
        }
    }

    private void DrawMovingDots(Graphics graphics)
    {
        for (int index = 0; index < movingDots.Length; index++)
        {
            var dot = movingDots[index];
            if (dot.X == 0)
            {
                dot.X = random.Next(150);
                dot.Phase = random.Next(314) / 100.0;
                dot.Image = random.Next(dots.Length);
                dot.Step = (random.Next(7) + 3) / 125.0;
            }
            dot.Phase += dot.Step;
            double y = Math.Sin(dot.Phase) * 180 + 200;
            graphics.DrawImageUnscaled(dots[dot.Image], dot.X, (int)Math.Round(y));
            movingDots[index] = dot;
        }
    }

    private double RandomDrift()
    {
        return random.Next(50) / 40.0 - 0.5;
    }

    internal static Bitmap Load(string name)
    {
        using (var stream = typeof(TreeArtwork).Assembly.GetManifestResourceStream(name + ".png"))
        using (var image = new Bitmap(stream))
            return image.Clone(new Rectangle(0, 0, image.Width, image.Height), PixelFormat.Format32bppArgb);
    }

    private static Bitmap[] LoadFrames(string prefix, int length)
    {
        var frames = new Bitmap[length];
        for (int index = 0; index < length; index++)
            frames[index] = Load(prefix + (index + 1));
        return frames;
    }

    public void Dispose()
    {
        Surface.Dispose();
        tree.Dispose();
        treetopStar.Dispose();
        foreach (var frames in new[] { firstLights, secondLights, stars, dots })
            foreach (var frame in frames)
                frame.Dispose();
    }

    private struct FallingStar
    {
        public double X, Y, Drift;
        public int Frame;
    }

    private struct MovingDot
    {
        public int X, Image;
        public double Phase, Step;
    }
}
