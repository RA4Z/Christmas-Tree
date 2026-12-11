using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

internal sealed class GrinchScene : IDisposable
{
    private const int ApproachEnd = 1500;
    private const int ImpactTime = 1810;
    private const int LaughStart = 2240;
    private const int FallEnd = 2420;
    private const int PickupStart = 3280;
    private const int RunStart = 3890;
    private const int RunEnd = 5020;
    private const int ElfArrival = 5190;
    private const int LiftStart = 7160;
    private const int LiftEnd = 8880;
    private const int GiftReturned = 9690;
    private const int ElfExit = 10060;
    private const int SceneEnd = 12240;
    private const int FarMargin = 236;
    private const int NearMargin = 166;
    private const int TopMargin = 16;
    private const int FootLevel = 230;
    private const int NoGift = -1;
    private static readonly float[] WaitingLifters = { -108, -55 };
    private static readonly float[] RaisedLifters = { -72, -19 };

    private readonly Stopwatch clock = new Stopwatch();
    private readonly Bitmap grinch = new Bitmap(GrinchSprites.FrameWidth, GrinchSprites.FrameHeight, PixelFormat.Format32bppPArgb);
    private readonly Bitmap elf = new Bitmap(GrinchSprites.ElfWidth, GrinchSprites.ElfHeight, PixelFormat.Format32bppPArgb);
    private readonly TreePresents presents = new TreePresents();
    public readonly LayeredWindow Surface = new LayeredWindow(
        TreeArtwork.Width + FarMargin + NearMargin, TreeArtwork.Height + TopMargin + 8);
    private bool fromLeft;
    private int walkDistance;
    private int elfEntrance;

    public bool IsPlaying { get { return clock.IsRunning; } }
    public Size Size { get { return Surface.Bitmap.Size; } }

    public Size TreeOffset
    {
        get { return IsPlaying ? new Size(fromLeft ? FarMargin : NearMargin, TopMargin) : Size.Empty; }
    }

    public void Start(Rectangle treeBounds, Rectangle availableArea, int sizePercent)
    {
        int leftSpace = treeBounds.Left - availableArea.Left;
        int rightSpace = availableArea.Right - treeBounds.Right;
        fromLeft = leftSpace >= rightSpace;
        int approachSpace = Math.Max(leftSpace, rightSpace) * 100 / sizePercent;
        int oppositeSpace = Math.Min(leftSpace, rightSpace) * 100 / sizePercent;
        walkDistance = Math.Max(32, Math.Min(144, approachSpace - 64));
        elfEntrance = TreeArtwork.Width + Math.Max(0, Math.Min(110, oppositeSpace)) + 30;
        clock.Restart();
    }

    public bool Draw(Bitmap tree)
    {
        return DrawAt(tree, (int)clock.ElapsedMilliseconds);
    }

    internal bool DrawAt(Bitmap tree, int elapsed)
    {
        if (elapsed >= SceneEnd)
            return false;

        int direction = fromLeft ? 1 : -1;
        int gift = presents.Nearest(fromLeft);
        PointF giftPosition = presents.Position(gift);
        using (var graphics = Graphics.FromImage(Surface.Bitmap))
        {
            graphics.Clear(Color.Transparent);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            graphics.TranslateTransform(TreeOffset.Width, TreeOffset.Height);

            if (elapsed < ImpactTime || elapsed >= GiftReturned)
            {
                graphics.DrawImageUnscaled(tree, 0, 0);
            }
            else
            {
                DrawFallenTree(graphics, tree, direction, elapsed);
                presents.DrawGround(graphics, elapsed < RunStart ? NoGift : gift);
            }

            if (elapsed < RunEnd)
                DrawGrinch(graphics, elapsed, direction, gift, giftPosition);
            if (elapsed >= ElfArrival)
                DrawElves(graphics, elapsed, direction, gift, giftPosition);
            if (elapsed >= ImpactTime && elapsed < ImpactTime + 220)
                DrawImpact(graphics, SideX(25), FootLevel - 52, direction, elapsed - ImpactTime);
        }
        return true;
    }

