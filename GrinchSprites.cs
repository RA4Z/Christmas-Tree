using System;
using System.Drawing;
using System.Drawing.Drawing2D;

internal static class GrinchSprites
{
    internal const int FrameWidth = 152;
    internal const int FrameHeight = 142;
    internal const int ElfWidth = 88;
    internal const int ElfHeight = 98;
    internal const float WalkLength = 54;
    internal const float RunLength = 72;
    internal const float ElfStrideLength = 35;
    private static readonly Color Outline = Color.FromArgb(36, 39, 24);
    private static readonly Color FurLight = Color.FromArgb(175, 213, 65);
    private static readonly Color FurDark = Color.FromArgb(77, 130, 43);
    private static readonly Color CoatLight = Color.FromArgb(236, 67, 54);
    private static readonly Color CoatDark = Color.FromArgb(151, 25, 39);
    private static readonly Color TrimLight = Color.FromArgb(255, 248, 218);
    private static readonly Color TrimDark = Color.FromArgb(197, 190, 160);
    private static readonly Color Eye = Color.FromArgb(254, 230, 121);
    private static readonly Color[] ElfTunics = { Color.SeaGreen, Color.Firebrick, Color.Teal };
    private static readonly Color[] ElfShades = { Color.DarkGreen, Color.Maroon, Color.DarkSlateGray };

    internal struct Pose
    {
        public PointF RearFoot, FrontFoot, RearHand, FrontHand;
        public float Rise, HeadAngle, Laugh;
    }

    internal static readonly Pose Standing = new Pose
    {
        RearFoot = new PointF(65, 139), FrontFoot = new PointF(87, 139),
        RearHand = new PointF(74, 100), FrontHand = new PointF(72, 101), HeadAngle = 3
    };

    internal static Pose Walking(float phase, bool running)
    {
        Pose pose = Standing;
        float length = running ? RunLength : WalkLength;
        float contact = running ? 0.46f : 0.59f;
        float swing = (float)Math.Cos(2 * Math.PI * (phase - 0.055f));
        pose.RearFoot = Stride(phase + 0.5f, 73, length, contact, running ? 21 : 11, 139);
        pose.FrontFoot = Stride(phase, 76, length, contact, running ? 23 : 13, 139);
        pose.Rise = -(float)Math.Sin(4 * Math.PI * (phase - 0.06f)) * (running ? 3.6f : 1.8f);
        pose.RearHand = new PointF(running ? 108 : 71 + 16 * swing, running ? 111 : 100 - 3 * swing);
        pose.FrontHand = new PointF(running ? 100 : 70 - 18 * swing, running ? 118 : 102 + 4 * swing);
        pose.HeadAngle = running ? 9 + 3 * swing : 3 + 3 * swing;
        return pose;
    }

    internal static Pose KickPose(bool extended)
    {
        Pose pose = Standing;
        pose.RearFoot = new PointF(extended ? 67 : 58, 139);
        pose.FrontFoot = extended ? new PointF(132, 86) : new PointF(51, 122);
        pose.RearHand = new PointF(extended ? 57 : 91, 90);
        pose.FrontHand = new PointF(extended ? 79 : 46, extended ? 81 : 106);
        pose.Rise = extended ? 0 : 4;
        pose.HeadAngle = extended ? -8 : 2;
        return pose;
    }

    internal static Pose Laughing(float beat, float strength)
    {
        Pose pose = Standing;
        float pulse = (0.5f + 0.5f * (float)Math.Sin(beat * 2 * Math.PI)) * strength;
        pose.FrontHand = new PointF(79 + 14 * strength, 101 - 7 * strength);
        pose.RearHand = new PointF(74 + 29 * strength, 100 - 10 * strength);
        pose.Rise = strength * 2 - pulse * 5;
        pose.HeadAngle = 3 - strength * 9 - pulse * 12;
        pose.Laugh = strength * 0.35f + pulse * 0.65f;
        return pose;
    }

    internal static Pose Reaching()
    {
        Pose pose = Standing;
        pose.RearFoot = new PointF(62, 139);
        pose.FrontFoot = new PointF(92, 139);
        pose.RearHand = new PointF(111, 120);
        pose.FrontHand = new PointF(104, 127);
        pose.Rise = 10;
        pose.HeadAngle = 14;
        return pose;
    }

