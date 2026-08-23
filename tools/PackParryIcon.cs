using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

var srcPath = args.Length > 0 ? args[0] : @"C:\Users\andyc\.cursor\projects\c-Projects-Parry\assets\parry-icon-amber-slate-coral.png";
var assets = @"C:\Projects\Parry\Assets";
Directory.CreateDirectory(assets);

using var original = new Bitmap(srcPath);
using var transparent = FloodClearBlack(original);
using var cropped = CropOpaque(transparent);
using var filled = new Bitmap(256, 256, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(filled))
{
    g.CompositingMode = CompositingMode.SourceOver;
    g.CompositingQuality = CompositingQuality.HighQuality;
    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
    g.SmoothingMode = SmoothingMode.HighQuality;
    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    g.Clear(Color.Transparent);
    g.DrawImage(cropped, new Rectangle(0, 0, 256, 256));
}

var pngPath = Path.Combine(assets, "parry.png");
var icoPath = Path.Combine(assets, "parry.ico");
var previewPath = Path.Combine(assets, "parry-icon-amber-slate-coral.png");
filled.Save(pngPath, ImageFormat.Png);
filled.Save(previewPath, ImageFormat.Png);

int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
var images = new List<(int size, byte[] png)>();
foreach (var size in sizes)
{
    using var bmp = Resize(filled, size);
    using var ms = new MemoryStream();
    bmp.Save(ms, ImageFormat.Png);
    images.Add((size, ms.ToArray()));
}

WriteIco(icoPath, images);
Console.WriteLine($"png={new FileInfo(pngPath).Length} ico={new FileInfo(icoPath).Length} crop={cropped.Width}x{cropped.Height}");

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
        byte b = buf[i], g = buf[i + 1], r = buf[i + 2], a = buf[i + 3];
        return a > 0 && r < 24 && g < 24 && b < 24;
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
    Seed(w / 2, 0); Seed(w / 2, h - 1); Seed(0, h / 2); Seed(w - 1, h / 2);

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
    if (maxX < minX) return new Bitmap(src);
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

static Bitmap Resize(Bitmap src, int size)
{
    var dst = new Bitmap(size, size, PixelFormat.Format32bppArgb);
    using var g = Graphics.FromImage(dst);
    g.CompositingMode = CompositingMode.SourceOver;
    g.CompositingQuality = CompositingQuality.HighQuality;
    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
    g.SmoothingMode = SmoothingMode.HighQuality;
    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    g.Clear(Color.Transparent);
    g.DrawImage(src, 0, 0, size, size);
    return dst;
}

static void WriteIco(string path, List<(int size, byte[] png)> images)
{
    using var fs = File.Create(path);
    using var bw = new BinaryWriter(fs);
    bw.Write((ushort)0);
    bw.Write((ushort)1);
    bw.Write((ushort)images.Count);
    var offset = 6 + 16 * images.Count;
    foreach (var (size, png) in images)
    {
        byte dim = (byte)(size >= 256 ? 0 : size);
        bw.Write(dim);
        bw.Write(dim);
        bw.Write((byte)0);
        bw.Write((byte)0);
        bw.Write((ushort)1);
        bw.Write((ushort)32);
        bw.Write(png.Length);
        bw.Write(offset);
        offset += png.Length;
    }
    foreach (var (_, png) in images)
        bw.Write(png);
}