    public void Stop()
    {
        clock.Reset();
    }

    private void DrawGrinch(Graphics graphics, int elapsed, int direction, int gift, PointF giftPosition)
    {
        float stopX = SideX(-24);
        float startX = SideX(-24 - walkDistance);
        float pickupX = giftPosition.X - direction * 36;
        float x = stopX;
        float alpha = 1;
        float lean = 0;
        float facing = direction;
        GrinchSprites.Pose pose = GrinchSprites.Standing;
        if (elapsed < ApproachEnd)
        {
            float travel = Travel(Progress(elapsed, 0, ApproachEnd));
            x = Lerp(startX, stopX, travel);
            pose = GrinchSprites.Interpolate(GrinchSprites.Walking(travel * walkDistance / GrinchSprites.WalkLength, false), pose,
                Smooth(Progress(elapsed, ApproachEnd - 150, ApproachEnd)));
            lean = 4 * (1 - Smooth(Progress(elapsed, ApproachEnd - 180, ApproachEnd)));
            alpha = Smooth(Progress(elapsed, 0, 300));
        }
        else if (elapsed < ImpactTime)
        {
            pose = GrinchSprites.Interpolate(pose, GrinchSprites.KickPose(false),
                Smooth(Progress(elapsed, ApproachEnd, ImpactTime - 85)));
            float strike = Smooth(Progress(elapsed, ImpactTime - 85, ImpactTime));
            pose = GrinchSprites.Interpolate(pose, GrinchSprites.KickPose(true), strike);
            x += direction * 8 * strike;
        }
        else if (elapsed < LaughStart)
        {
            float recovery = Smooth(Progress(elapsed, ImpactTime + 75, LaughStart));
            pose = GrinchSprites.Interpolate(GrinchSprites.KickPose(true), pose, recovery);
            x += direction * Lerp(8, 4, recovery);
        }
        else if (elapsed < PickupStart)
        {
            float strength = Smooth(Progress(elapsed, LaughStart, LaughStart + 160))
                * (1 - Smooth(Progress(elapsed, PickupStart - 145, PickupStart)));
            pose = GrinchSprites.Laughing((elapsed - LaughStart) / 280f, strength);
            x += direction * 4;
        }
        else if (elapsed < RunStart)
        {
            float step = Travel(Progress(elapsed, PickupStart, RunStart - 110));
            float reach = Smooth(Progress(elapsed, PickupStart + 180, RunStart));
            float motion = Smooth(Progress(elapsed, PickupStart, PickupStart + 120));
            x = Lerp(stopX + direction * 4, pickupX, step);
            lean = 13 * reach;
            pose = GrinchSprites.Interpolate(pose,
                GrinchSprites.Walking(step * Math.Abs(pickupX - stopX - direction * 4) / GrinchSprites.WalkLength, false), motion);
            pose = GrinchSprites.Interpolate(pose, GrinchSprites.Reaching(), reach);
        }
        else
        {
            float run = Travel(Progress(elapsed, RunStart, RunEnd));
            float launch = Smooth(Progress(elapsed, RunStart, RunStart + 165));
            x = Lerp(pickupX, startX, run);
            float stride = run * Math.Abs(pickupX - startX) / GrinchSprites.RunLength;
            pose = GrinchSprites.Interpolate(GrinchSprites.Reaching(), GrinchSprites.Walking(stride, true), launch);
            facing = Turn(direction, Progress(elapsed, RunStart + 30, RunStart + 145));
            alpha = 1 - Smooth(Progress(elapsed, RunEnd - 290, RunEnd));
            lean = Lerp(13, 17 + (float)Math.Sin(4 * Math.PI * stride) * 2, launch);
        }

        DrawActor(graphics, grinch, x, FootLevel, facing, alpha, layer => GrinchSprites.DrawGrinch(layer, pose, lean));
        if (elapsed >= RunStart)
        {
            PointF grip = GrinchSprites.GiftGrip(pose, lean);
            float handX = x + facing * (grip.X - grinch.Width / 2f);
            float handY = FootLevel + 5 - grinch.Height + grip.Y;
            float lift = Smooth(Progress(elapsed, RunStart, RunStart + 180));
            PointF carried = new PointF(Lerp(giftPosition.X, handX, lift), Lerp(giftPosition.Y, handY, lift));
            presents.DrawCarried(graphics, gift, carried, facing * 12 * lift, Lerp(1, 0.80f, lift), alpha);
        }
    }