    internal static Pose Hanging(double phase)
    {
        float swing = (float)Math.Sin(phase);
        Pose pose = Standing;
        pose.RearHand = new PointF(88, 28);
        pose.FrontHand = new PointF(94, 30);
        pose.RearFoot = new PointF(60 + 21 * swing, 126 - 6 * swing);
        pose.FrontFoot = new PointF(94 + 17 * swing, 136 + 4 * swing);
        pose.HeadAngle = -14 + 7 * swing;
        return pose;
    }

    internal static void DrawReindeer(Graphics graphics, double phase)
    {
        Color fur = Color.FromArgb(211, 143, 88);
        Color shade = Color.FromArgb(130, 68, 52);
        Color cream = Color.FromArgb(255, 213, 150);
        Color velvet = Color.FromArgb(192, 36, 61);
        float swing = (float)Math.Sin(phase);
        float curl = (float)Math.Cos(phase);
        DeerLeg(graphics, shade, -40, 5, -1, -swing, -curl);
        DeerLeg(graphics, shade, 22, 6, 1, swing, -curl);

        GraphicsState tail = graphics.Save();
        TiltAt(graphics, -52, -5, swing * 8);
        Blob(graphics, cream, shade, -49, -5, -59, -20, -72, -16, -78, -11,
            -72, -2, -64, 10, -52, 4, -47, 3, -46, -1, -49, -5);
        graphics.Restore(tail);
        Blob(graphics, fur, shade, -56, -4,
            -53, -23, -33, -25, -17, -17, 0, -11, 12, -22, 26, -23,
            43, -18, 45, 1, 35, 14, 24, 27, 5, 18, -13, 20,
            -34, 26, -60, 19, -56, -4);
        Blob(graphics, cream, fur, -27, 13, -11, 9, 12, 14, 28, 9,
            26, 21, 8, 22, -5, 19, -14, 19, -22, 19, -27, 13);
        DeerLeg(graphics, fur, -35, 13, -1, swing, curl);
        DeerLeg(graphics, fur, 22, 12, 1, -swing, curl);
        Blob(graphics, fur, shade, 14, 9,
            30, 15, 41, 2, 44, -20, 51, -35, 51, -47, 35, -43,
            18, -39, 23, -14, 11, -5, 10, 0, 10, 5, 14, 9);
        Blob(graphics, cream, fur, 26, 9,
            37, -5, 36, -16, 45, -24, 50, -11, 42, 8, 32, 13,
            29, 13, 27, 12, 26, 9);
        Stroke(graphics, Outline, 8, -31, -18, -28, -4, -24, 13);
        Stroke(graphics, velvet, 5.5f, -31, -18, -28, -4, -24, 13);
        Stroke(graphics, Outline, 8, 24, -22, 31, -13, 41, -10);
        Stroke(graphics, velvet, 5.5f, 24, -22, 31, -13, 41, -10);
        Oval(graphics, Color.Gold, Color.DarkGoldenrod, 34, -12, 9, 10, 1);

        GraphicsState head = graphics.Save();
        TiltAt(graphics, 36, -32, 4 * curl);
        Color antler = Color.FromArgb(96, 57, 43);
        Stroke(graphics, antler, 3.7f, 38, -43, 34, -55, 35, -70, 45, -77);
        Stroke(graphics, antler, 2.6f, 35, -62, 44, -63, 52, -70);
        Stroke(graphics, antler, 4.5f, 28, -41, 24, -53, 16, -63, 14, -77);
        Stroke(graphics, antler, 2.9f, 24, -54, 11, -56, 5, -64);
        Stroke(graphics, antler, 2.8f, 17, -66, 24, -72, 25, -79);
        Blob(graphics, fur, shade, 29, -38, 20, -38, 9, -43, 7, -49,
            17, -54, 27, -50, 33, -43, 34, -41, 32, -39, 29, -38);
        Blob(graphics, cream, shade, 27, -42, 20, -43, 15, -45, 13, -47,
            18, -48, 24, -47, 28, -44, 29, -43, 28, -42, 27, -42);
        Blob(graphics, fur, shade, 24, -38,
            28, -49, 43, -52, 51, -41, 56, -34, 65, -36, 72, -32,
            81, -24, 71, -15, 60, -16, 51, -15, 46, -20, 38, -21,
            28, -21, 21, -28, 24, -38);
        Blob(graphics, cream, fur, 49, -24, 58, -25, 66, -29, 75, -29,
            78, -22, 68, -16, 60, -17, 55, -17, 51, -20, 49, -24);
        Oval(graphics, Color.Ivory, cream, 42, -39, 10, 9, 0.8f);
        Oval(graphics, Outline, Outline, 48, -37, 4, 5, 0);
        Stroke(graphics, shade, 1.8f, 42, -42, 46, -43, 50, -41);
        Stroke(graphics, shade, 1.4f, 55, -23, 61, -22, 65, -24);
        Oval(graphics, Color.FromArgb(255, 75, 67), velvet, 69, -33, 12, 10, 0.9f);
        Oval(graphics, Color.MistyRose, Color.Salmon, 72, -32, 4, 3, 0);
        graphics.Restore(head);
        for (int index = 0; index < 4; index++)
        {
            double drift = phase * 0.9 + index * 1.7;
            float progress = (float)(drift / 4 - Math.Floor(drift / 4));
            float x = -45 - progress * 62, y = 30 + index * 6 + progress * 16;
            using (var pen = new Pen(Color.FromArgb((int)(210 * (1 - progress)), 255, 223, 130), 1.4f))
            {
                graphics.DrawLine(pen, x - 3, y, x + 3, y);
                graphics.DrawLine(pen, x, y - 4, x, y + 4);
            }
        }
    }

