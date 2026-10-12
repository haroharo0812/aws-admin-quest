using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using AwsQuest.Core.Pixel;

namespace AwsQuest.App.Engine;

public enum FontSize
{
    /// <summary>12px。台詞やタイトル。全角 12 / 半角 6 ドット。</summary>
    Normal,
    /// <summary>10px。コードやラベル。全角 10 / 半角 5 ドット。</summary>
    Small,
}

/// <summary>
/// 384×216 の低解像度キャンバス。ここに描いてから整数倍に拡大して画面へ出す。
/// 文字は ＭＳ ゴシックを「アンチエイリアスなし」で描き、ドット文字にする。
/// </summary>
public sealed class PixelCanvas : IDisposable
{
    public const int W = 384;
    public const int H = 216;

    public Bitmap Buffer { get; }
    public Graphics G { get; }

    private readonly SolidBrush[] _brushes = Palette.Argb.Select(c => new SolidBrush(Color.FromArgb(unchecked((int)c)))).ToArray();
    private readonly Font _normal;
    private readonly Font _small;
    private readonly Dictionary<string, Bitmap> _spriteCache = [];

    public static readonly Color[] Colors = Palette.Argb.Select(c => Color.FromArgb(unchecked((int)c))).ToArray();

    public PixelCanvas()
    {
        // アルファなしの形式にする (GDI の文字描画がアルファ 0 を書いて抜けるのを防ぐ)
        Buffer = new Bitmap(W, H, PixelFormat.Format32bppRgb);
        G = Graphics.FromImage(Buffer);
        G.SmoothingMode = SmoothingMode.None;
        G.InterpolationMode = InterpolationMode.NearestNeighbor;
        G.PixelOffsetMode = PixelOffsetMode.Half;
        G.CompositingQuality = CompositingQuality.HighSpeed;

        _normal = PixelFont(12);
        _small = PixelFont(10);
    }

    /*---------------------------------------------------------------- 図形 */

    public void Clear(int c) => G.Clear(Colors[c]);

    public void Fill(int x, int y, int w, int h, int c)
    {
        if (w <= 0 || h <= 0) return;
        G.FillRectangle(_brushes[c], x, y, w, h);
    }

    public void Pixel(int x, int y, int c) => G.FillRectangle(_brushes[c], x, y, 1, 1);

    public void Rect(int x, int y, int w, int h, int c)
    {
        Fill(x, y, w, 1, c);
        Fill(x, y + h - 1, w, 1, c);
        Fill(x, y, 1, h, c);
        Fill(x + w - 1, y, 1, h, c);
    }

    private readonly Dictionary<(int, int), TextureBrush> _ditherBrushes = [];

    /// <summary>
    /// 網点で一部だけ塗る (ドット絵の半透明表現)。level は 1〜3 (4 分の level を塗る)。
    /// 2×2 の模様をテクスチャとして敷くので、広い範囲でも速い。
    /// </summary>
    public void Dither(int x, int y, int w, int h, int c, int level = 2)
    {
        if (w <= 0 || h <= 0 || level <= 0) return;
        if (level >= 4) { Fill(x, y, w, h, c); return; }
        if (!_ditherBrushes.TryGetValue((c, level), out var brush))
        {
            // 2×2 のベイヤー配列: 0 2 / 3 1
            int[] order = [0, 2, 3, 1];
            var bmp = new Bitmap(2, 2, PixelFormat.Format32bppArgb);
            for (var i = 0; i < 4; i++)
                bmp.SetPixel(i % 2, i / 2, order[i] < level ? Colors[c] : Color.Transparent);
            brush = new TextureBrush(bmp, WrapMode.Tile);
            _ditherBrushes[(c, level)] = brush;
        }
        G.FillRectangle(brush, x, y, w, h);
    }

