using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

internal sealed class TreePresents : IDisposable
{
    private readonly Point[][] outlines =
    {
        Points(7,190, 17,188, 22,183, 31,183, 38,187, 50,192, 51,207, 47,210, 47,221, 22,227, 8,218),
        Points(45,208, 50,206, 56,206, 60,205, 66,206, 70,207, 75,210, 75,230, 56,235, 46,227),
        Points(139,185, 146,184, 152,181, 160,182, 172,186, 172,193, 170,194, 170,225, 150,228, 139,222)
    };
    private readonly Bitmap[] images = new Bitmap[3];
    private readonly Rectangle[] bounds = new Rectangle[3];
    private readonly Region cutouts = new Region();

    public TreePresents()
    {
        cutouts.MakeEmpty();
        using (var original = TreeArtwork.Load("imgTree"))
        {
            // The red box sits in front of the yellow one in the original artwork.
            for (int index = outlines.Length - 1; index >= 0; index--)
            {
                using (var path = new GraphicsPath())
                {
                    path.AddPolygon(outlines[index]);
                    bounds[index] = Rectangle.Ceiling(path.GetBounds());
                    using (var region = new Region(path))
                    {
                        if (index == 0)
                            region.Exclude(cutouts);
                        cutouts.Union(path);
                        images[index] = new Bitmap(bounds[index].Width, bounds[index].Height, PixelFormat.Format32bppPArgb);
                        using (var graphics = Graphics.FromImage(images[index]))
                        {
                            graphics.TranslateTransform(-bounds[index].X, -bounds[index].Y);
                            graphics.SetClip(region, CombineMode.Replace);
                            graphics.DrawImageUnscaled(original, 0, 0);
                        }
                    }
                }
            }
        }
        using (var edge = new Pen(Color.Black, 3))
        {
            foreach (var outline in outlines)
            {
                using (var path = new GraphicsPath())
                {
                    path.AddPolygon(outline);
                    path.Widen(edge);
                    cutouts.Union(path);
                }
            }
        }
    }

    public int Nearest(bool fromLeft)
    {
        return fromLeft ? 1 : 2;
    }

    public PointF Position(int index)
    {
        Rectangle box = bounds[index];
        return new PointF(box.Left + box.Width / 2f, box.Top + box.Height / 2f);
    }

    public void DrawTree(Graphics graphics, Bitmap tree)
    {
        GraphicsState state = graphics.Save();
        graphics.SetClip(new Rectangle(0, 0, TreeArtwork.Width, 227), CombineMode.Intersect);
        graphics.SetClip(cutouts, CombineMode.Exclude);
        graphics.DrawImageUnscaled(tree, 0, 0);
        graphics.Restore(state);
    }

    public void DrawGround(Graphics graphics, int exceptIndex)
    {
        for (int index = 0; index < images.Length; index++)
        {
            if (index != exceptIndex)
                graphics.DrawImageUnscaled(images[index], bounds[index].Location);
        }
    }

    public void DrawCarried(Graphics graphics, int index, PointF center, float tilt, float scale, float alpha)
    {
        Bitmap image = images[index];
        GraphicsState state = graphics.Save();
        graphics.TranslateTransform(center.X, center.Y);
        graphics.RotateTransform(tilt);
        graphics.ScaleTransform(scale, scale);
        using (var attributes = new ImageAttributes())
        {
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = alpha });
            graphics.DrawImage(image, new Rectangle(-image.Width / 2, -image.Height / 2, image.Width, image.Height),
                0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
        }
        graphics.Restore(state);
    }

    private static Point[] Points(params int[] coordinates)
    {
        var points = new Point[coordinates.Length / 2];
        for (int index = 0; index < points.Length; index++)
            points[index] = new Point(coordinates[2 * index], coordinates[2 * index + 1]);
        return points;
    }

    public void Dispose()
    {
        cutouts.Dispose();
        foreach (var image in images)
            image.Dispose();
    }
}
