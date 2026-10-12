using AwsQuest.Core.Content;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Engine;

/// <summary>画面をまたいで使う部品 (会話窓・見出し帯など)。</summary>
public static class Ui
{
    public const int DialogY = 150;
    public const int DialogTextWidth = 356;
    public const int DialogMaxLines = 3;

    public static int SpeakerColor(string speaker) => speaker switch
    {
        "先輩" => Orange,
        "あなた" => White,
        "CloudWatch" => Pink,
        "部長" => Yellow,
        "監査担当" => Lavender,
        _ => Sky,
    };

    public static int PhaseColor(Phase p) => p switch
    {
        Phase.Arrival => Yellow,
        Phase.Operate => Green,
        Phase.Build => Sky,
        _ => Pink,
    };

    /// <summary>下の会話窓。typed 文字まで表示する。全部出たら ▼ を点滅させる。</summary>
    public static void Dialog(PixelCanvas c, string speaker, string text, int typed, double time, bool showArrow = true, int frame = White)
    {
        c.Window(4, DialogY, 376, 64, Navy, frame);
        if (speaker.Length > 0)
        {
            var w = PixelCanvas.Measure(speaker) + 12;
            c.Fill(12, DialogY - 8, w, 14, Black);
            c.Rect(12, DialogY - 8, w, 14, frame);
            c.Text(speaker, 18, DialogY - 7, SpeakerColor(speaker));
        }
        var lines = PixelCanvas.Wrap(text, DialogTextWidth);
        var left = typed;
        for (var i = 0; i < lines.Count && i < DialogMaxLines; i++)
        {
            if (left <= 0) break;
            var s = lines[i].Length <= left ? lines[i] : lines[i][..left];
            left -= lines[i].Length;
            c.Text(s, 14, DialogY + 9 + i * 15, White);
        }
        if (showArrow && typed >= text.Length && (int)(time * 3) % 2 == 0)
        {
            c.Fill(364, DialogY + 52, 7, 1, Yellow);
            c.Fill(365, DialogY + 53, 5, 1, Yellow);
            c.Fill(366, DialogY + 54, 3, 1, Yellow);
            c.Fill(367, DialogY + 55, 1, 1, Yellow);
        }
    }

    /// <summary>上の見出し帯。</summary>
    public static void Hud(PixelCanvas c, string left, string right, int accent = Yellow)
    {
        c.Fill(0, 0, PixelCanvas.W, 13, Black);
        c.Fill(0, 13, PixelCanvas.W, 1, accent);
        c.Text(left, 4, 1, White);
        if (right.Length > 0) c.Text(right, PixelCanvas.W - 4 - PixelCanvas.Measure(right), 1, accent);
    }

    /// <summary>メニューの ▶ カーソル。</summary>
    public static void Pointer(PixelCanvas c, int x, int y, double time, int color = Yellow)
    {
        var dx = (int)(time * 4) % 2;
        for (var i = 0; i < 4; i++) c.Fill(x + dx + i, y + i, 1, 9 - i * 2, color);
    }

    public static void Stars(PixelCanvas c, int x, int y, int count, int max = 3)
    {
        for (var i = 0; i < max; i++)
            c.Sprite("star", x + i * 9, y, 1, false, i < count ? null : "a5");
    }

    /// <summary>操作説明 (F1)。</summary>
    public static void Help(PixelCanvas c)
    {
        c.Dither(0, 0, PixelCanvas.W, PixelCanvas.H, Black, 3);
        c.Window(30, 16, 324, 184, Navy, Yellow);
        c.TextCenter("操作説明", 192, 24, Yellow);
        string[] rows =
        [
            "Enter / Space / クリック … すすむ・決定",
            "← / Backspace / 右クリック … 1 コマもどる",
            "↑ ↓ … 選ぶ (メニュー・クイズ)",
            "A … 自動再生 ON / OFF",
            "Esc … マップ・タイトルへもどる",
            "G … 用語ずかん   C … 管理コンソール",
            "U … 公式情報の確認   M … 音 ON / OFF",
            "+ / - … 文字の速さ",
            "F11 … 全画面   F12 … 画面を保存",
            "F1 … この説明を閉じる",
        ];
        for (var i = 0; i < rows.Length; i++) c.Text(rows[i], 46, 44 + i * 15, White);
    }
}