    /// <summary>ブレゼンハムの直線。dash &gt; 0 なら点線 (offset でアニメーション)。</summary>
    public void Line(int x0, int y0, int x1, int y1, int c, int dash = 0, int offset = 0)
    {
        int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
        int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
        int err = dx + dy, n = 0;
        while (true)
        {
            if (dash <= 0 || ((n + offset) / dash) % 2 == 0) Pixel(x0, y0, c);
            if (x0 == x1 && y0 == y1) break;
            var e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
            n++;
        }
    }

    /// <summary>矢印 (先端に三角)。</summary>
    public void Arrow(int x0, int y0, int x1, int y1, int c, int dash = 0, int offset = 0)
    {
        Line(x0, y0, x1, y1, c, dash, offset);
        var ang = Math.Atan2(y1 - y0, x1 - x0);
        for (var i = 1; i <= 3; i++)
        {
            var bx = x1 - (int)Math.Round(Math.Cos(ang) * i);
            var by = y1 - (int)Math.Round(Math.Sin(ang) * i);
            var px = -Math.Sin(ang) * i;
            var py = Math.Cos(ang) * i;
            Line(bx - (int)Math.Round(px), by - (int)Math.Round(py), bx + (int)Math.Round(px), by + (int)Math.Round(py), c);
        }
    }

    public void Circle(int cx, int cy, int r, int c, bool fill = false)
    {
        for (var y = -r; y <= r; y++)
            for (var x = -r; x <= r; x++)
            {
                var d = x * x + y * y;
                if (fill ? d <= r * r + r : d <= r * r + r && d >= (r - 1) * (r - 1) + (r - 1)) Pixel(cx + x, cy + y, c);
            }
    }

    /// <summary>RPG 風の窓 (二重の枠)。</summary>
    public void Window(int x, int y, int w, int h, int bg = Palette.Navy, int frame = Palette.White)
    {
        Fill(x + 1, y + 1, w - 2, h - 2, bg);
        Rect(x, y, w, h, Palette.Black);
        Rect(x + 1, y + 1, w - 2, h - 2, frame);
        Rect(x + 2, y + 2, w - 4, h - 4, Palette.Black);
    }

    /// <summary>OS 風の小窓 (タイトルバー付き)。</summary>
    public void AppWindow(int x, int y, int w, int h, string title, int bar = Palette.Sky, int body = Palette.White)
    {
        Fill(x, y, w, h, body);
        Rect(x, y, w, h, Palette.Black);
        Fill(x + 1, y + 1, w - 2, 11, bar);
        Text(Ellipsis(title, w - 22, FontSize.Small), x + 3, y + 2, Palette.White, FontSize.Small);
        Fill(x + w - 10, y + 3, 7, 7, Palette.Red);
    }

    public void Bar(int x, int y, int w, int h, double ratio, int fg, int bg = Palette.Slate)
    {
        Fill(x, y, w, h, bg);
        Fill(x, y, (int)Math.Round(w * Math.Clamp(ratio, 0, 1)), h, fg);
    }

    /*---------------------------------------------------------------- 文字 */

    public static int CharWidth(char ch, FontSize size)
    {
        var full = size == FontSize.Normal ? 12 : 10;
        return IsHalfWidth(ch) ? full / 2 : full;
    }

    public static bool IsHalfWidth(char ch) =>
        ch < 0x80 || (ch >= '｡' && ch <= 'ﾟ');

    public static int Measure(string s, FontSize size = FontSize.Normal) => s.Sum(ch => CharWidth(ch, size));

    public static int LineHeight(FontSize size) => size == FontSize.Normal ? 14 : 11;

    /// <summary>幅に収まらない分を … で切る。</summary>
    public static string Ellipsis(string s, int width, FontSize size)
    {
        if (Measure(s, size) <= width) return s;
        var w = CharWidth('…', size);
        var sb = new System.Text.StringBuilder();
        foreach (var ch in s)
        {
            if (w + CharWidth(ch, size) > width) break;
            w += CharWidth(ch, size);
            sb.Append(ch);
        }
        return sb + "…";
    }

