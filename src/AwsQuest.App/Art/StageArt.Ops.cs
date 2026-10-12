using AwsQuest.App.Engine;
using AwsQuest.Core.Monitor;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Art;

/// <summary>着任 (1) と運用監視 (2〜7) のコマ。</summary>
public static partial class StageArt
{
    private static void RegisterOps()
    {
        /*------------------------------------------------ 1 着任 */
        Painters["s1_office"] = (c, t, x) =>
        {
            Office(c, t, "senpai", "hero");
            Bubble(c, 120, 18, "運用監視 と 新規構築\nどちらも君の仕事", 100, 80);
            c.Sprite("eye", 30, 30, 2);
            c.Sprite("scroll", 340, 26, 2);
        };
        Painters["s1_map"] = (c, t, x) =>
        {
            Topo(c, t, T.Hq | T.Eq | T.Dx);
            Flow(c, t, RouteOnPremToApp, Yellow, 3.5);
            Tag(c, "TY2 の関連リージョン = 東京", 4, Top + 2, true);
        };
        Painters["s1_vpcs"] = (c, t, x) =>
        {
            Topo(c, t, Blink(t, 0.5) ? T.Pub : T.Priv);
            c.Label(Blink(t, 0.5) ? "インターネットに面する" : "アプリと DB", 236, Blink(t, 0.5) ? 66 : 132, Black, Yellow);
        };
        Painters["s1_subnet"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Window(10, 20, 176, 120, Black, Green);
            c.Text("公開サブネット", 18, 26, Green);
            Table(c, 18, 46, [80, 90], [["宛先", "ターゲット"], ["10.10.0.0/16", "local"], ["0.0.0.0/0", "igw-..."]], Forest, Black, Blink(t) ? 2 : -1);
            c.Text("IGW への直接の経路がある", 18, 92, White, FontSize.Small);
            Check(c, 160, 92);
            c.Window(198, 20, 176, 120, Black, Sky);
            c.Text("非公開サブネット", 206, 26, Sky);
            Table(c, 206, 46, [80, 90], [["宛先", "ターゲット"], ["10.20.0.0/16", "local"], ["0.0.0.0/0", "tgw-..."]], Navy, Black, Blink(t) ? 2 : -1);
            c.Text("外へは NAT など別の装置を経由", 206, 92, White, FontSize.Small);
            c.Text("名前ではなく経路で決まる", 120, 120, Yellow, FontSize.Small);
        };
        Painters["s1_tgw"] = (c, t, x) =>
        {
            Topo(c, t, T.Tgw);
            Flow(c, t, [PTgw, PPubEdge], Yellow, 1.6);
            Flow(c, t, [PTgw, PPrivEdge], Yellow, 1.6, 0.8);
            Flow(c, t, [PTgw, PDxgw], Yellow, 1.6, 0.4);
        };
        Painters["s1_novpn"] = (c, t, x) =>
        {
            Topo(c, t, T.Ipad, hide: T.None);
            var p = P(t, 0.2, 1.4);
            Packet(c, L(PIpad.X, 190, p), L(PIpad.Y, 60, p), L(PIpad.X, 190, p), L(PIpad.Y, 60, p), 1, Pink);
            if (p >= 1)
            {
                Cross(c, 186, 56, 9);
                Bubble(c, 96, 52, "入口が無い", 190, 60);
            }
        };
        Painters["s1_assume"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Paper(c, 20, 22, 160, 116, "補足で与えられた前提", ["・Equinix 経由の Direct Connect", "・公開と非公開を VPC で分離", "・VPN は無い", "・iPad からの接続を検討中"], Forest);
            Paper(c, 204, 22, 160, 116, "このゲームの想定", ["・アドレス 10.10/16 と 10.20/16", "・Transit Gateway で束ねる", "・NAT は公開 VPC に集約", "・ALB→アプリは IP で登録"], Plum);
            Tag(c, "前提", 150, 24, true);
            Tag(c, "想定", 334, 24, false);
        };
        Painters["s1_fresh"] = (c, t, x) =>
        {
            Bg(c, Black);
            c.AppWindow(20, 20, 344, 120, "公式情報の確認 (U キー)", Orange, Navy);
            var steps = new[] { "出典 " + x.Facts.Value("catalog.sources") + " ページを取り直す", "事実の一節が残っているか", "更新履歴と料金表の新着", "要確認を見て「反映」" };
            for (var i = 0; i < steps.Length; i++)
            {
                var on = t > 0.6 * i;
                c.Text($"{i + 1}. {steps[i]}", 34, 40 + i * 18, on ? White : Slate);
                if (on) Check(c, 330, 42 + i * 18);
            }
            c.Text("調査日 " + x.Facts.Value("catalog.date"), 34, 118, Yellow, FontSize.Small);
        };

        /*------------------------------------------------ 2 専用線 */
        Painters["s2_xc"] = (c, t, x) =>
        {
            Bg(c, Black);
            c.Fill(10, 20, 364, 120, Slate);
            c.Dither(10, 20, 364, 120, Navy, 1);
            c.Text("Equinix TY2 の中", 16, 22, White, FontSize.Small);
            Block(c, 30, 50, 90, 60, "", Brown);
            c.Text("自社のラック", 36, 54, White, FontSize.Small);
            c.Sprite("router", 54, 80, 2);
            Block(c, 260, 50, 96, 60, "", Orange, Black);
            c.Text("AWS の機器", 266, 54, Black, FontSize.Small);
            c.Sprite("router", 286, 80, 2);
            var p = P(t, 0.3, 1.6);
            c.Fill(120, 80, L(0, 140, p), 3, Yellow);
            if (p >= 1) c.Label("クロスコネクト", 150, 66, Black, Yellow);
            Paper(c, 140, 96, 100, 38, "LOA-CFA", ["接続許可書"], Red);
        };
        Painters["s2_loa"] = (c, t, x) =>
        {
            Bg(c, Navy);
            var days = Math.Min(90, (int)(t * 30));
            c.Window(20, 22, 344, 60, Black, Yellow);
            c.Text("LOA 発行から", 30, 28, White, FontSize.Small);
            c.Bar(30, 44, 324, 10, days / 90.0, days >= 90 ? Red : Yellow);
            c.Text($"{days} 日", 30, 58, days >= 90 ? Red : White);
            c.Text("期限 " + x.V("dx.xc.loa_expire") + " 日", 290, 58, Red, FontSize.Small);
            Table(c, 20, 92, [150, 194], [["課金の始まり", "早いほう"], ["ポートが有効になった時", "LOA 発行から 90 日後"]]);
        };
        Painters["s2_vif"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Fill(20, 70, 344, 14, Orange);
            c.Text("専用接続 (物理)", 24, 72, Black, FontSize.Small);
            string[] names = ["プライベート VIF", "パブリック VIF", "トランジット VIF"];
            int[] cols = [Sky, Green, Yellow];
            for (var i = 0; i < 3; i++)
            {
                var yy = 24 + i * 14;
                c.Fill(20, yy, 160, 10, cols[i]);
                c.Text(names[i], 24, yy, Black, FontSize.Small);
            }
            c.Label("トランジット VIF → DXGW → TGW", 196, 52, Black, Yellow);
            c.Text("専用接続 1 本あたり", 20, 96, White, FontSize.Small);
            Table(c, 20, 108, [180, 70], [["種類", "上限"], ["トランジット VIF", x.V("dx.quota.transit_vif.per_dedicated")]]);
            Flow(c, t, [(24, 77), (360, 77)], Yellow, 2);
        };
        Painters["s2_bgp"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Sprite("router", 30, 60, 3);
            c.Text("本社ルーター", 22, 88, White, FontSize.Small);
            c.Sprite("router", 300, 60, 3);
            c.Text("AWS", 312, 88, White, FontSize.Small);
            var limit = int.TryParse(x.V("dx.bgp.private.routes").Replace(",", ""), out var l) ? l : 100;
            var n = Math.Min(limit + 12, (int)(t * 40));
            c.Bar(80, 100, 220, 8, Math.Min(1, n / (double)limit), n > limit ? Red : Green);
            c.Text($"広告した経路 {n} / 上限 {limit}", 80, 112, n > limit ? Red : White, FontSize.Small);
            Flow(c, t, [(70, 70), (300, 70)], Green, 1.2);
            if (n > limit)
            {
                Cross(c, 182, 62, 10);
                c.Label("BGP: idle → DOWN", 150, 40, White, Red);
            }
        };
        Painters["s2_metrics"] = (c, t, x) =>
        {
            Bg(c, Black);
            double?[] state = [.. Enumerable.Range(0, 16).Select(i => (double?)(i is >= 9 and <= 11 ? 0.05 : 0.9))];
            Chart(c, 12, 20, 176, 70, state, 0.5, (int)(t * 4) + 1, Green, "ConnectionState");
            Chart(c, 196, 20, 176, 70, state, 0.5, (int)(t * 4) + 1, Sky, "VirtualInterfaceBgpStatus");
            c.Text("1 = up / 0 = down", 14, 96, White, FontSize.Small);
            c.Text("間隔 (既定) " + x.V("dx.cw.interval") + " 分", 198, 96, White, FontSize.Small);
            c.Sprite("bell", 176, 108, 2);
            if ((int)(t * 4) >= 10 && Blink(t)) c.Label("ALARM", 200, 112, White, Red);
        };
        Painters["s2_maint"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Window(14, 20, 230, 120, Black, Sky);
            c.Text("AWS Health", 22, 26, Sky);
            Table(c, 22, 44, [96, 120], [["いつ", "知らせ"], [x.V("dx.maint.planned_14d") + " 日前", "計画メンテナンスの予定"], ["7 暦日前", "念押し"], ["1 日前", "念押し"]]);
            c.Text("EventBridge で通知に連携できる", 22, 100, White, FontSize.Small);
            c.Sprite("bell", 270, 40, 3);
            Block(c, 262, 90, 50, 14, "接続 A", Orange);
            Block(c, 316, 90, 50, 14, "接続 B", Orange);
            c.Text("同時には落とさない", 262, 110, Yellow, FontSize.Small);
            if (Blink(t, 0.5)) Cross(c, 283, 93); else Cross(c, 337, 93);
        };
        Painters["s2_resilience"] = (c, t, x) =>
        {
            Bg(c, Navy);
            string[] title = ["最大回復性", "高回復性", "開発・テスト"];
            string[] sla = [x.V("dx.resiliency.max"), x.V("dx.resiliency.high"), "-"];
            int[] lines = [4, 2, 2];
            for (var i = 0; i < 3; i++)
            {
                var xx = 12 + i * 124;
                c.Window(xx, 18, 116, 108, Black, i == 0 ? Yellow : Silver);
                c.Text(title[i], xx + 8, 24, i == 0 ? Yellow : White, FontSize.Small);
                c.Text("SLA " + sla[i], xx + 8, 36, White, FontSize.Small);
                var locs = i == 2 ? 1 : 2;
                for (var k = 0; k < locs; k++) c.Sprite("dc", xx + 10 + k * 52, 54, 1);
                for (var k = 0; k < lines[i]; k++) c.Fill(xx + 14 + k * 24, 72, 2, 28, Orange);
                c.Sprite("cloud", xx + 30, 104, 2);
            }
            c.Text("この会社 (想定): TY2 に 1 本", 12, 130, Lavender, FontSize.Small);
        };
        Painters["s2_backup"] = (c, t, x) =>
        {
            Topo(c, t, T.Dx | T.Tgw, Blink(t, 0.3) ? T.Dx : T.None);
            var dxDown = Blink(t, 0.3);
            c.Line(20, 112, 150, 112, Pink, 2, (int)(t * 8));
            c.Line(150, 112, PTgw.X, PTgw.Y + 12, Pink, 2, (int)(t * 8));
            c.Text("Site-to-Site VPN (予備・想定)", 20, 115, Pink, FontSize.Small);
            if (dxDown) Flow(c, t, [(20, 112), (150, 112), PTgw], Pink, 2);
            else Flow(c, t, [PHq, PEq, PDxgw, PTgw], Yellow, 2);
            c.Label(dxDown ? "専用線断 → VPN へ" : "同じ宛先なら DX が優先", 4, 20, Black, dxDown ? Pink : Yellow);
        };

        /*------------------------------------------------ 3 経路 */
        Painters["s3_rt"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Text("宛先 10.20.11.20 はどの経路？", 16, 20, White);
            var hl = t > 1.2 ? 2 : -1;
            Table(c, 16, 42, [120, 140, 90], [["宛先", "ターゲット", "一致"], ["0.0.0.0/0", "Transit Gateway", "/0"], ["10.20.0.0/16", "local", "/16 ← 勝ち"], ["52.219.0.0/16", "S3 エンドポイント", "-"]], Navy, Black, hl);
            c.Text("一致したもののうち、いちばん細かい (プレフィックスの長い) 経路", 16, 102, Yellow, FontSize.Small);
        };
        Painters["s3_tgwrt"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Window(10, 20, 364, 120, Black, Sky);
            c.Text("Transit Gateway ルートテーブル (想定)", 18, 24, Sky, FontSize.Small);
            Table(c, 18, 38, [104, 160, 76], [["宛先", "アタッチメント", "種類"], ["10.10.0.0/16", "公開 VPC", "伝播"], ["10.20.0.0/16", "非公開 VPC", "伝播"], ["10.0.0.0/16", "DX ゲートウェイ", "伝播 (BGP)"], ["0.0.0.0/0", "公開 VPC (NAT へ)", "静的"]], Navy, Black, (int)(t * 1.2) % 4 + 1);
            c.Text("関連付けは 1 つ・伝播は複数の表へ", 18, 104, White, FontSize.Small);
        };
        Painters["s3_egress"] = (c, t, x) =>
        {
            Topo(c, t, T.Nat | T.Tgw);
            PathLine(c, t, RouteEgress, Yellow);
            Flow(c, t, RouteEgress, Yellow, 3.4);
        };
        Painters["s3_nat"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Block(c, 150, 56, 84, 24, "NAT ゲートウェイ", Silver, Black);
            for (var i = 0; i < 4; i++)
            {
                Flow(c, t, [(30, 40 + i * 20), (150, 68)], Green, 1.6, i * 0.4);
                c.Sprite("server", 10, 34 + i * 20, 1);
            }
            Flow(c, t, [(234, 68), (350, 68)], Green, 1.2);
            Cloud(c, 330, 50, 2);
            c.Text("同じ宛先へ同時 " + x.V("vpc.nat.55000") + " 接続 (1 IP)", 120, 90, White, FontSize.Small);
            var p = P(t % 4, 2, 0.8);
            Packet(c, L(350, 240, p), 104, L(350, 240, p), 104, 1, Red);
            if (p >= 1) Cross(c, 236, 100);
            c.Text("外から始まる接続は通さない", 120, 116, Red, FontSize.Small);
            c.Text("1 つの AZ に作られる", 120, 128, Silver, FontSize.Small);
        };
        Painters["s3_sg"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Window(10, 20, 176, 118, Black, Green);
            c.Text("セキュリティグループ", 18, 24, Green, FontSize.Small);
            Table(c, 18, 40, [60, 100], [["ポート", "送信元"], ["8080", "ALB のサブネット"], ["8080", "10.0.0.0/16"]], Forest);
            c.Text("・ステートフル (戻りは自動)", 18, 84, White, FontSize.Small);
            c.Text("・許可だけを書く", 18, 96, White, FontSize.Small);
            c.Text("・全部見てから判断", 18, 108, White, FontSize.Small);
            c.Window(198, 20, 176, 118, Black, Orange);
            c.Text("ネットワーク ACL", 206, 24, Orange, FontSize.Small);
            Table(c, 206, 40, [36, 44, 80], [["番号", "動作", "範囲"], ["90", "拒否", "5432"], ["100", "許可", "すべて"]], Brown, Black, Blink(t) ? 1 : -1);
            c.Text("・ステートレス (戻りも許可)", 206, 84, White, FontSize.Small);
            c.Text("・許可と拒否", 206, 96, White, FontSize.Small);
            c.Text("・番号の小さい順に最初の一致", 206, 108, White, FontSize.Small);
        };
        Painters["s3_flow"] = (c, t, x) =>
        {
            Bg(c, Black);
            (string, int)[] lines =
            [
                ("version account-id interface-id srcaddr dstaddr ... action", Silver),
                ("2 1111... eni-app 10.20.1.10 10.20.11.20 ... ACCEPT", Green),
                ("2 1111... eni-rds 10.0.5.20 10.20.11.20 ... REJECT", Red),
                ("2 1111... eni-alb 203.0.113.10 10.10.0.20 ... ACCEPT", Green),
                ("2 1111... eni-app 10.20.1.10 52.219.4.10 ... ACCEPT", Green),
            ];
            TypedTerminal(c, t, 10, 20, 364, 80, "VPC フローログ (例)", lines);
            c.Text("集約間隔 既定 10 分 / 1 分も可", 14, 108, White, FontSize.Small);
            c.Text("DNS への問い合わせなどは記録されない", 14, 120, Silver, FontSize.Small);
        };
        Painters["s3_ra"] = (c, t, x) =>
        {
            Topo(c, t, T.Rds, T.Rds);
            PathLine(c, t, RouteOnPremToApp[..4].Append(PPrivEdge).Append(PRds).ToArray(), Red);
            c.Label("止めているのは: DB のセキュリティグループ", 4, 20, White, Red);
        };

        /*------------------------------------------------ 4 CloudWatch */
        Painters["s4_metrics"] = (c, t, x) =>
        {
            Bg(c, Black);
            double?[] cpu = [.. Enumerable.Range(0, 24).Select(i => (double?)(0.3 + 0.2 * Math.Sin(i * 0.6)))];
            Chart(c, 10, 20, 240, 80, cpu, 0.8, (int)(t * 6) + 2, Green, "CPUUtilization (5 分ごと)");
            Table(c, 258, 20, [70, 46], [["種類", "間隔"], ["ステータス", "1 分"], ["その他", "5 分"], ["詳細監視", "1 分"]]);
            c.Text("基本モニタリング = 既定・無料", 10, 108, Green, FontSize.Small);
            c.Text("詳細モニタリング = 1 分・メトリクスごとに課金", 10, 120, Silver, FontSize.Small);
        };
        Painters["s4_agent"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Window(14, 22, 150, 110, Black, Silver);
            c.Text("EC2 (OS の中)", 22, 26, White, FontSize.Small);
            Block(c, 26, 46, 120, 18, "CloudWatch エージェント", Pink, Black);
            c.Text("mem_used_percent", 26, 72, Yellow, FontSize.Small);
            c.Text("disk_used_percent", 26, 86, Yellow, FontSize.Small);
            c.Text("名前空間 CWAgent", 26, 104, Silver, FontSize.Small);
            Flow(c, t, [(146, 56), (240, 56)], Yellow, 1.4);
            c.Sprite("eye", 248, 44, 3);
            c.Text("CloudWatch", 252, 74, Pink, FontSize.Small);
        };
        Painters["s4_retention"] = (c, t, x) =>
        {
            Bg(c, Navy);
            string[] label = ["1 分値", "5 分値", "1 時間値"];
            string[] keep = [x.V("cw.retention.1min"), x.V("cw.retention.5min"), x.V("cw.retention.1hour")];
            double[] len = [15 / 455.0, 63 / 455.0, 1];
            for (var i = 0; i < 3; i++)
            {
                var yy = 34 + i * 30;
                c.Text(label[i], 14, yy, White, FontSize.Small);
                c.Bar(80, yy, 280, 10, len[i] * P(t, i * 0.3, 1), i == 2 ? Sky : Green);
                c.Text(keep[i], 80, yy + 12, Yellow, FontSize.Small);
            }
            c.Text("短い粒度は長期保存のため集約される", 14, 128, Silver, FontSize.Small);
        };
        Painters["s4_alarm"] = (c, t, x) => AlarmStrip(c, t, "0 0 X 0 X X", 3, 2, MissingData.Missing, "M=2 / N=3");
        Painters["s4_missing"] = (c, t, x) => AlarmStrip(c, t, "0 0 - - - - -", 3, 3, MissingData.Missing, "全部欠け → INSUFFICIENT_DATA");
        Painters["s4_status"] = (c, t, x) =>
        {
            Bg(c, Navy);
            string[] kinds = ["システム", "インスタンス", "アタッチ済み EBS", "アプリケーション"];
            for (var i = 0; i < 4; i++)
            {
                var yy = 24 + i * 22;
                Block(c, 14, yy, 150, 16, kinds[i], Black);
                var bad = i == 0 && t % 4 > 2;
                if (bad) Cross(c, 172, yy + 3);
                else Check(c, 172, yy + 4);
            }
            c.Text("毎分チェック", 14, 116, White, FontSize.Small);
            c.Window(200, 24, 170, 70, Black, Red);
            c.Text("StatusCheckFailed_System", 206, 30, Red, FontSize.Small);
            c.Text(t % 4 > 2 ? "1  (失敗)" : "0", 206, 48, t % 4 > 2 ? Red : Green);
            c.Text("AWS 側の問題を検出", 206, 70, Silver, FontSize.Small);
        };
        Painters["s4_recover"] = (c, t, x) =>
        {
            Bg(c, Navy);
            var p = P(t % 5, 0.5, 2);
            c.Sprite("server", 40, 50, 3);
            Cross(c, 50, 56, 10, p < 0.5 ? Red : Navy);
            c.Arrow(100, 64, 180, 64, Yellow);
            c.Sprite("server", 200, 50, 3);
            if (p > 0.6) Check(c, 214, 58);
            Table(c, 20, 100, [150, 190], [["残るもの", "消えるもの"], ["IP アドレス (公開・私設・EIP)", "メモリ (RAM) の中身"]]);
            c.Text("簡易自動復旧 = 起動時に既定で有効", 120, 34, Yellow, FontSize.Small);
        };
        Painters["s4_composite"] = (c, t, x) =>
        {
            Bg(c, Navy);
            string[] alarms = ["CPU 高", "5xx 多い", "DB 接続多", "ディスク"];
            for (var i = 0; i < 4; i++)
            {
                var on = i < 2 && t % 4 > 1;
                Block(c, 14, 24 + i * 24, 96, 16, alarms[i], on ? Red : Forest);
                c.Line(110, 32 + i * 24, 170, 72, Silver);
            }
            Block(c, 170, 62, 100, 20, "複合: CPU AND 5xx", t % 4 > 1 ? Red : Forest);
            c.Arrow(270, 72, 320, 72, Yellow);
            c.Sprite("bell", 324, 62, 2);
            c.Text(t % 4 > 1 ? "通知 1 回" : "静か", 320, 86, Yellow, FontSize.Small);
            c.Text("まとめた単位でだけ動かす", 170, 112, White, FontSize.Small);
        };
        Painters["s4_lab"] = (c, t, x) => AlarmStrip(c, t, "0 - X - -", 3, 2, (MissingData)((int)(t / 2) % 4), "扱いを切り替えると…");

        /*------------------------------------------------ 5 記録と変化 */
        Painters["s5_trail"] = (c, t, x) =>
        {
            Bg(c, Black);
            (string, int)[] lines =
            [
                ("eventTime          eventName                  user", Silver),
                ("2026-10-12 09:01   ConsoleLogin               admin-a", White),
                ("2026-10-12 09:05   ModifyTransitGatewayRoute  admin-a", Yellow),
                ("2026-10-12 09:12   AuthorizeSecurityGroupIngress  admin-b", Yellow),
                ("2026-10-12 09:30   CreateChangeSet            ci-role", White),
            ];
            TypedTerminal(c, t, 10, 20, 364, 82, "CloudTrail イベント履歴 (例)", lines);
            c.Text("過去 " + x.V("ct.history.90days") + "・管理イベント・既定で有効", 14, 110, Green, FontSize.Small);
        };
        Painters["s5_trail2"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Block(c, 20, 30, 120, 22, "イベント履歴 90 日", Slate);
            Block(c, 20, 70, 120, 22, "証跡 (トレイル)", Green);
            c.Arrow(140, 81, 220, 81, Yellow);
            c.Sprite("box", 230, 70, 2);
            c.Text("S3 に継続して保存", 260, 76, White, FontSize.Small);
            Table(c, 20, 104, [150, 100], [["種類", "既定で記録"], ["管理イベント", "する"], ["データイベント", "しない"]]);
        };
        Painters["s5_config"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Window(14, 20, 356, 120, Black, Green);
            c.Text("AWS Config ルール (例)", 22, 24, Green, FontSize.Small);
            string[] rules = ["S3 のパブリックアクセス禁止", "EBS の暗号化", "セキュリティグループで 22 を全開放しない", "RDS のマルチ AZ"];
            for (var i = 0; i < rules.Length; i++)
            {
                c.Text(rules[i], 26, 42 + i * 18, White, FontSize.Small);
                if (t > 0.5 + i * 0.4)
                {
                    if (i == 2) c.Label("違反", 320, 42 + i * 18, White, Red);
                    else c.Label("準拠", 320, 42 + i * 18, Black, Green);
                }
            }
            c.Text("ルール + 修復 = コンフォーマンスパック", 26, 120, Yellow, FontSize.Small);
        };
        Painters["s5_eb"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Block(c, 14, 60, 90, 22, "イベント", Slate);
            Block(c, 140, 56, 100, 30, "EventBridge ルール", Pink, Black);
            Flow(c, t, [(104, 71), (140, 71)], Yellow, 1);
            string[] dst = ["通知", "自動処理", "チケット"];
            for (var i = 0; i < 3; i++)
            {
                Block(c, 290, 30 + i * 32, 80, 18, dst[i], Forest);
                Flow(c, t, [(240, 71), (290, 39 + i * 32)], Yellow, 1.2, 0.6);
            }
            c.Text("1 つのルールから複数の宛先へ同時に", 14, 124, White, FontSize.Small);
        };
        Painters["s5_health"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Window(14, 20, 220, 110, Black, Yellow);
            c.Text("AWS Health (例)", 22, 24, Yellow, FontSize.Small);
            Table(c, 22, 40, [70, 134], [["種類", "内容"], ["予定", "Direct Connect の計画メンテ"], ["予定", "EC2 の再起動"], ["障害", "リージョンのサービス"]]);
            c.Text("EventBridge へ追加料金なし", 22, 100, Green, FontSize.Small);
            c.Sprite("bell", 270, 44, 3);
            Flow(c, t, [(234, 60), (270, 60)], Yellow, 1);
        };
        Painters["s5_sched"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Paper(c, 30, 24, 200, 110, "予定されたイベントのお知らせ (例)", ["対象: アプリ EC2", "種類: 再起動 (system-reboot)", "予定: 来週の深夜帯", "送り先: アカウントのメールアドレス"], Red);
            c.Sprite("server", 280, 56, 3);
            if (Blink(t)) c.Label("予定あり", 270, 40, Black, Yellow);
        };

        /*------------------------------------------------ 6 守り */
        Painters["s6_gd"] = (c, t, x) =>
        {
            Bg(c, Navy);
            string[] src = ["CloudTrail 管理イベント", "VPC フローログ", "DNS クエリログ"];
            for (var i = 0; i < 3; i++)
            {
                Block(c, 14, 30 + i * 30, 130, 18, src[i], Slate);
                Flow(c, t, [(144, 39 + i * 30), (230, 70)], Yellow, 1.4, i * 0.3);
            }
            c.Sprite("shield", 236, 54, 3);
            c.Text("GuardDuty", 232, 92, Yellow, FontSize.Small);
            c.Text("独立した複製で読む", 14, 124, White, FontSize.Small);
            if (t % 5 > 3) c.Label("検出: 不審な通信", 270, 40, White, Red);
        };
        Painters["s6_sh"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Window(14, 20, 356, 120, Black, Orange);
            c.Text("Security Hub CSPM (例)", 22, 24, Orange, FontSize.Small);
            Table(c, 22, 40, [190, 70, 80], [["コントロール", "標準", "状態"], ["S3 のパブリックアクセス", "FSBP", "合格"], ["EC2 の IMDSv2", "FSBP", "不合格"], ["GuardDuty の有効化 (全リージョン)", "FSBP", "合格"]], Brown, Black, Blink(t) ? 2 : -1);
            c.Text("GuardDuty・Inspector などの検出結果も集まる", 22, 100, White, FontSize.Small);
        };
        Painters["s6_ssm"] = (c, t, x) =>
        {
            Topo(c, t, T.App, hide: T.Ipad);
            c.Sprite("pc", 4, 112, 1);
            Flow(c, t, [PHq, PEq, PDxgw, PTgw, PPrivEdge, PApp], Green, 3);
            c.Label("受信ポート 0 個・踏み台なし", 4, 20, Black, Green);
        };
        Painters["s6_vpce"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Rect(10, 20, 364, 120, Sky);
            c.Text("非公開 VPC", 16, 22, Sky, FontSize.Small);
            c.Sprite("server", 30, 64, 2);
            c.Text("SSM Agent", 24, 90, White, FontSize.Small);
            string[] eps = ["ssm", "ssmmessages", "ec2messages", "s3 (更新用)"];
            for (var i = 0; i < eps.Length; i++)
            {
                Block(c, 210, 32 + i * 24, 120, 16, "エンドポイント " + eps[i], i == 1 ? Pink : Slate, i == 1 ? Black : White);
                Flow(c, t, [(60, 72), (210, 40 + i * 24)], i == 1 ? Yellow : Silver, 1.6, i * 0.3);
            }
            c.Text("Agent " + x.V("ssm.vpce.ec2messages") + " 以降は ssmmessages", 24, 120, Yellow, FontSize.Small);
        };
        Painters["s6_patch"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Window(14, 20, 356, 120, Black, Green);
            c.Text("メンテナンスウィンドウ (想定: 毎月第 2 土曜 2:00)", 22, 24, Green, FontSize.Small);
            for (var d = 0; d < 7; d++)
            {
                Block(c, 22 + d * 48, 44, 44, 40, d == 6 ? "土" : "", d == 6 ? Green : Slate);
                if (d == 6 && Blink(t)) c.Sprite("gear", 22 + d * 48 + 14, 62, 1);
            }
            c.Text("スケジュール・最大時間・ターゲット・タスク", 22, 96, White, FontSize.Small);
            c.Text("設定は Quick Setup のパッチポリシーが推奨", 22, 112, Yellow, FontSize.Small);
        };
        Painters["s6_backup"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Sprite("box", 40, 56, 3);
            c.Text("バックアップ", 30, 92, White, FontSize.Small);
            c.Arrow(90, 70, 160, 70, Yellow);
            c.Fill(170, 40, 80, 64, Slate);
            c.Rect(170, 40, 80, 64, Silver);
            c.Sprite("lock", 202, 60, 2);
            c.Text("ボールト", 186, 106, White, FontSize.Small);
            Table(c, 262, 30, [52, 60], [["方式", "解除"], ["ガバナンス", "権限で可"], ["コンプラ", "誰も不可"]], Navy, Black, Blink(t) ? 2 : -1);
            c.Text("猶予期間中だけは", 262, 82, Yellow, FontSize.Small);
            c.Text("変更できる", 262, 94, Yellow, FontSize.Small);
        };
        Painters["s6_rds"] = (c, t, x) =>
        {
            Bg(c, Navy);
            var fail = t % 6 > 3;
            c.Sprite("db", 60, 40, 3);
            c.Text("主 (1a)", 60, 92, White, FontSize.Small);
            if (fail) Cross(c, 72, 56, 12);
            c.Sprite("db", 250, 40, 3);
            c.Text("スタンバイ (1c)", 236, 92, White, FontSize.Small);
            c.Line(110, 64, 250, 64, Sky, 2, (int)(t * 8));
            c.Text("同期", 170, 54, Sky, FontSize.Small);
            Block(c, 140, 100, 104, 16, "DB の DNS 名", Yellow, Black);
            c.Arrow(192, 100, fail ? 270 : 84, 92, Yellow);
            c.Text("切替 通常 " + x.V("rds.failover.time"), 140, 122, White, FontSize.Small);
        };

        /*------------------------------------------------ 7 費用 */
        Painters["s7_port"] = (c, t, x) =>
        {
            Bg(c, Navy);
            var h = (int)(t * 120) % 744;
            c.Window(14, 22, 356, 70, Black, Yellow);
            c.Text("Equinix TY2 専用 10G ポート時間", 22, 26, Yellow, FontSize.Small);
            c.Text($"{h} 時間 × {x.V("price.dx-10g")} USD", 22, 46, White);
            var price = decimal.TryParse(x.V("price.dx-10g"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : 0;
            c.Text($"= {h * price:N0} USD", 220, 46, Yellow);
            c.Text("通信が 0 でもかかる (月 744 時間なら " + (744 * price).ToString("N0") + " USD)", 22, 70, Silver, FontSize.Small);
            c.Sprite("coin", 30, 104, 2);
            c.Text("出典: Price List API (東京・EqTY2)", 60, 110, Green, FontSize.Small);
        };
        Painters["s7_dto"] = (c, t, x) =>
        {
            Topo(c, t, T.Dx, hide: T.Ipad);
            Flow(c, t, [PApp, PPrivEdge, PTgw, PDxgw, PEq, PHq], Red, 2.4);
            Flow(c, t, RouteOnPremToApp, Green, 2.4, 1.2);
            c.Label("AWS→オンプレ " + x.V("price.dx-dto") + " USD/GB", 4, 20, White, Red);
            c.Label("オンプレ→AWS 無料", 4, 34, Black, Green);
        };
        Painters["s7_flat"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Table(c, 14, 24, [170, 90, 96], [["10G の料金 (EqTY2)", "単価 USD/時", "月 744 時間"],
                ["従量 (ポート時間)", x.V("price.dx-10g"), Month(x.V("price.dx-10g"))],
                ["定額 ティア 1 (単一)", x.V("price.dx-flat10g"), Month(x.V("price.dx-flat10g"))],
                ["定額 ティア 1 (ペア 1 本)", x.V("price.dx-flat10g-pair"), Month(x.V("price.dx-flat10g-pair"))]], Navy, Black, (int)(t) % 3 + 1);
            c.Text("従量はこれに転送量 (GB) が加わる。定額はティアの範囲の転送が無料", 14, 80, White, FontSize.Small);
            c.Text("課金モードの変更は 6 か月で " + x.V("dx.flat.switch_limit") + " 回まで", 14, 96, Yellow, FontSize.Small);
            c.Text("ペアの 2 本目は追加料金なし (帯域は増えない)", 14, 110, Silver, FontSize.Small);
        };
        Painters["s7_budgets"] = (c, t, x) =>
        {
            Bg(c, Black);
            double?[] actual = [0.1, 0.2, 0.3, 0.42, 0.55, 0.66, null, null, null, null];
            Chart(c, 14, 22, 240, 90, actual, 0.8, 10, Green, "今月の費用 (例)");
            var p = P(t % 4, 0.5, 2);
            c.Line(14 + 3 + (int)(5 * 23.4), 22 + 88 - (int)(0.66 * 86), 14 + 3 + (int)(5 * 23.4 + 4 * 23.4 * p), 22 + 88 - (int)((0.66 + 0.25 * p) * 86), Orange, 2);
            c.Text("予測", 210, 30, Orange, FontSize.Small);
            if (p >= 1) c.Label("予測が予算超え → 通知", 120, 116, White, Red);
            Table(c, 262, 22, [110], [["更新"], ["1 日最大 3 回"], ["8〜12 時間おき"]]);
        };
        Painters["s7_cad"] = (c, t, x) =>
        {
            Bg(c, Black);
            double?[] spend = [.. Enumerable.Range(0, 20).Select(i => (double?)(i == 14 ? 0.9 : 0.35 + 0.05 * Math.Sin(i)))];
            Chart(c, 14, 22, 230, 80, spend, 0.7, (int)(t * 6) + 2, Sky, "日ごとの費用 (例)");
            if (t * 6 > 15)
            {
                c.Label("異常", 190, 30, White, Red);
                Table(c, 252, 22, [120], [["原因を掘る軸"], ["サービス"], ["アカウント"], ["リージョン"], ["使用タイプ"]]);
            }
            c.Text("機械学習でいつもと違う支出を見つける", 14, 110, White, FontSize.Small);
        };
        Painters["s7_co"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Sprite("server", 40, 40, 4);
            c.Text("いまのサイズ", 30, 84, White, FontSize.Small);
            c.Arrow(110, 60, 200, 60, Yellow);
            c.Sprite("server", 220, 50, 2);
            c.Text("提案", 222, 72, Green, FontSize.Small);
            Table(c, 14, 100, [150, 200], [["条件", "内容"], ["オプトイン", "必要"], ["分析する期間", "過去 " + x.V("co.14days")]]);
        };
        Painters["s7_support"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Paper(c, 30, 24, 320, 100, "サポートプランの変更 (公式の記載)", ["Developer Support: 2027-01-01 に終了", "Business Support: 2027-01-01 に終了", "", "→ 自社の契約を確かめる"], Red);
            if (Blink(t)) c.Label("要確認", 300, 30, White, Red);
        };
    }

    private static string Month(string hourly) =>
        decimal.TryParse(hourly, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var p) ? (p * 744).ToString("N0") + " USD" : "-";

    /// <summary>アラームの評価を、公式の決まり (AlarmEvaluator) で 1 点ずつ見せる。</summary>
    private static void AlarmStrip(PixelCanvas c, double t, string points, int n, int m, MissingData treat, string caption)
    {
        Bg(c, Navy);
        var series = AlarmEvaluator.ParsePoints(points);
        var shown = Math.Min(series.Count, 1 + (int)(t / 0.6));
        var timeline = AlarmEvaluator.Timeline(series, n, m, treat);
        c.Text($"N={n} (評価期間)  M={m} (ALARM に要る点)  欠けの扱い: {AlarmEvaluator.Name(treat)}", 10, 18, White, FontSize.Small);
        for (var i = 0; i < series.Count; i++)
        {
            var xx = 14 + i * 44;
            var on = i < shown;
            var col = !on ? Slate : series[i] switch { DataPoint.Bad => Red, DataPoint.Good => Green, _ => Black };
            c.Fill(xx, 38, 36, 26, col);
            c.Rect(xx, 38, 36, 26, Silver);
            c.TextCenter(on ? series[i] switch { DataPoint.Bad => "X", DataPoint.Good => "0", _ => "-" } : "", xx + 18, 44, White);
            if (on)
            {
                var st = timeline[i].State;
                var sc = st switch { AlarmState.Alarm => Red, AlarmState.Ok => Green, _ => Lavender };
                c.Label(st switch { AlarmState.Alarm => "ALARM", AlarmState.Ok => "OK", _ => "INSUF" }, xx, 70, Black, sc);
            }
        }
        if (shown > 0)
        {
            var r = timeline[shown - 1];
            var lines = PixelCanvas.Wrap(r.Reason, 360, FontSize.Small);
            for (var i = 0; i < lines.Count && i < 3; i++) c.Text(lines[i], 12, 94 + i * 11, Yellow, FontSize.Small);
            if (!r.Documented) c.Label("公式の表に無い組み合わせ (推定)", 12, 128, Black, Lavender);
        }
        c.Text(caption, 230, 128, Silver, FontSize.Small);
    }
}
