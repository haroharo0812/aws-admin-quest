using AwsQuest.App.Engine;
using AwsQuest.Core.Official;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Art;

/// <summary>アニメーションが参照するもの (公式情報の値)。</summary>
public sealed record ArtContext(FactBook Facts)
{
    /// <summary>事実の値 (反映済みならその値)。</summary>
    public string V(string key) => Facts.Value(key);
}

/// <summary>
/// ステージの各コマのアニメーション。Scene 名ごとに 1 つの描画関数を持ち、
/// t (その場面に入ってからの秒数) だけで絵が決まる (= 何度描いても同じ絵になる)。
/// 描いてよい範囲は y = <see cref="Top"/>〜<see cref="Bottom"/> (上は見出し帯、下は会話窓)。
/// 多くのコマは同じ「基盤の構成図」(<see cref="Topo"/>) を、強調する場所と流す通信を変えて描く。
/// </summary>
public static partial class StageArt
{
    public const int Top = 14;
    public const int Bottom = 146;
    public const int AreaH = Bottom - Top;

    private delegate void Painter(PixelCanvas c, double t, ArtContext x);

    private static readonly Dictionary<string, Painter> Painters = [];

    static StageArt()
    {
        RegisterOps();
        RegisterBuild();
    }

    public static bool Has(string scene) => Painters.ContainsKey(scene);

    public static IEnumerable<string> SceneNames => Painters.Keys;

    public static void Draw(string scene, PixelCanvas c, double t, ArtContext x)
    {
        if (Painters.TryGetValue(scene, out var p)) p(c, t, x);
        else
        {
            Bg(c, Black);
            c.TextCenter($"(未定義の場面 {scene})", 192, 70, Red);
        }
    }

    /*================================================================ 共通の小道具 */

    private static double P(double t, double start, double dur) => Math.Clamp((t - start) / dur, 0, 1);

    private static int L(int a, int b, double p) => a + (int)Math.Round((b - a) * p);

    private static bool Blink(double t, double hz = 2) => (int)(t * hz * 2) % 2 == 0;

    private static void Bg(PixelCanvas c, int color) => c.Fill(0, Top, PixelCanvas.W, AreaH, color);

    private static void Grid(PixelCanvas c, int bg, int line, int step = 12)
    {
        Bg(c, bg);
        for (var x = 0; x < PixelCanvas.W; x += step) c.Fill(x, Top, 1, AreaH, line);
        for (var y = Top; y < Bottom; y += step) c.Fill(0, y, PixelCanvas.W, 1, line);
    }

    private static int Bob(double t, double speed = 3) => (int)(Math.Sin(t * speed * Math.PI) * 1.5);

    private static void Check(PixelCanvas c, int x, int y, int color = Green)
    {
        c.Line(x, y + 3, x + 2, y + 5, color);
        c.Line(x + 2, y + 5, x + 7, y, color);
        c.Line(x, y + 4, x + 2, y + 6, color);
        c.Line(x + 2, y + 6, x + 7, y + 1, color);
    }

    private static void Cross(PixelCanvas c, int x, int y, int size = 7, int color = Red)
    {
        c.Line(x, y, x + size, y + size, color);
        c.Line(x + 1, y, x + size + 1, y + size, color);
        c.Line(x + size, y, x, y + size, color);
        c.Line(x + size + 1, y, x + 1, y + size, color);
    }

    private static void Bubble(PixelCanvas c, int x, int y, string text, int tailX, int tailY, FontSize size = FontSize.Small)
    {
        var lines = text.Split('\n');
        var w = lines.Max(l => PixelCanvas.Measure(l, size)) + 8;
        var lh = PixelCanvas.LineHeight(size);
        var h = lines.Length * lh + 6;
        c.Line(tailX, tailY, x + w / 2 - 3, y + h - 1, Black);
        c.Line(tailX + 1, tailY, x + w / 2 + 3, y + h - 1, Black);
        c.Fill(x, y, w, h, White);
        c.Rect(x, y, w, h, Black);
        for (var i = 0; i < lines.Length; i++) c.Text(lines[i], x + 4, y + 3 + i * lh, Black, size);
    }