    internal static PointF ReindeerMouth(double phase)
    {
        double angle = 4 * Math.Cos(phase) * Math.PI / 180;
        return new PointF(36 + (float)(37 * Math.Cos(angle) - 10 * Math.Sin(angle)),
            -32 + (float)(37 * Math.Sin(angle) + 10 * Math.Cos(angle)));
    }

    internal static void DrawSanta(Graphics graphics, float phase, bool walking)
    {
        float stride = walking ? (float)Math.Sin(phase) * 17 : 0;
        float bounce = walking ? -(float)Math.Abs(Math.Sin(phase)) * 4 : 0;
        Stroke(graphics, Outline, 13, -17, 29, -23 - stride, 53);
        Stroke(graphics, Outline, 13, 12, 29, 18 + stride, 53);
        Oval(graphics, Color.FromArgb(61, 55, 69), Outline, -31 - stride, 48, 23, 13, 1);
        Oval(graphics, Color.FromArgb(71, 63, 72), Outline, 10 + stride, 48, 24, 13, 1);
        GraphicsState state = graphics.Save();
        graphics.TranslateTransform(0, bounce);
        Blob(graphics, CoatLight, CoatDark, -23, -24,
            -36, -20, -42, 6, -32, 25, -25, 41, 24, 40, 34, 24,
            42, 4, 28, -22, 17, -26, 5, -31, -13, -29, -23, -24);
        Stroke(graphics, TrimLight, 7, -27, 31, -10, 35, 12, 35, 29, 30);
        Stroke(graphics, Outline, 9, -35, 17, -10, 20, 16, 19, 34, 14);
        Oval(graphics, Color.Gold, Color.Goldenrod, 2, 14, 15, 11, 1);
        Stroke(graphics, Outline, 14, 18, -16, 32, -1, 44, 5);
        Stroke(graphics, CoatLight, 11, 18, -16, 32, -1, 44, 5);
        Stroke(graphics, TrimLight, 8, 36, 1, 40, 4);
        Oval(graphics, Color.Gold, Color.Goldenrod, 40, -1, 13, 13, 1);
        Oval(graphics, Color.FromArgb(255, 204, 166), Color.FromArgb(208, 133, 108), -25, -66, 55, 51, 1.4f);
        Blob(graphics, Color.Ivory, TrimDark, -25, -43,
            -30, -23, -16, -14, -10, -16, -10, 0, 12, 3, 18, -11,
            35, -12, 40, -29, 31, -43, 19, -47, -14, -49, -25, -43);
        Oval(graphics, Color.FromArgb(255, 206, 164), Color.FromArgb(218, 132, 104), 17, -48, 17, 12, 0.9f);
        Oval(graphics, Outline, Outline, 5, -51, 4, 5, 0);
        Stroke(graphics, Color.WhiteSmoke, 2, 2, -55, 7, -56, 11, -54);
        Stroke(graphics, Color.FromArgb(117, 65, 71), 1.8f, 12, -32, 18, -29, 24, -33);
        Blob(graphics, CoatLight, CoatDark, -27, -62,
            -33, -84, -14, -93, 7, -85, 19, -89, 33, -77, 40, -68,
            28, -71, 23, -67, 24, -61, 10, -61, -15, -55, -27, -62);
        Stroke(graphics, TrimLight, 10, -27, -61, -8, -65, 12, -65, 24, -63);
        Oval(graphics, Color.Ivory, TrimDark, 32, -74, 13, 13, 1);
        graphics.Restore(state);
    }