    private void DrawElves(Graphics graphics, int elapsed, int direction, int gift, PointF giftPosition)
    {
        float courier = giftPosition.X + direction * 28;
        for (int index = 0; index < 3; index++)
        {
            bool isCourier = index == 2;
            int arrive = ElfArrival + index * 175;
            if (elapsed < arrive)
                continue;

            int leave = ElfExit + (2 - index) * 135;
            float startX = SideX(elfEntrance + index * 15);
            float waitingX = isCourier ? courier : SideX(WaitingLifters[index]);
            float raisedX = isCourier ? courier : SideX(RaisedLifters[index]);
            float x;
            float alpha = 1;
            float facing = -direction;
            float phase = 0;
            float motion = 0;
            float lift = 0;

            if (elapsed < LiftStart)
            {
                int arrived = LiftStart - 160 - (2 - index) * 90;
                float approach = Travel(Progress(elapsed, arrive, arrived));
                x = Lerp(startX, waitingX, approach);
                phase = approach * Math.Abs(waitingX - startX) / GrinchSprites.ElfStrideLength;
                motion = 1 - Smooth(Progress(elapsed, arrived - 190, arrived));
                alpha = Smooth(Progress(elapsed, arrive, arrive + 235));
                lift = isCourier ? 0 : 0.52f * Smooth(Progress(elapsed, arrived - 90, LiftStart));
                if (!isCourier)
                    facing = Turn(-direction, Progress(elapsed, arrived - 85, arrived + 75));
            }
            else if (elapsed < LiftEnd)
            {
                x = Lerp(waitingX, raisedX, LiftProgress(elapsed));
                lift = isCourier ? 0 : Lerp(0.52f, 1, LiftProgress(elapsed));
                phase = LiftProgress(elapsed) * Math.Abs(raisedX - waitingX) / GrinchSprites.ElfStrideLength;
                motion = isCourier ? 0 : (float)Math.Sin(Math.PI * LiftProgress(elapsed)) * 0.42f;
                facing = isCourier ? -direction : direction;
            }
            else if (elapsed < leave)
            {
                x = raisedX;
                lift = isCourier ? 0 : 1 - Smooth(Progress(elapsed, LiftEnd, LiftEnd + 310));
                facing = isCourier ? -direction : direction;
            }
            else
            {
                float exit = Travel(Progress(elapsed, leave + 95, SceneEnd - 100));
                x = Lerp(raisedX, startX, exit);
                phase = exit * Math.Abs(startX - raisedX) / GrinchSprites.ElfStrideLength;
                motion = Smooth(Progress(elapsed, leave + 75, leave + 230));
                alpha = 1 - Smooth(Progress(elapsed, SceneEnd - 340, SceneEnd - 100));
                facing = isCourier ? Turn(-direction, Progress(elapsed, leave, leave + 155)) : direction;
            }

            float foot = FootLevel + (isCourier ? 3 : index * 3);
            float carryBob = (float)Math.Cos(phase * Math.PI * 4) * 2.4f * motion;
            float lower = isCourier ? Smooth(Progress(elapsed, LiftEnd + 140, GiftReturned)) : 0;
            float reach = elapsed < GiftReturned ? (float)Math.Sin(lower * Math.PI) : 0;
            float carry = isCourier ? 1 - lower : 0;
            DrawActor(graphics, elf, x, foot + reach * 5, facing, alpha,
                layer => GrinchSprites.DrawElf(layer, index, phase, motion, lift, carry, reach * 12 + motion * 5));

            if (isCourier && elapsed < GiftReturned)
            {
                var center = new PointF(Lerp(x - direction * 27, giftPosition.X, lower),
                    Lerp(foot - 29 + carryBob, giftPosition.Y, lower));
                presents.DrawCarried(graphics, gift, center, -direction * 8 * (1 - lower), Lerp(0.83f, 1, lower), alpha);
            }
        }
    }