    /// <summary>名前付きの箱。</summary>
    private static void Block(PixelCanvas c, int x, int y, int w, int h, string text, int bg, int fg = White, int border = Black, FontSize size = FontSize.Small)
    {
        c.Fill(x, y, w, h, bg);
        c.Rect(x, y, w, h, border);
        c.Fill(x + 1, y + h - 2, w - 2, 1, Black);
        if (text.Length > 0)
            c.TextCenter(PixelCanvas.Ellipsis(text, w - 4, size), x + w / 2, y + (h - PixelCanvas.LineHeight(size)) / 2 + 1, fg, size);
    }

    /// <summary>端末風の黒い窓に、行を上から並べる (はみ出す分は … で切る)。</summary>
    private static void Terminal(PixelCanvas c, int x0, int y0, int w, int h, string title, IReadOnlyList<(string Text, int Color)> lines, int shown = int.MaxValue)
    {
        c.AppWindow(x0, y0, w, h, title, Slate, Black);
        var max = (h - 16) / 10;
        var visible = lines.Take(Math.Min(shown, lines.Count)).ToList();
        var first = Math.Max(0, visible.Count - max);
        for (var i = first; i < visible.Count; i++)
            c.Text(PixelCanvas.Ellipsis(visible[i].Text, w - 10, FontSize.Small), x0 + 5, y0 + 15 + (i - first) * 10, visible[i].Color, FontSize.Small);
    }

    /// <summary>時間とともに 1 行ずつ出る端末。</summary>
    private static void TypedTerminal(PixelCanvas c, double t, int x0, int y0, int w, int h, string title, IReadOnlyList<(string Text, int Color)> lines, double perLine = 0.45) =>
        Terminal(c, x0, y0, w, h, title, lines, 1 + (int)(t / perLine));

    /// <summary>「想定」「公式」などの小さな札。</summary>
    private static void Tag(PixelCanvas c, string text, int x, int y, bool official)
    {
        c.Label(text, x, y, Black, official ? Green : Lavender);
    }

    /// <summary>白い紙の書類 (題名 + 行)。</summary>
    private static void Paper(PixelCanvas c, int x, int y, int w, int h, string title, IReadOnlyList<string> lines, int titleColor = Navy)
    {
        c.Fill(x + 3, y + 3, w, h, Black);
        c.Fill(x, y, w, h, White);
        c.Rect(x, y, w, h, Slate);
        c.Text(PixelCanvas.Ellipsis(title, w - 8, FontSize.Small), x + 4, y + 3, titleColor, FontSize.Small);
        c.Fill(x + 4, y + 14, w - 8, 1, Silver);
        for (var i = 0; i < lines.Count && 17 + i * 11 < h - 8; i++)
            c.Text(PixelCanvas.Ellipsis(lines[i], w - 8, FontSize.Small), x + 4, y + 17 + i * 11, Black, FontSize.Small);
    }

    /// <summary>表 (1 行目は見出し)。各列の幅を指定。</summary>
    private static void Table(PixelCanvas c, int x, int y, int[] widths, IReadOnlyList<string[]> rows, int head = Navy, int body = Black, int highlightRow = -1)
    {
        var rh = 12;
        var w = widths.Sum();
        for (var r = 0; r < rows.Count; r++)
        {
            var yy = y + r * rh;
            c.Fill(x, yy, w, rh, r == 0 ? head : r == highlightRow ? Plum : body);
            var xx = x;
            for (var k = 0; k < widths.Length && k < rows[r].Length; k++)
            {
                c.Text(PixelCanvas.Ellipsis(rows[r][k], widths[k] - 4, FontSize.Small), xx + 3, yy + 1, r == 0 ? Yellow : White, FontSize.Small);
                xx += widths[k];
                if (k + 1 < widths.Length) c.Fill(xx - 1, yy, 1, rh, Slate);
            }
            c.Fill(x, yy + rh - 1, w, 1, Slate);
        }
        c.Rect(x, y, w, rows.Count * rh, Silver);
    }