    private static void DeerLeg(Graphics graphics, Color color, float x, float y, int direction, float swing, float curl)
    {
        float kneeX = x + direction * (13 + 7 * swing);
        float kneeY = y + 13 - 5 * curl;
        float footX = kneeX + direction * (11 + 6 * swing);
        float footY = y + 21 - 10 * curl;
        Stroke(graphics, Outline, 8, x, y, kneeX, kneeY, footX, footY);
        Stroke(graphics, color, 5.7f, x, y, kneeX, kneeY, footX, footY);
        Stroke(graphics, Outline, 5.5f, footX, footY, footX + direction * 5, footY - 1);
    }

    internal static Pose Interpolate(Pose from, Pose to, float amount)
    {
        return new Pose
        {
            RearFoot = Mix(from.RearFoot, to.RearFoot, amount),
            FrontFoot = Mix(from.FrontFoot, to.FrontFoot, amount),
            RearHand = Mix(from.RearHand, to.RearHand, amount),
            FrontHand = Mix(from.FrontHand, to.FrontHand, amount),
            Rise = Mix(from.Rise, to.Rise, amount),
            HeadAngle = Mix(from.HeadAngle, to.HeadAngle, amount),
            Laugh = Mix(from.Laugh, to.Laugh, amount)
        };
    }

    internal static void DrawGrinch(Graphics graphics, Pose pose, float lean, bool hanging = false)
    {
        float rise = pose.Rise;
        Leg(graphics, 69, 100 + rise, pose.RearFoot.X, pose.RearFoot.Y, false);
        Leg(graphics, 79, 99 + rise, pose.FrontFoot.X, pose.FrontFoot.Y, true);
        GraphicsState torso = graphics.Save();
        TiltAt(graphics, 75, 101 + rise, lean);
        Arm(graphics, 70, 67 + rise, pose.RearHand.X, pose.RearHand.Y + rise, false);

        GraphicsState body = graphics.Save();
        graphics.TranslateTransform(0, rise);
        Blob(graphics, CoatLight, CoatDark, 66, 58,
            79, 51, 92, 61, 91, 80,
            99, 87, 111, 100, 99, 108,
            87, 115, 63, 114, 53, 104,
            55, 88, 51, 71, 66, 58);
        Blob(graphics, TrimLight, TrimDark, 53, 99,
            66, 108, 88, 108, 103, 100,
            108, 104, 104, 111, 100, 113,
            85, 121, 64, 114, 53, 108,
            49, 106, 49, 101, 53, 99);
        Blob(graphics, TrimLight, TrimDark, 64, 57,
            73, 58, 81, 59, 89, 57,
            95, 62, 94, 65, 89, 69,
            84, 72, 70, 71, 63, 67,
            59, 65, 59, 60, 64, 57);
        Oval(graphics, TrimLight, TrimDark, 85, 75, 5, 5, 0.7f);
        Oval(graphics, TrimLight, TrimDark, 92, 88, 5, 5, 0.7f);
        graphics.Restore(body);

        if (!hanging)
            Arm(graphics, 63, 67 + rise, pose.FrontHand.X, pose.FrontHand.Y + rise, true);

        GraphicsState head = graphics.Save();
        graphics.TranslateTransform(76, 48 + rise);
        graphics.RotateTransform(pose.HeadAngle);
        DrawHead(graphics, pose.Laugh);
        graphics.Restore(head);
        if (hanging)
            Arm(graphics, 63, 67 + rise, pose.FrontHand.X, pose.FrontHand.Y + rise, true);
        graphics.Restore(torso);
    }

    internal static PointF GiftGrip(Pose pose, float lean)
    {
        // Follow the same waist pivot as the torso and place the box just above the front hand.
        float x = pose.FrontHand.X + 6 - 75;
        float y = pose.FrontHand.Y - 12 - 101;
        double angle = lean * Math.PI / 180;
        return new PointF(75 + (float)(x * Math.Cos(angle) - y * Math.Sin(angle)),
            101 + pose.Rise + (float)(x * Math.Sin(angle) + y * Math.Cos(angle)));
    }