    private void DrawFallenTree(Graphics graphics, Bitmap tree, int direction, int elapsed)
    {
        float fall = Progress(elapsed, ImpactTime, FallEnd);
        float rebound = Progress(elapsed, FallEnd, FallEnd + 270);
        float fallen = elapsed < LiftStart
            ? fall * fall * (2 - fall) - (float)Math.Sin(rebound * Math.PI * 2) * (1 - rebound) * 0.055f
            : 1 - LiftProgress(elapsed);
        float angle = -direction * 84 * fallen;
        float height = FootLevel - 65 * (float)Math.Sin(fallen * Math.PI / 2);
        float center = TreeArtwork.Width / 2f;
        GraphicsState state = graphics.Save();
        graphics.TranslateTransform(center + direction * fallen * 7, height);
        graphics.RotateTransform(angle);
        graphics.TranslateTransform(-center, -FootLevel);
        presents.DrawTree(graphics, tree);
        graphics.Restore(state);
    }

    private static void DrawActor(Graphics graphics, Bitmap sprite, float x, float y, float facing,
        float alpha, Action<Graphics> draw)
    {
        if (alpha <= 0)
            return;

        using (var layer = Graphics.FromImage(sprite))
        {
            layer.Clear(Color.Transparent);
            layer.SmoothingMode = SmoothingMode.AntiAlias;
            draw(layer);
        }

        GraphicsState state = graphics.Save();
        graphics.TranslateTransform(x, y);
        graphics.ScaleTransform(facing, 1);
        var bounds = new Rectangle(-sprite.Width / 2, -sprite.Height + 5, sprite.Width, sprite.Height);
        using (var attributes = new ImageAttributes())
        {
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = alpha });
            graphics.DrawImage(sprite, bounds, 0, 0, sprite.Width, sprite.Height, GraphicsUnit.Pixel, attributes);
        }
        graphics.Restore(state);
    }

    private static void DrawImpact(Graphics graphics, float x, float y, int direction, int elapsed)
    {
        float progress = elapsed / 220f;
        using (var pen = new Pen(Color.FromArgb((int)(230 * (1 - progress)), 255, 223, 123), 2))
        {
            pen.StartCap = LineCap.Round;
            pen.EndCap = LineCap.Round;
            for (int ray = -1; ray <= 1; ray++)
            {
                float distance = 8 + progress * 12;
                graphics.DrawLine(pen, x + direction * distance, y + ray * distance,
                    x + direction * (distance + 8), y + ray * (distance + 8));
            }
        }
    }

    private float SideX(float x)
    {
        return fromLeft ? x : TreeArtwork.Width - x;
    }

    private static float LiftProgress(int elapsed)
    {
        return Smooth(Progress(elapsed, LiftStart, LiftEnd));
    }

    private static float Progress(int elapsed, int start, int end)
    {
        return Math.Max(0, Math.Min(1, (elapsed - start) / (float)(end - start)));
    }

    private static float Smooth(float value)
    {
        return value * value * (3 - 2 * value);
    }

    private static float Travel(float value)
    {
        // Ease into and out of the stride while retaining an even pace through the middle.
        const float ramp = 0.17f;
        float edge = Math.Min(value, 1 - value);
        float t = Math.Min(1, edge / ramp);
        float distance = (ramp * t * t * t * (1 - 0.5f * t) + Math.Max(0, edge - ramp)) / (1 - ramp);
        return value <= 0.5f ? distance : 1 - distance;
    }

    private static float Turn(int direction, float progress)
    {
        float width = 1 - 0.38f * (float)Math.Sin(progress * Math.PI);
        return progress < 0.5f ? direction * width : -direction * width;
    }

    private static float Lerp(float start, float end, float progress)
    {
        return start + (end - start) * progress;
    }

    public void Dispose()
    {
        presents.Dispose();
        Surface.Dispose();
        grinch.Dispose();
        elf.Dispose();
    }
}
