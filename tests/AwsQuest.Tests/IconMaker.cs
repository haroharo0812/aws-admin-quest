using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using AwsQuest.App.Engine;
using AwsQuest.Core.Pixel;

namespace AwsQuest.Tests;

/// <summary>主人公のドット絵から app.ico (16/32/48/256) を作る。</summary>
public static class IconMaker
{
    public static void Write(string path)
    {
        int[] sizes = [16, 32, 48, 256];
        var pngs = sizes.Select(Png).ToList();
        using var fs = File.Create(path);
        using var w = new BinaryWriter(fs);
        w.Write((short)0);
        w.Write((short)1);
        w.Write((short)sizes.Length);
        var offset = 6 + 16 * sizes.Length;
        for (var i = 0; i < sizes.Length; i++)
        {
            w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
            w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
            w.Write((byte)0);
            w.Write((byte)0);
            w.Write((short)1);
            w.Write((short)32);
            w.Write(pngs[i].Length);
            w.Write(offset);
            offset += pngs[i].Length;
        }
        foreach (var p in pngs) w.Write(p);
    }

    public static byte[] Png(int size)
    {
        using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.Clear(Color.Transparent);
            var r = Math.Max(1, size / 8);
            using var bg = new SolidBrush(PixelCanvas.Colors[Palette.Navy]);
            using var frame = new SolidBrush(PixelCanvas.Colors[Palette.Orange]);
            g.FillRectangle(frame, r / 2, 0, size - r, size);
            g.FillRectangle(frame, 0, r / 2, size, size - r);
            var b = Math.Max(1, size / 16);
            g.FillRectangle(bg, r / 2 + b, b, size - r - 2 * b, size - 2 * b);
            g.FillRectangle(bg, b, r / 2 + b, size - 2 * b, size - r - 2 * b);

            using var hero = PixelCanvas.ToBitmap(SpriteBank.Get("cloud"));
            var scale = Math.Max(1, (size - 2 * b) * 7 / 8 / hero.Width);
            var hw = hero.Width * scale;
            var hh = hero.Height * scale;
            g.DrawImage(hero, new Rectangle((size - hw) / 2, size - b - hh - size / 8, hw, hh));

            if (size >= 32)
            {
                using var gear = PixelCanvas.ToBitmap(SpriteBank.Get("eye"));
                var gs = Math.Max(1, size / 32);
                g.DrawImage(gear, new Rectangle(size - b - 12 * gs - gs, b + gs, 12 * gs, 8 * gs));
            }
        }
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }
}