    private static void TiltAt(Graphics graphics, float x, float y, float degrees)
    {
        graphics.TranslateTransform(x, y);
        graphics.RotateTransform(degrees);
        graphics.TranslateTransform(-x, -y);
    }

    private static PointF Stride(float phase, float center, float length, float contact, float lift, float sole)
    {
        phase -= (float)Math.Floor(phase);
        // Relative foot travel cancels the body's travel until the foot lifts off the ground.
        float x = center + length * (contact * 0.5f - phase);
        if (phase < contact)
            return new PointF(x, sole);
        float swing = (phase - contact) / (1 - contact);
        float reach = swing * swing * swing * (10 + swing * (-15 + 6 * swing));
        float arc = (float)Math.Sin(Math.PI * swing);
        return new PointF(x + length * reach, sole - lift * arc * arc);
    }

    private static PointF Mix(PointF from, PointF to, float amount)
    {
        return new PointF(Mix(from.X, to.X, amount), Mix(from.Y, to.Y, amount));
    }

    private static float Mix(float from, float to, float amount)
    {
        return from + (to - from) * amount;
    }

    private static void Leg(Graphics graphics, float hipX, float hipY, float footX, float soleY, bool front)
    {
        float extension = Math.Max(0, Math.Min(1, (footX - 99) / 31));
        float bendX = (hipX + footX) / 2f - Mix(4, 1, extension);
        float ankleY = soleY - 8;
        float bendY = (hipY + ankleY) / 2f + Mix(2, -4, extension);
        Stroke(graphics, Outline, front ? 12 : 10, hipX, hipY, bendX, bendY, footX, ankleY);
        Stroke(graphics, front ? FurDark : Color.FromArgb(61, 100, 35), front ? 9 : 7,
            hipX, hipY, bendX, bendY, footX, ankleY);
        if (front)
            Stroke(graphics, FurLight, 2, hipX + 1, hipY + 2, bendX + 2, bendY, footX, ankleY);

        GraphicsState shoe = graphics.Save();
        graphics.TranslateTransform(footX, soleY);
        graphics.RotateTransform(-33 * extension);
        Blob(graphics, front ? CoatLight : CoatDark, CoatDark, -7, -9,
            -2, -12, 3, -10, 5, -7,
            9, -5, 12, -5, 14, -9,
            19, -8, 17, -1, 10, 0,
            4, 1, -4, 1, -8, -1,
            -11, -3, -10, -7, -7, -9);
        graphics.Restore(shoe);
    }

    private static void Arm(Graphics graphics, float shoulderX, float shoulderY, float handX, float handY, bool front)
    {
        float elbowX = (shoulderX + handX) / 2f - 7;
        float elbowY = (shoulderY + handY) / 2f + 5;
        float cuffX = handX - Math.Max(0, Math.Min(4, (handX - shoulderX) / 4));
        float cuffY = handY - 5;
        Stroke(graphics, Outline, 16, shoulderX, shoulderY, elbowX, elbowY, cuffX, cuffY);
        Stroke(graphics, front ? CoatLight : CoatDark, 13, shoulderX, shoulderY, elbowX, elbowY, cuffX, cuffY);
        Stroke(graphics, TrimLight, 11, cuffX - 1, cuffY - 2, cuffX + 1, cuffY + 1);
        Blob(graphics, FurLight, FurDark, handX - 5, handY,
            handX - 7, handY - 5, handX - 2, handY - 6, handX + 1, handY - 4,
            handX + 6, handY - 7, handX + 10, handY - 2, handX + 7, handY + 1,
            handX + 7, handY + 6, handX - 4, handY + 7, handX - 5, handY);
    }