    /// <summary>
    /// 幅で折り返す。行頭に来てはいけない句読点・閉じ括弧はぶら下げる。
    /// 英数字の単語は途中で切らない (長すぎる単語だけは切る)。
    /// </summary>
    public static List<string> Wrap(string text, int width, FontSize size = FontSize.Normal)
    {
        const string noStart = "、。，．・：；？！ー）」』】〉》”’,.)]}:;!?…";
        const string noEnd = "（「『【〈《([{";
        var lines = new List<string>();
        foreach (var para in text.Split('\n'))
        {
            var line = new System.Text.StringBuilder();
            var w = 0;
            var i = 0;
            while (i < para.Length)
            {
                // 英数字の塊は 1 単語として扱う
                var j = i;
                if (IsWordChar(para[i]))
                    while (j < para.Length && IsWordChar(para[j])) j++;
                else
                    j = i + 1;
                var word = para[i..j];
                var ww = Measure(word, size);

                if (w + ww > width && line.Length > 0 && !(word.Length == 1 && noStart.Contains(word[0])))
                {
                    // 行末に開き括弧が残るなら、それごと次の行へ送る
                    var carry = "";
                    while (line.Length > 1 && noEnd.Contains(line[^1]))
                    {
                        carry = line[^1] + carry;
                        line.Length--;
                    }
                    lines.Add(line.ToString().TrimEnd());
                    line.Clear().Append(carry);
                    w = Measure(carry, size);
                    if (word == " ") { i = j; continue; }
                }

                if (ww > width)
                {
                    // 1 単語が 1 行より長い: 文字単位で切る
                    foreach (var ch in word)
                    {
                        if (w + CharWidth(ch, size) > width && line.Length > 0)
                        {
                            lines.Add(line.ToString());
                            line.Clear();
                            w = 0;
                        }
                        line.Append(ch);
                        w += CharWidth(ch, size);
                    }
                }
                else
                {
                    line.Append(word);
                    w += ww;
                }
                i = j;
            }
            lines.Add(line.ToString().TrimEnd());
        }
        return lines;
    }

    private static bool IsWordChar(char c) => c < 0x80 && (char.IsLetterOrDigit(c) || c is '_' or '.' or '-' or '\\' or '/' or '@' or '%' or '+' or '#');

    public void Text(string s, int x, int y, int c, FontSize size = FontSize.Normal)
    {
        if (string.IsNullOrEmpty(s)) return;
        TextRenderer.DrawText(G, s, size == FontSize.Normal ? _normal : _small, new Point(x, y), Colors[c],
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoClipping);
    }

    /// <summary>1 ドットの影付き文字。</summary>
    public void TextShadow(string s, int x, int y, int c, FontSize size = FontSize.Normal, int shadow = Palette.Black)
    {
        Text(s, x + 1, y + 1, shadow, size);
        Text(s, x, y, c, size);
    }

    public void TextCenter(string s, int cx, int y, int c, FontSize size = FontSize.Normal, bool shadow = false)
    {
        var x = cx - Measure(s, size) / 2;
        if (shadow) TextShadow(s, x, y, c, size);
        else Text(s, x, y, c, size);
    }

    /// <summary>背景付きのラベル。</summary>
    public void Label(string s, int x, int y, int fg = Palette.White, int bg = Palette.Navy, FontSize size = FontSize.Small)
    {
        var w = Measure(s, size);
        Fill(x - 2, y - 1, w + 4, LineHeight(size), bg);
        Text(s, x, y, fg, size);
    }

    public void LabelCenter(string s, int cx, int y, int fg = Palette.White, int bg = Palette.Navy, FontSize size = FontSize.Small) =>
        Label(s, cx - Measure(s, size) / 2, y, fg, bg, size);

