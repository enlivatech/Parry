using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

var shotPath = @"C:\Users\andyc\.cursor\projects\c-Projects-Parry\assets\c__Users_andyc_AppData_Roaming_Cursor_User_workspaceStorage_f26318490bf1c9b174832a14e1f1ae97_images_PixPin_2026-08-23_22-58-41-c9ca112f-ac5f-4f47-bc6e-08fd4af9dd20.png";
var iconPath = @"C:\Projects\Parry\Assets\parry.png";
var outPath = @"C:\Projects\Parry\Assets\parry-promo.png";

using var shot = new Bitmap(shotPath);
using var iconRaw = new Bitmap(iconPath);
using var icon = CropOpaque(FloodClearBlack(iconRaw));

int windowBottom = FindWindowBottom(shot);
int zoneTop = windowBottom;
int zoneH = shot.Height - windowBottom;
if (zoneH < 80)
    zoneH = 80;

using var canvas = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(canvas))
{
    g.SmoothingMode = SmoothingMode.HighQuality;
    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    g.DrawImage(shot, 0, 0, shot.Width, shot.Height);

    int iconSize = 36;
    using var font = new Font("Segoe UI Semibold", 15f, FontStyle.Regular, GraphicsUnit.Pixel);
    var name = "Parry";
    var format = StringFormat.GenericTypographic;
    format.Alignment = StringAlignment.Center;
    var textSize = g.MeasureString(name, font, int.MaxValue, format);
    int gap = 6;
    int lockupW = Math.Max(iconSize, (int)Math.Ceiling(textSize.Width));
    int lockupH = iconSize + gap + (int)Math.Ceiling(textSize.Height);
    int x = (canvas.Width - lockupW) / 2;
    int y = zoneTop + Math.Max(0, (zoneH - lockupH) / 2);

    g.DrawImage(icon, new Rectangle(x + (lockupW - iconSize) / 2, y, iconSize, iconSize));
    using var brush = new SolidBrush(Color.FromArgb(245, 245, 247));
    var textRect = new RectangleF(x, y + iconSize + gap, lockupW, textSize.Height + 4);
    g.DrawString(name, font, brush, textRect, format);
}

canvas.Save(outPath, ImageFormat.Png);
Console.WriteLine($"wrote {outPath} {canvas.Width}x{canvas.Height} windowBottom={windowBottom} zoneH={zoneH}");

static int FindWindowBottom(Bitmap shot)
{
    int cx0 = shot.Width / 4;
    int cx1 = shot.Width * 3 / 4;
    int lastLight = 0;
    for (int y = 0; y < shot.Height; y++)
    {
        int light = 0;
        for (int x = cx0; x < cx1; x += 4)
        {
            var c = shot.GetPixel(x, y);
            if (c.R > 200 && c.G > 200 && c.B > 200)
                light++;
        }
        if (light > 8)
            lastLight = y;
    }
    return Math.Min(shot.Height - 8, lastLight + 8);
}

static Bitmap FloodClearBlack(Bitmap src)
{
    var dst = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
    using (var g = Graphics.FromImage(dst))
        g.DrawImage(src, 0, 0, src.Width, src.Height);

    var data = dst.LockBits(new Rectangle(0, 0, dst.Width, dst.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
    int stride = data.Stride;
    int w = dst.Width, h = dst.Height;
    var buf = new byte[Math.Abs(stride) * h];
    System.Runtime.InteropServices.Marshal.Copy(data.Scan0, buf, 0, buf.Length);

    bool IsBg(int x, int y)
    {
        int i = y * stride + x * 4;
        byte b = buf[i], gch = buf[i + 1], r = buf[i + 2], a = buf[i + 3];
        return a > 0 && r < 24 && gch < 24 && b < 24;
    }

    void Clear(int x, int y)
    {
        int i = y * stride + x * 4;
        buf[i] = 0; buf[i + 1] = 0; buf[i + 2] = 0; buf[i + 3] = 0;
    }

    var stack = new Stack<(int x, int y)>();
    void Seed(int x, int y)
    {
        if (x >= 0 && y >= 0 && x < w && y < h && IsBg(x, y))
            stack.Push((x, y));
    }

    Seed(0, 0); Seed(w - 1, 0); Seed(0, h - 1); Seed(w - 1, h - 1);
    while (stack.Count > 0)
    {
        var (x, y) = stack.Pop();
        if (x < 0 || y < 0 || x >= w || y >= h) continue;
        if (!IsBg(x, y)) continue;
        Clear(x, y);
        Seed(x + 1, y); Seed(x - 1, y); Seed(x, y + 1); Seed(x, y - 1);
    }

    System.Runtime.InteropServices.Marshal.Copy(buf, 0, data.Scan0, buf.Length);
    dst.UnlockBits(data);
    return dst;
}

static Bitmap CropOpaque(Bitmap src)
{
    int minX = src.Width, minY = src.Height, maxX = -1, maxY = -1;
    for (int y = 0; y < src.Height; y++)
    {
        for (int x = 0; x < src.Width; x++)
        {
            if (src.GetPixel(x, y).A < 12) continue;
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
        }
    }
    int side = Math.Max(maxX - minX + 1, maxY - minY + 1);
    int cx = (minX + maxX) / 2;
    int cy = (minY + maxY) / 2;
    int left = Math.Clamp(cx - side / 2, 0, src.Width - side);
    int top = Math.Clamp(cy - side / 2, 0, src.Height - side);
    var crop = new Bitmap(side, side, PixelFormat.Format32bppArgb);
    using var g = Graphics.FromImage(crop);
    g.CompositingMode = CompositingMode.SourceCopy;
    g.DrawImage(src, new Rectangle(0, 0, side, side), new Rectangle(left, top, side, side), GraphicsUnit.Pixel);
    return crop;
}