    /// <summary>人物 2 人の会話の場 (事務所)。</summary>
    private static void Office(PixelCanvas c, double t, string left, string right, bool flipRight = true)
    {
        Bg(c, Navy);
        c.Fill(0, Top, PixelCanvas.W, 60, Brown);
        c.Dither(0, Top, PixelCanvas.W, 60, Peach, 1);
        for (var i = 0; i < 4; i++) c.Fill(20 + i * 96, 26, 60, 30, Sky);
        for (var i = 0; i < 4; i++) c.Dither(20 + i * 96, 26, 60, 30, White, 1);
        c.Fill(0, 74, PixelCanvas.W, 4, Black);
        c.Fill(0, 78, PixelCanvas.W, 68, Slate);
        c.Dither(0, 78, PixelCanvas.W, 68, Silver, 1);
        c.Fill(150, 92, 84, 6, Brown);
        c.Sprite("pc", 176, 76, 2);
        c.Sprite(left, 70, 82 + Bob(t, 1), 3);
        c.Sprite(right, 268, 82 + Bob(t + 0.5, 1), 3, flipRight);
    }

    /// <summary>メトリクスのグラフ。values は 0〜1 の値 (null = 欠け)、threshold も 0〜1。</summary>
    private static void Chart(PixelCanvas c, int x, int y, int w, int h, IReadOnlyList<double?> values, double threshold, int shown, int line = Green, string title = "")
    {
        c.Fill(x, y, w, h, Black);
        c.Rect(x, y, w, h, Slate);
        for (var gy = y + h / 4; gy < y + h; gy += h / 4) c.Line(x + 1, gy, x + w - 2, gy, Navy, 2);
        var ty = y + h - 2 - (int)(threshold * (h - 4));
        c.Line(x + 1, ty, x + w - 2, ty, Red, 3);
        if (title.Length > 0) c.Text(title, x + 3, y + 2, Silver, FontSize.Small);
        var n = values.Count;
        var step = (w - 6) / (double)Math.Max(1, n - 1);
        (int X, int Y)? prev = null;
        for (var i = 0; i < Math.Min(shown, n); i++)
        {
            var px = x + 3 + (int)(i * step);
            if (values[i] is not { } v)
            {
                c.Text("-", px - 2, y + h - 12, Slate, FontSize.Small);
                prev = null;
                continue;
            }
            var py = y + h - 2 - (int)(v * (h - 4));
            if (prev is { } p) c.Line(p.X, p.Y, px, py, line);
            c.Fill(px - 1, py - 1, 3, 3, v > threshold ? Red : line);
            prev = (px, py);
        }
    }

    /// <summary>雲 (インターネット)。</summary>
    private static void Cloud(PixelCanvas c, int x, int y, int scale = 3) => c.Sprite("cloud", x, y, scale);

    /// <summary>a → b の線の上を動く小さな四角 (通信)。</summary>
    private static void Packet(PixelCanvas c, int x0, int y0, int x1, int y1, double p, int color, int size = 4)
    {
        var x = L(x0, x1, p);
        var y = L(y0, y1, p);
        c.Fill(x - size / 2, y - size / 2, size, size, color);
        c.Rect(x - size / 2 - 1, y - size / 2 - 1, size + 2, size + 2, Black);
    }

    /// <summary>折れ線の道のりを、周期 period 秒でたどる通信。</summary>
    private static void Flow(PixelCanvas c, double t, IReadOnlyList<(int X, int Y)> path, int color, double period = 3, double offset = 0)
    {
        if (path.Count < 2) return;
        var lens = new double[path.Count - 1];
        for (var i = 0; i < lens.Length; i++) lens[i] = Math.Sqrt(Math.Pow(path[i + 1].X - path[i].X, 2) + Math.Pow(path[i + 1].Y - path[i].Y, 2));
        var total = lens.Sum();
        var d = ((t + offset) % period) / period * total;
        for (var i = 0; i < lens.Length; i++)
        {
            if (d <= lens[i] || i == lens.Length - 1)
            {
                Packet(c, path[i].X, path[i].Y, path[i + 1].X, path[i + 1].Y, lens[i] == 0 ? 1 : Math.Min(1, d / lens[i]), color);
                return;
            }
            d -= lens[i];
        }
    }

    /// <summary>道のりの線 (点線)。</summary>
    private static void PathLine(PixelCanvas c, double t, IReadOnlyList<(int X, int Y)> path, int color)
    {
        for (var i = 0; i + 1 < path.Count; i++) c.Line(path[i].X, path[i].Y, path[i + 1].X, path[i + 1].Y, color, 3, (int)(t * 8));
    }
}