    /// <summary>12px の文字を scale 倍に拡大して描く (タイトル用の大きなドット文字)。</summary>
    public void BigText(string s, int x, int y, int c, int scale, int shadow = -1)
    {
        var w = Math.Max(1, Measure(s));
        using var tmp = new Bitmap(w, 14, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(tmp))
        {
            g.Clear(Color.Magenta);
            TextRenderer.DrawText(g, s, _normal, new Point(0, 0), Colors[c],
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
        tmp.MakeTransparent(Color.Magenta);
        if (shadow >= 0)
        {
            using var sh = Recolor(tmp, Colors[shadow]);
            G.DrawImage(sh, new Rectangle(x + scale, y + scale, w * scale, 14 * scale));
        }
        G.DrawImage(tmp, new Rectangle(x, y, w * scale, 14 * scale));
    }

    private static Bitmap Recolor(Bitmap src, Color c)
    {
        var b = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
        for (var y = 0; y < src.Height; y++)
            for (var x = 0; x < src.Width; x++)
                if (src.GetPixel(x, y).A > 0) b.SetPixel(x, y, c);
        return b;
    }

    /*---------------------------------------------------------------- ドット絵 */

    /// <summary>
    /// ドット絵を描く。remap は "56" のように「元の色番号→新しい色番号」を 2 文字ずつ並べたもの
    /// (同じ絵を色違いで使う)。
    /// </summary>
    public void Sprite(string name, int x, int y, int scale = 1, bool flip = false, string? remap = null)
    {
        var key = $"{name}|{flip}|{remap}";
        if (!_spriteCache.TryGetValue(key, out var bmp))
        {
            bmp = ToBitmap(SpriteBank.Get(name), flip, remap);
            _spriteCache[key] = bmp;
        }
        G.DrawImage(bmp, new Rectangle(x, y, bmp.Width * scale, bmp.Height * scale));
    }

    public static (int W, int H) SpriteSize(string name)
    {
        var s = SpriteBank.Get(name);
        return (s.Width, s.Height);
    }

    public static Bitmap ToBitmap(Sprite s, bool flip = false, string? remap = null)
    {
        var map = Enumerable.Range(0, 16).ToArray();
        if (remap is not null)
            for (var i = 0; i + 1 < remap.Length; i += 2)
                map[Palette.IndexOf(remap[i])] = Palette.IndexOf(remap[i + 1]);

        var bmp = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppArgb);
        for (var y = 0; y < s.Height; y++)
            for (var x = 0; x < s.Width; x++)
            {
                var p = s[x, y];
                if (p < 0) continue;
                bmp.SetPixel(flip ? s.Width - 1 - x : x, y, Colors[map[p]]);
            }
        return bmp;
    }

    /*---------------------------------------------------------------- フォント */

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private sealed class LogFont
    {
        public int lfHeight;
        public int lfWidth;
        public int lfEscapement;
        public int lfOrientation;
        public int lfWeight;
        public byte lfItalic;
        public byte lfUnderline;
        public byte lfStrikeOut;
        public byte lfCharSet;
        public byte lfOutPrecision;
        public byte lfClipPrecision;
        public byte lfQuality;
        public byte lfPitchAndFamily;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string lfFaceName = "";
    }

    /// <summary>アンチエイリアスなし (NONANTIALIASED_QUALITY) の等幅ゴシック。</summary>
    private static Font PixelFont(int px)
    {
        string[] faces = ["ＭＳ ゴシック", "MS Gothic", "BIZ UDゴシック"];
        using var probe = new System.Drawing.Text.InstalledFontCollection();
        var face = faces.FirstOrDefault(f => probe.Families.Any(x => x.Name == f)) ?? FontFamily.GenericMonospace.Name;
        var lf = new LogFont
        {
            lfHeight = -px,
            lfWeight = 400,
            lfCharSet = 128,   // SHIFTJIS_CHARSET
            lfQuality = 3,     // NONANTIALIASED_QUALITY
            lfPitchAndFamily = 1, // FIXED_PITCH
            lfFaceName = face,
        };
        return Font.FromLogFont(lf);
    }

    public void Dispose()
    {
        foreach (var b in _spriteCache.Values) b.Dispose();
        foreach (var b in _brushes) b.Dispose();
        foreach (var b in _ditherBrushes.Values) b.Dispose();
        _normal.Dispose();
        _small.Dispose();
        G.Dispose();
        Buffer.Dispose();
    }
}
