using AwsQuest.App.Engine;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Art;

/// <summary>
/// 題材の基盤の構成図。本社 → Equinix TY2 → Direct Connect ゲートウェイ → Transit Gateway → 公開 VPC / 非公開 VPC。
/// 補足で与えられた前提 (Equinix 経由の専用線・公開と非公開の VPC 分離・VPN なし) 以外の細部は想定。
/// </summary>
public static partial class StageArt
{
    [Flags]
    private enum T
    {
        None = 0,
        Hq = 1,
        Eq = 2,
        Dx = 4,
        Dxgw = 8,
        Tgw = 16,
        Pub = 32,
        Priv = 64,
        Igw = 128,
        Alb = 256,
        Nat = 512,
        App = 1024,
        Rds = 2048,
        S3 = 4096,
        Net = 8192,
        Ipad = 16384,
        Cvpn = 32768,
    }

    // 部品の位置 (通信の道のりにも使う)
    private static readonly (int X, int Y) PHq = (20, 84), PEq = (68, 84), PDxgw = (113, 84), PTgw = (160, 84),
        PAlb = (256, 44), PNat = (310, 44), PPubEdge = (200, 60),
        PApp = (242, 116), PRds = (300, 116), PS3 = (354, 116), PPrivEdge = (200, 108), PNet = (148, 30), PIpad = (100, 30);

    /// <summary>構成図を描く。hl は強調 (点滅枠)、broken は止まっている部品 (赤い ×)。</summary>
    private static void Topo(PixelCanvas c, double t, T hl = T.None, T broken = T.None, T hide = T.None, bool assumed = true)
    {
        Bg(c, Navy);
        c.Dither(0, Top, PixelCanvas.W, AreaH, Black, 1);

        // インターネット
        if (!hide.HasFlag(T.Net))
        {
            Cloud(c, 124, 18);
            c.Text("インターネット", 120, 40, White, FontSize.Small);
            c.Line(172, 28, 202, 28, Silver);
        }
        if (hl.HasFlag(T.Ipad) || !hide.HasFlag(T.Ipad) && hl.HasFlag(T.Net))
        {
            c.Sprite("tablet", PIpad.X - 10, PIpad.Y - 12, 2);
            c.Text("iPad", PIpad.X - 10, PIpad.Y + 14, Pink, FontSize.Small);
        }

        // 本社と Equinix
        c.Sprite("house", 6, 64, 2);
        c.Text("本社", 8, 90, White, FontSize.Small);
        c.Text("10.0/16", 4, 101, Silver, FontSize.Small);
        c.Sprite("dc", 52, 66, 2);
        c.Text("Equinix", 50, 90, White, FontSize.Small);
        c.Text("TY2", 60, 101, Silver, FontSize.Small);
        var dxColor = broken.HasFlag(T.Dx) ? Red : Orange;
        c.Fill(34, 83, 18, 3, dxColor);
        c.Fill(84, 83, 14, 3, dxColor);
        c.Text("専用線", 36, 54, Orange, FontSize.Small);
        if (broken.HasFlag(T.Dx)) Cross(c, 87, 79);

        // Direct Connect ゲートウェイと Transit Gateway
        Block(c, 98, 76, 30, 16, "DXGW", Plum);
        c.Line(128, 84, 142, 84, Silver);
        c.Circle(PTgw.X, PTgw.Y, 14, Black, true);
        c.Circle(PTgw.X, PTgw.Y, 13, Sky, true);
        c.Circle(PTgw.X, PTgw.Y, 13, White);
        c.TextCenter("TGW", PTgw.X + 1, PTgw.Y - 5, Black, FontSize.Small);
        c.Line(PTgw.X + 10, PTgw.Y - 8, PPubEdge.X, PPubEdge.Y, Silver);
        c.Line(PTgw.X + 10, PTgw.Y + 8, PPrivEdge.X, PPrivEdge.Y, Silver);

        // 公開 VPC
        c.Rect(200, 18, 180, 58, Green);
        c.Rect(201, 19, 178, 56, Forest);
        c.Label("公開 VPC 10.10.0.0/16", 230, 18, Black, Green);
        Block(c, 202, 22, 22, 12, "IGW", Forest);
        Block(c, 236, 36, 40, 16, "ALB", Orange, Black);
        Block(c, 292, 36, 36, 16, "NAT", Silver, Black);
        if (broken.HasFlag(T.Nat)) Cross(c, 306, 40);
        c.Text("公開サブネット a / c", 236, 58, Green, FontSize.Small);

        // 非公開 VPC
        c.Rect(200, 82, 180, 62, Sky);
        c.Rect(201, 83, 178, 60, Navy);
        c.Label("非公開 VPC 10.20.0.0/16", 230, 82, Black, Sky);
        c.Sprite("server", 226, 104, 2);
        c.Text("アプリ", 228, 126, White, FontSize.Small);
        c.Sprite("db", 288, 100, 2);
        c.Text("RDS", 292, 134, White, FontSize.Small);
        if (broken.HasFlag(T.Rds)) Cross(c, 296, 110);
        Block(c, 336, 108, 38, 14, "S3 EP", Brown);
        if (hl.HasFlag(T.Cvpn) || broken.HasFlag(T.Cvpn)) Block(c, 336, 90, 38, 14, "CVPN", Pink, Black);

        // 強調
        foreach (var (flag, x, y, w, h) in Boxes())
        {
            if (!hl.HasFlag(flag)) continue;
            if (Blink(t, 1.5)) c.Rect(x - 2, y - 2, w + 4, h + 4, Yellow);
            c.Rect(x - 3, y - 3, w + 6, h + 6, Yellow);
        }

        if (assumed) Tag(c, "構成の細部は想定", 4, Bottom - 12, false);
    }

    private static IEnumerable<(T Flag, int X, int Y, int W, int H)> Boxes()
    {
        yield return (T.Hq, 6, 64, 28, 24);
        yield return (T.Eq, 52, 66, 32, 22);
        yield return (T.Dx, 34, 80, 64, 8);
        yield return (T.Dxgw, 98, 76, 30, 16);
        yield return (T.Tgw, 146, 70, 28, 28);
        yield return (T.Pub, 200, 18, 180, 58);
        yield return (T.Priv, 200, 82, 180, 62);
        yield return (T.Igw, 202, 22, 22, 12);
        yield return (T.Alb, 236, 36, 40, 16);
        yield return (T.Nat, 292, 36, 36, 16);
        yield return (T.App, 224, 102, 30, 34);
        yield return (T.Rds, 286, 98, 32, 44);
        yield return (T.S3, 336, 108, 38, 14);
        yield return (T.Net, 122, 16, 52, 34);
        yield return (T.Ipad, 88, 16, 24, 30);
        yield return (T.Cvpn, 336, 90, 38, 14);
    }

    // よく使う道のり
    private static readonly (int X, int Y)[] RouteOnPremToApp = [PHq, PEq, PDxgw, PTgw, PPrivEdge, PApp];
    private static readonly (int X, int Y)[] RouteWeb = [PNet, (204, 28), PAlb, PPubEdge, PTgw, PPrivEdge, PApp];
    private static readonly (int X, int Y)[] RouteEgress = [PApp, PPrivEdge, PTgw, PPubEdge, PNat, (213, 28), PNet];
    private static readonly (int X, int Y)[] RouteAppDb = [PApp, PRds];
    private static readonly (int X, int Y)[] RouteS3 = [PApp, (270, 118), PS3];
}