    private static void DrawHead(Graphics graphics, float laugh)
    {
        Blob(graphics, CoatLight, CoatDark, -23, -21,
            -28, -35, -20, -44, -5, -43,
            7, -50, 20, -43, 28, -35,
            20, -39, 17, -30, 18, -21,
            8, -17, -17, -15, -23, -21);
        Oval(graphics, TrimLight, TrimDark, 23, -38, 13, 13, 1.4f);
        Blob(graphics, FurLight, FurDark, -21, -17,
            -11, -28, 11, -24, 17, -12,
            22, -7, 21, 0, 23, 4,
            31, 9, 28, 20, 15, 22,
            10, 29, 2, 23, -3, 21,
            -10, 24, -10, 17, -16, 19,
            -18, 17, -17, 14, -20, 13,
            -28, 11, -23, 8, -24, 4,
            -31, 4, -25, -2, -25, -7,
            -24, -13, -22, -14, -21, -17);
        Blob(graphics, TrimLight, TrimDark, -24, -24,
            -13, -29, 7, -27, 18, -23,
            23, -21, 23, -15, 18, -15,
            3, -18, -12, -17, -23, -15,
            -30, -14, -31, -21, -24, -24);

        if (laugh > 0.045f)
        {
            Stroke(graphics, Outline, 2, -12, -3, -7, -7, -1, -3);
            Stroke(graphics, Outline, 2, 5, -4, 10, -7, 15, -3);
            Blob(graphics, Color.FromArgb(88, 40, 42), Color.FromArgb(48, 26, 24), -8, 8,
                0, 12, 12, 9, 20, 5,
                24, 13 + 4 * laugh, 17, 16 + 11 * laugh, 8, 15 + 10 * laugh,
                0, 15 + 10 * laugh, -7, 11 + 7 * laugh, -8, 8);
            Blob(graphics, TrimLight, TrimDark, -5, 9,
                2, 11, 13, 9, 20, 6,
                19, 12, 7, 15, 0, 14,
                -3, 14, -4, 11, -5, 9);
        }
        else
        {
            Oval(graphics, Eye, Eye, -12, -8, 13, 10, 1);
            Oval(graphics, Eye, Eye, 4, -9, 12, 10, 1);
            Oval(graphics, Outline, Outline, -3, -4, 3, 5, 0);
            Oval(graphics, Outline, Outline, 12, -5, 3, 5, 0);
            Stroke(graphics, Outline, 2.8f, -14, -11, -6, -9, 0, -6);
            Stroke(graphics, Outline, 2.6f, 5, -6, 12, -11, 16, -12);
            Stroke(graphics, Outline, 2, -6, 11, 1, 15, 10, 15, 18, 10, 21, 7);
        }

        Blob(graphics, FurLight, FurDark, 6, 2,
            10, -2, 15, -1, 20, 1,
            24, 3, 23, 6, 20, 7,
            16, 9, 9, 7, 6, 4,
            5, 3, 5, 3, 6, 2);
        Stroke(graphics, FurLight, 1.3f, -19, 4, -15, 5, -12, 4);
    }

