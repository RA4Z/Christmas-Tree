using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class CursorChase : IDisposable
{
    private readonly SceneFrameClock frames;
    private readonly Timer fallback = new Timer { Interval = 16 };
    private readonly Stopwatch time = new Stopwatch();
    private readonly FestiveCursor festive = new FestiveCursor();
    private Rectangle[] displays = new Rectangle[0];
    private CursorChaseScene scene;
    private DesktopOverlay overlay;
    public bool IsPlaying { get { return scene != null; } }
    public bool CanPlay { get { return displays.Length > 0; } }
    public event Action SceneEnded;

    public CursorChase(Control owner)
    {
        frames = new SceneFrameClock(owner, DrawFrame);
        fallback.Tick += delegate { DrawFrame(); };
    }

    public void SetDisplays(Rectangle[] available)
    {
        bool changed = displays.Length != available.Length ||
            Array.Exists(available, display => Array.IndexOf(displays, display) < 0);
        displays = available;
        if (changed)
        {
            Stop(true);
            festive.Restore();
        }
    }

    public bool Start()
    {
        if (!CanPlay || IsPlaying)
            return false;
        try
        {
            overlay = new DesktopOverlay(CursorChaseScene.Canvas);
            scene = new CursorChaseScene(displays, Cursor.Position);
            time.Restart();
            DrawFrame();
            if (!IsPlaying)
                return false;
            if (!frames.Start(16))
                fallback.Start();
            return true;
        }
        catch (Win32Exception)
        {
            Stop(true);
            return false;
        }
    }

    private void DrawFrame()
    {
        if (!IsPlaying)
            return;
        if ((GetAsyncKeyState(0x1B) & 0x8000) != 0)
        {
            Stop(true);
            festive.Restore();
            return;
        }

        try
        {
            double now = time.Elapsed.TotalMilliseconds;
            Point pointer = Cursor.Position;
            scene.Advance(now, pointer);
            if (scene.IsFinished(now))
            {
                Stop(true);
                return;
            }
            Point destination;
            bool previouslyReturned = scene.CursorReturned;
            if (scene.TryMovePointer(now, pointer, out destination))
            {
                Cursor.Position = destination;
                if (!previouslyReturned && scene.CursorReturned)
                    festive.Show();
            }

            Point origin = scene.Origin(now);
            using (var graphics = Graphics.FromImage(overlay.Surface.Bitmap))
            {
                graphics.Clear(Color.Transparent);
                scene.Draw(graphics, origin, now);
            }
            overlay.Present(origin);
        }
        catch (Win32Exception)
        {
            Stop(true);
        }
    }

    private void Stop(bool notify)
    {
        bool wasPlaying = IsPlaying;
        scene = null;
        time.Reset();
        frames.Stop();
        fallback.Stop();
        if (overlay != null)
        {
            overlay.Dispose();
            overlay = null;
        }
        if (wasPlaying && notify && SceneEnded != null)
            SceneEnded();
    }

    public void Dispose()
    {
        Stop(false);
        festive.Dispose();
        frames.Dispose();
        fallback.Dispose();
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
}

internal sealed class CursorChaseScene
{
    public static readonly Size Canvas = new Size(544, 330);
    internal const int IntroDuration = 620;
    internal const int ChaseDuration = 10000;
    private const int BagDuration = 470;
    private const int PantDuration = 1500;
    private const int SantaDelay = 210;
    private const int GiftDropEnd = 830;
    private const int ReturnAt = 1030;
    private const int SantaExit = 1850;
    private readonly Rectangle[] displays;
    private readonly PointF spawn;
    private readonly PointF introStart;
    private PointF position;
    private PointF velocity;
    private PointF stolenFrom;
    private PointF exitPoint;
    private PointF breathPoint;
    private PointF santaStart;
    private PointF santaStation;
    private PointF gift;
    private Rectangle escapeMonitor;
    private double lastFrame;
    private double resolutionTime = -1;
    private double runDuration;
    private bool caught;
    private bool returned;
    private float direction;
    private float exitDirection;
    private float stride;

    public CursorChaseScene(Rectangle[] displays, Point pointer)
    {
        this.displays = displays;
        Rectangle monitor = NearestDisplay(pointer);
        Point pinned = Clamp(pointer, monitor);
        direction = pinned.X > monitor.Left + monitor.Width / 2 ? 1 : -1;
        spawn = Interior(new PointF(pinned.X - direction * 275, pinned.Y), monitor);
        introStart = new PointF(spawn.X - direction * 115, spawn.Y + 22);
        position = introStart;
    }

    internal bool Caught { get { return caught; } }
    public bool CursorReturned { get { return returned; } }
    internal bool Resolved { get { return resolutionTime >= 0; } }
    internal PointF Position { get { return position; } }
    private double SantaStartTime { get { return resolutionTime + BagDuration + runDuration + SantaDelay; } }

    public void Advance(double now, Point pointer)
    {
        double previous = lastFrame;
        lastFrame = now;
        if (Resolved)
            return;
        if (now < IntroDuration)
        {
            position = Move(introStart, spawn, Ease(now, 0, IntroDuration));
            stride = (float)now / 180;
            return;
        }

        if (now >= IntroDuration + ChaseDuration)
        {
            Resolve(now, pointer, false);
            return;
        }

        Point target = Clamp(pointer, NearestDisplay(pointer));
        Point oldPosition = Point.Round(position);
        float dt = (float)Math.Min(0.07, (now - Math.Max(previous, IntroDuration)) / 1000);
        float factor = (float)(1 - Math.Exp(-dt * 10));
        PointF desired = Towards(position, target, 455 + 70 * Ease(now, IntroDuration, IntroDuration + ChaseDuration));
        velocity = Move(velocity, desired, factor);
        position = new PointF(position.X + velocity.X * dt, position.Y + velocity.Y * dt);
        if (Math.Abs(velocity.X) > 15)
            direction = Math.Sign(velocity.X);
        stride += Distance(oldPosition, position) / GrinchSprites.RunLength;
        if (Array.Exists(displays, display => display.Contains(pointer)) && Distance(position, pointer) <= 27)
            Resolve(now, pointer, true);
    }

    private void Resolve(double now, Point pointer, bool wasCaught)
    {
        resolutionTime = now;
        caught = wasCaught;
        stolenFrom = pointer;
        Rectangle monitor = NearestDisplay(Point.Round(position));
        escapeMonitor = monitor;
        breathPoint = Interior(position, monitor);
        exitDirection = position.X < monitor.Left + monitor.Width / 2 ? -1 : 1;
        exitPoint = new PointF(exitDirection < 0 ? monitor.Left - 115 : monitor.Right + 115,
            Interior(position, monitor).Y);
        runDuration = Math.Max(660, Math.Min(1250, Distance(position, exitPoint) * 1.48));
        santaStart = new PointF(exitDirection < 0 ? monitor.Left - 125 : monitor.Right + 125,
            Interior(position, monitor).Y + 22);
        santaStation = Interior(new PointF(exitDirection < 0 ? monitor.Left + 153 : monitor.Right - 153,
            santaStart.Y), monitor);
        gift = Interior(new PointF(santaStation.X - exitDirection * 61, santaStation.Y + 35), monitor);
    }

    public bool IsFinished(double now)
    {
        return Resolved && now >= (caught ? SantaStartTime + SantaExit : resolutionTime + PantDuration + runDuration);
    }

    public bool TryMovePointer(double now, Point current, out Point destination)
    {
        destination = current;
        if (!caught || returned)
            return false;
        // If Windows delays frames, never apply a late pointer move after the scene's deadline.
        if (now > SantaStartTime + ReturnAt + 180)
        {
            returned = true;
            return false;
        }
        PointF bag = BagPosition(now);
        if (now < SantaStartTime)
            destination = Point.Round(Move(stolenFrom, bag, Ease(now, resolutionTime, resolutionTime + BagDuration)));
        else
        {
            float release = Ease(now, SantaStartTime + 260, SantaStartTime + ReturnAt);
            destination = Point.Round(Move(bag, gift, release));
            returned = now >= SantaStartTime + ReturnAt;
        }
        destination = Clamp(destination, escapeMonitor);
        return true;
    }

    public Point Origin(double now)
    {
        PointF center = caught && now >= SantaStartTime ? SantaPosition(now) : GrinchPosition(now);
        return new Point((int)Math.Floor(center.X) - Canvas.Width / 2, (int)Math.Floor(center.Y) - Canvas.Height / 2);
    }

    private PointF GrinchPosition(double now)
    {
        if (!Resolved)
            return position;
        double depart = resolutionTime + (caught ? BagDuration : PantDuration);
        PointF ready = caught ? position : Move(position, breathPoint, Ease(now, resolutionTime, resolutionTime + 230));
        return Move(ready, exitPoint, Ease(now, depart, depart + runDuration));
    }

    private PointF BagPosition(double now)
    {
        PointF grinch = GrinchPosition(now);
        return new PointF(grinch.X - exitDirection * 36, grinch.Y - 8);
    }

    private PointF SantaPosition(double now)
    {
        double local = now - SantaStartTime;
        float enter = Ease(local, 0, 600);
        float leave = Ease(local, 1240, SantaExit);
        return Move(Move(santaStart, santaStation, enter), santaStart, leave);
    }

    public void Draw(Graphics graphics, Point origin, double now)
    {
        using (var clip = new Region())
        {
            clip.MakeEmpty();
            if (Resolved)
                clip.Union(escapeMonitor);
            else
                foreach (Rectangle display in displays)
                    clip.Union(display);
            clip.Translate(-origin.X, -origin.Y);
            graphics.SetClip(clip, CombineMode.Replace);
        }
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TranslateTransform(-origin.X, -origin.Y);
        if (caught && now >= SantaStartTime)
            DrawSanta(graphics, now);
        else if (!caught || now < SantaStartTime - SantaDelay)
            DrawGrinch(graphics, now);
    }

    private void DrawGrinch(Graphics graphics, double now)
    {
        PointF body = GrinchPosition(now);
        double depart = resolutionTime + (caught ? BagDuration : PantDuration);
        float facing = Resolved && (caught || now >= depart) ? exitDirection : direction;
        bool panting = Resolved && !caught && now < depart;
        bool packing = caught && now < depart;
        float phase = Resolved ? Distance(position, body) / GrinchSprites.RunLength : stride;
        var pose = packing ? GrinchSprites.Reaching() : panting
            ? GrinchSprites.Laughing((float)(now - resolutionTime) / 360, 0.72f)
            : GrinchSprites.Walking(phase, true);
        var state = graphics.Save();
        graphics.TranslateTransform(body.X, body.Y);
        graphics.ScaleTransform(facing, 1);
        if (caught)
            DrawBag(graphics, -39, 4, phase);
        graphics.TranslateTransform(-76, -83);
        GrinchSprites.DrawGrinch(graphics, pose, panting ? 18 : packing ? 8 : 16);
        graphics.Restore(state);
        if (panting)
        {
            float beat = (float)((now - resolutionTime) % 390 / 390);
            using (var breath = new SolidBrush(Color.FromArgb((int)(210 * (1 - beat)), 213, 241, 250)))
            {
                graphics.FillEllipse(breath, body.X + facing * (39 + beat * 24) - 10, body.Y - 26 - beat * 15, 22, 12);
                graphics.FillEllipse(breath, body.X + facing * (46 + beat * 36) - 5, body.Y - 31 - beat * 18, 12, 7);
            }
        }
        if (!Resolved && now < IntroDuration + 1050)
        {
            using (var font = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var label = new SolidBrush(Color.FromArgb(229, 25, 38, 37)))
            using (var centered = new StringFormat { Alignment = StringAlignment.Center })
            {
                graphics.FillRectangle(label, body.X - 77, body.Y + 65, 154, 23);
                graphics.DrawString("Fuja!  ·  Esc para sair", font, Brushes.White, new PointF(body.X, body.Y + 67), centered);
            }
        }
    }

    private static void DrawBag(Graphics graphics, float x, float y, float phase)
    {
        float dip = (float)Math.Sin(phase * Math.PI * 2) * 3;
        using (var bag = new SolidBrush(Color.FromArgb(141, 69, 54)))
        using (var leather = new SolidBrush(Color.FromArgb(183, 108, 74)))
        using (var seams = new Pen(Color.FromArgb(80, 45, 44), 1.6f))
        {
            graphics.FillEllipse(bag, x - 25, y - 20 + dip, 51, 51);
            graphics.DrawEllipse(seams, x - 25, y - 20 + dip, 51, 51);
            graphics.FillEllipse(leather, x - 20, y - 13 + dip, 34, 32);
            graphics.FillRectangle(bag, x - 9, y - 23 + dip, 18, 11);
            graphics.DrawLine(seams, x - 10, y - 16 + dip, x + 10, y - 16 + dip);
        }
    }

    private void DrawSanta(Graphics graphics, double now)
    {
        double local = now - SantaStartTime;
        PointF santa = SantaPosition(now);
        var state = graphics.Save();
        graphics.TranslateTransform(santa.X, santa.Y);
        graphics.ScaleTransform(local < 1240 ? -exitDirection : exitDirection, 1);
        GrinchSprites.DrawSanta(graphics, (float)local / 95, local < 600 || local > 1240);
        graphics.Restore(state);

        float drop = Ease(local, 540, GiftDropEnd);
        PointF box = Move(new PointF(santaStation.X - exitDirection * 42, santaStation.Y - 18), gift, drop);
        if (local < 440 || local > 1530)
            return;
        float opened = Ease(local, GiftDropEnd, ReturnAt);
        float opacity = 1 - Ease(local, 1280, 1530);
        using (var red = new SolidBrush(Color.FromArgb((int)(255 * opacity), 218, 49, 75)))
        using (var gold = new SolidBrush(Color.FromArgb((int)(255 * opacity), 255, 208, 91)))
        {
            graphics.FillRectangle(red, box.X - 17, box.Y - 13, 34, 27);
            graphics.FillRectangle(gold, box.X - 3, box.Y - 13, 6, 27);
            graphics.FillRectangle(red, box.X - 20 + 12 * opened, box.Y - 17 - 18 * opened, 40, 8);
            graphics.FillEllipse(gold, box.X - 7 + 12 * opened, box.Y - 22 - 18 * opened, 14, 7);
            using (var spark = new Pen(gold, 2.3f))
            {
                for (int index = 0; index < 8; index++)
                {
                    double angle = index * Math.PI / 4;
                    float x = (float)Math.Cos(angle), y = (float)Math.Sin(angle);
                    float radius = 11 + opened * 32;
                    if (opened > 0)
                        graphics.DrawLine(spark, box.X + x * radius, box.Y + y * radius,
                            box.X + x * (radius + 10), box.Y + y * (radius + 10));
                }
            }
        }
    }

    private Rectangle NearestDisplay(Point point)
    {
        Rectangle best = displays[0];
        float closest = float.MaxValue;
        foreach (Rectangle display in displays)
        {
            Point inside = Clamp(point, display);
            float distance = Distance(inside, point);
            if (distance < closest)
            {
                closest = distance;
                best = display;
            }
        }
        return best;
    }

    private static Point Clamp(Point point, Rectangle display)
    {
        return new Point(Math.Max(display.Left, Math.Min(display.Right - 1, point.X)),
            Math.Max(display.Top, Math.Min(display.Bottom - 1, point.Y)));
    }

    private static PointF Interior(PointF point, Rectangle display)
    {
        int insetX = Math.Min(68, display.Width / 2);
        int insetY = Math.Min(87, display.Height / 2);
        return new PointF(Math.Max(display.Left + insetX, Math.Min(display.Right - insetX, point.X)),
            Math.Max(display.Top + insetY, Math.Min(display.Bottom - insetY, point.Y)));
    }

    private static PointF Towards(PointF from, PointF to, float speed)
    {
        float length = Distance(from, to);
        return length < 1 ? PointF.Empty : new PointF((to.X - from.X) * speed / length, (to.Y - from.Y) * speed / length);
    }

    private static PointF Move(PointF from, PointF to, float t)
    {
        return new PointF(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t);
    }

    private static float Distance(PointF a, PointF b)
    {
        float x = a.X - b.X, y = a.Y - b.Y;
        return (float)Math.Sqrt(x * x + y * y);
    }

    private static float Ease(double time, double start, double end)
    {
        float t = (float)Math.Max(0, Math.Min(1, (time - start) / (end - start)));
        return t * t * (3 - 2 * t);
    }
}