    internal static void DrawElf(Graphics graphics, int variant, float phase, float motion, float lift, float carry, float lean)
    {
        Color tunic = ElfTunics[variant];
        Color shaded = ElfShades[variant];
        var skin = Color.FromArgb(254, 199, 143);
        var skinShade = Color.FromArgb(209, 125, 85);
        PointF rear = Mix(new PointF(34, 88), Stride(phase + 0.5f, 36, ElfStrideLength, 0.58f, 8, 88), motion);
        PointF front = Mix(new PointF(51, 88), Stride(phase, 48, ElfStrideLength, 0.58f, 10, 88), motion);
        float swing = (float)Math.Cos((phase - 0.055f) * Math.PI * 2) * motion;
        float bob = (float)Math.Cos(phase * Math.PI * 4) * 2.4f * motion + lift * 3;
        Stroke(graphics, Outline, 10, 39, 74 + bob, rear.X, rear.Y);
        Stroke(graphics, TrimDark, 7, 39, 74 + bob, rear.X, rear.Y);
        Stroke(graphics, Outline, 10, 49, 74 + bob, front.X, front.Y);
        Stroke(graphics, TrimLight, 7, 49, 74 + bob, front.X, front.Y);
        Oval(graphics, shaded, Outline, rear.X - 7, rear.Y - 3, 17, 9, 1.3f);
        Oval(graphics, tunic, shaded, front.X - 5, front.Y - 3, 17, 9, 1.3f);

        GraphicsState upper = graphics.Save();
        TiltAt(graphics, 45, 78 + bob, lean);
        graphics.TranslateTransform(0, bob);
        float rearHandX = Mix(Mix(57 - 7 * swing, 65, carry), 68, lift);
        float rearHandY = Mix(Mix(72, 62, carry), 31, lift);
        Stroke(graphics, Outline, 11, 52, 59, 58, Mix(67, 49, lift), rearHandX, rearHandY);
        Stroke(graphics, shaded, 8, 52, 59, 58, Mix(67, 49, lift), rearHandX, rearHandY);
        Oval(graphics, skin, skinShade, rearHandX - 5, rearHandY - 6, 11, 11, 1.3f);
        Blob(graphics, tunic, shaded, 33, 52,
            43, 47, 55, 48, 58, 59,
            60, 65, 63, 73, 64, 78,
            52, 83, 34, 83, 28, 77,
            28, 70, 29, 58, 33, 52);
        Stroke(graphics, Outline, 4, 31, 73, 45, 75, 61, 73);
        Oval(graphics, Color.Gold, Color.Goldenrod, 45, 72, 7, 7, 1);
        Stroke(graphics, TrimLight, 3, 35, 54, 44, 59, 53, 54);

        Blob(graphics, skin, skinShade, 30, 32,
            24, 30, 17, 26, 13, 25,
            15, 36, 19, 43, 29, 45,
            35, 43, 35, 36, 30, 32);
        Blob(graphics, skin, skinShade, 27, 29,
            31, 20, 47, 19, 56, 27,
            60, 31, 60, 37, 64, 40,
            70, 45, 64, 49, 59, 47,
            55, 58, 40, 60, 33, 54,
            27, 48, 24, 36, 27, 29);
        Blob(graphics, tunic, shaded, 22, 26,
            25, 16, 32, 9, 48, 5,
            54, 4, 61, 6, 67, 15,
            54, 11, 54, 22, 60, 27,
            54, 32, 35, 28, 22, 26);
        Stroke(graphics, TrimLight, 5, 23, 28, 39, 26, 57, 28);
        Oval(graphics, Color.Gold, Color.Goldenrod, 61, 12, 9, 9, 1.2f);

        Oval(graphics, Color.Ivory, TrimLight, 37, 34, 9, 8, 0.9f);
        Oval(graphics, Color.Ivory, TrimLight, 51, 33, 8, 8, 0.9f);
        Oval(graphics, Outline, Outline, 43, 37, 3, 4, 0);
        Oval(graphics, Outline, Outline, 56, 36, 3, 4, 0);
        Stroke(graphics, Outline, 2.4f, 36, 31, 46, 36);
        Stroke(graphics, Outline, 2.4f, 51, 35, 59, 30);
        Stroke(graphics, Outline, 1.7f, 43, 50, 50, 46, 57, 48);

        float handX = Mix(Mix(54 + 12 * swing, 71, carry), 74, lift);
        float handY = Mix(Mix(72 - 4 * swing, 64, carry), 36, lift);
        Stroke(graphics, Outline, 11, 34, 58, 44 + 7 * lift, 68 - 15 * lift, handX, handY);
        Stroke(graphics, tunic, 8, 34, 58, 44 + 7 * lift, 68 - 15 * lift, handX, handY);
        Oval(graphics, skin, skinShade, handX - 4, handY - 5, 11, 10, 1.3f);
        graphics.Restore(upper);
    }

    private static void Stroke(Graphics graphics, Color color, float width, params float[] coordinates)
    {
        var points = new PointF[coordinates.Length / 2];
        for (int i = 0; i < points.Length; i++)
            points[i] = new PointF(coordinates[2 * i], coordinates[2 * i + 1]);
        using (var pen = new Pen(color, width))
        {
            pen.StartCap = LineCap.Round;
            pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            graphics.DrawLines(pen, points);
        }
    }

    private static void Blob(Graphics graphics, Color light, Color dark, float x, float y, params float[] curves)
    {
        using (var path = new GraphicsPath())
        {
            for (int i = 0; i < curves.Length; i += 6)
            {
                path.AddBezier(x, y, curves[i], curves[i + 1], curves[i + 2], curves[i + 3], curves[i + 4], curves[i + 5]);
                x = curves[i + 4];
                y = curves[i + 5];
            }
            path.CloseFigure();
            Paint(graphics, path, light, dark, 1.6f);
        }
    }

    private static void Oval(Graphics graphics, Color light, Color dark, float x, float y, int width, int height, float edge)
    {
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(x, y, width, height);
            Paint(graphics, path, light, dark, edge);
        }
    }

    private static void Paint(Graphics graphics, GraphicsPath path, Color light, Color dark, float edge)
    {
        using (var fill = new LinearGradientBrush(path.GetBounds(), light, dark, LinearGradientMode.ForwardDiagonal))
            graphics.FillPath(fill, path);
        if (edge > 0)
        {
            using (var pen = new Pen(Outline, edge) { LineJoin = LineJoin.Round })
                graphics.DrawPath(pen, path);
        }
    }
}
