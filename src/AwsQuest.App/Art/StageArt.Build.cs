using AwsQuest.App.Engine;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Art;

/// <summary>新規構築 (8〜10) と検討事項 (11〜12) のコマ。</summary>
public static partial class StageArt
{
    private static void RegisterBuild()
    {
        /*------------------------------------------------ 8 設計図 */
        Painters["s8_request"] = (c, t, x) =>
        {
            Office(c, t, "hakase", "hero");
            Bubble(c, 120, 18, "社内からは専用線\n取引先からはインターネット", 106, 80);
            Tag(c, "依頼は想定", 300, 20, false);
        };
        Painters["s8_org"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Block(c, 142, 22, 100, 20, "管理アカウント", Plum);
            c.Text("ワークロードを置かない", 132, 46, Red, FontSize.Small);
            string[] ous = ["セキュリティ OU", "本番 OU", "開発 OU"];
            for (var i = 0; i < 3; i++)
            {
                var xx = 20 + i * 124;
                c.Line(192, 42, xx + 50, 70, Silver);
                Block(c, xx, 70, 100, 18, ous[i], Forest);
                Block(c, xx + 10, 98, 80, 16, i == 1 ? "新サービス" : "アカウント", i == 1 ? Orange : Slate, i == 1 ? Black : White);
            }
            c.Text("SCP は管理アカウントには効かない", 20, 124, Yellow, FontSize.Small);
        };
        Painters["s8_scp"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Rect(40, 24, 300, 110, Red);
            c.Text("SCP = 上限 (ガードレール)", 46, 26, Red, FontSize.Small);
            var p = 0.5 + 0.2 * Math.Sin(t * 2);
            c.Fill(60, 50, (int)(260 * p), 60, Green);
            c.Text("IAM / 許可セットで与えた権限", 66, 72, Black, FontSize.Small);
            c.Text("実際に使えるのは重なった部分だけ", 60, 116, White, FontSize.Small);
        };
        Painters["s8_ct"] = (c, t, x) =>
        {
            Bg(c, Navy);
            string[] kinds = ["予防", "検出", "プロアクティブ"];
            string[] impl = ["SCP・RCP・宣言型", "AWS Config ルール", "CloudFormation フック"];
            string[] when = ["操作の前に止める", "あとで違反を見つける", "作る前に検査"];
            for (var i = 0; i < 3; i++)
            {
                var xx = 12 + i * 124;
                c.Window(xx, 22, 116, 110, Black, i == (int)(t % 3) ? Yellow : Silver);
                c.Text(kinds[i], xx + 8, 28, Yellow);
                c.Text(impl[i], xx + 8, 54, White, FontSize.Small);
                c.Text(when[i], xx + 8, 80, Silver, FontSize.Small);
            }
        };
        Painters["s8_cfn"] = (c, t, x) =>
        {
            Bg(c, Black);
            (string, int)[] lines =
            [
                ("$ aws cloudformation create-change-set ...", White),
                ("変更セット new-service-v2", Silver),
                ("  Modify  AppSecurityGroup   (置き換えなし)", Yellow),
                ("  Add     AlbListenerRule", Green),
                ("  Modify  AppDatabase        置き換え: True  ← 注意", Red),
                ("→ 影響を確かめてから execute-change-set", Sky),
            ];
            TypedTerminal(c, t, 10, 20, 364, 100, "CloudFormation 変更セット (例)", lines);
            c.Sprite("scroll", 340, 124, 1);
        };
        Painters["s8_drift"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Paper(c, 20, 24, 150, 100, "テンプレート", ["Port: 8080", "From: 10.10.0.0/24", "From: 10.10.1.0/24"]);
            Paper(c, 214, 24, 150, 100, "実物 (コンソールで変更)", ["Port: 8080", "From: 10.10.0.0/24", "From: 0.0.0.0/0  !"], Red);
            if (Blink(t)) c.Label("DRIFTED", 160, 70, White, Red);
        };
        Painters["s8_delete"] = (c, t, x) =>
        {
            Bg(c, Navy);
            var p = P(t % 4, 0.5, 1.5);
            Block(c, 20, 30, 120, 18, "スタックを削除", Red);
            Table(c, 160, 30, [110, 104], [["リソース", "既定の DeletionPolicy"], ["EC2 / SG など", "Delete (消える)"], ["RDS DBCluster", "Snapshot"], ["指定すれば", "Retain (残す)"]], Navy, Black, p >= 1 ? 1 : -1);
            if (p >= 1) Cross(c, 60, 70, 12);
            c.Text("書かないと消える", 20, 104, Yellow, FontSize.Small);
        };
        Painters["s8_tags"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Table(c, 20, 30, [120, 120, 100], [["キー", "値", "判定"], ["Project", "new-service", "OK"], ["project", "new-service", "別のキー"], ["Owner", "情報システム部門", "OK"]], Navy, Black, 2);
            c.Text("キーも値も大文字と小文字を区別する", 20, 92, White, FontSize.Small);
            c.Text("→ タグポリシーで書き方をそろえる", 20, 106, Yellow, FontSize.Small);
        };

        /*------------------------------------------------ 9 新サービス */
        Painters["s9_layout"] = (c, t, x) =>
        {
            Topo(c, t, T.Alb | T.App);
            PathLine(c, t, RouteWeb, Yellow);
            Flow(c, t, RouteWeb, Yellow, 3.5);
            c.Label("ターゲットは IP (10.20.1.10)", 230, 64, Black, Yellow);
        };
        Painters["s9_alb"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Block(c, 20, 60, 70, 20, "ALB", Orange, Black);
            string[] tg = ["10.20.1.10", "10.20.2.10"];
            var allBad = t % 8 > 5;
            for (var i = 0; i < 2; i++)
            {
                var bad = allBad || (i == 1 && t % 8 > 2);
                Block(c, 250, 36 + i * 44, 100, 20, tg[i], bad ? Red : Forest);
                Flow(c, t, [(90, 70), (250, 46 + i * 44)], bad && !allBad ? Slate : Yellow, 1.2, i * 0.5);
            }
            Table(c, 20, 100, [110, 70], [["既定", "値"], ["間隔", x.V("alb.hc.interval")], ["異常まで", x.V("alb.hc.unhealthy") + " 回"]]);
            if (allBad) c.Label("全部異常 → fail open (全部に送る)", 120, 24, White, Red);
        };
        Painters["s9_asg"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Rect(150, 30, 220, 80, Silver);
            c.Text("Auto Scaling グループ", 156, 32, White, FontSize.Small);
            for (var i = 0; i < 3; i++) c.Sprite("server", 170 + i * 64, 54, 2);
            var p = P(t % 5, 1, 1.5);
            if (p > 0 && p < 1) Cross(c, 240, 58, 10);
            if (p >= 1) Check(c, 244, 60);
            Table(c, 10, 30, [130], [["既定のチェック"], ["EC2 ステータス"], ["予定イベント"], ["ELB は無視"]], Navy, Black, 3);
            c.Text("ELB のヘルスチェックは有効にして使う", 150, 118, Yellow, FontSize.Small);
        };
        Painters["s9_ebs"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Sprite("disk", 40, 44, 4);
            c.Text("gp3", 60, 96, Yellow);
            Table(c, 140, 40, [120, 110], [["料金に含まれる", "値"], ["IOPS", x.V("ebs.gp3.iops")], ["スループット", x.V("ebs.gp3.tput")], ["追加で最大", x.V("ebs.gp3.maxiops")]]);
            c.Text("容量に関係なくベースラインが付く", 140, 102, White, FontSize.Small);
        };
        Painters["s9_rds"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Sprite("db", 40, 40, 3);
            c.Sprite("lock", 62, 60, 1);
            Table(c, 120, 30, [140, 110], [["暗号化", "できるか"], ["作成するとき", "できる"], ["作成した後", "できない"], ["KMS キーの変更", "できない"], ["暗号化を外す", "できない"]], Navy, Black, (int)(t) % 4 + 1);
            c.Text("後から暗号化 = スナップショットの暗号化コピー / Blue/Green", 10, 100, Silver, FontSize.Small);
        };
        Painters["s9_s3"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Sprite("box", 40, 44, 3);
            c.Text("新しいバケット", 26, 84, White, FontSize.Small);
            Table(c, 130, 34, [130, 110], [["既定の設定", "状態"], ["パブリックアクセス", "ブロック"], ["暗号化", "SSE-S3"], ["ACL", "無効 (所有者強制)"]]);
            c.Text("2023-01-05 以降の新規オブジェクトは自動暗号化", 10, 100, Yellow, FontSize.Small);
        };
        Painters["s9_secrets"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Sprite("lock", 30, 44, 3);
            c.Text("Secrets Manager", 14, 78, White, FontSize.Small);
            var p = P(t % 4, 0.5, 1.5);
            c.Arrow(70, 58, 140, 58, Yellow);
            c.Sprite("db", 150, 38, 2);
            c.Text(p < 1 ? "パスワード v1" : "パスワード v2", 140, 74, p < 1 ? White : Green, FontSize.Small);
            c.Window(230, 30, 140, 70, Black, Sky);
            c.Text("ACM 証明書", 238, 34, Sky, FontSize.Small);
            c.Text("有効期間 " + x.V("acm.validity"), 238, 52, White, FontSize.Small);
            c.Text("DNS 検証 → 自動更新", 238, 70, Green, FontSize.Small);
        };
        Painters["s9_prefix"] = (c, t, x) =>
        {
            Topo(c, t, T.Dxgw);
            c.Window(4, 104, 190, 40, Black, Plum);
            c.Text("許可プレフィックス (想定)", 10, 106, Pink, FontSize.Small);
            c.Text("10.10.0.0/16", 10, 118, White, FontSize.Small);
            c.Text("10.20.0.0/16 ← オンプレへ広告", 10, 130, Blink(t) ? Yellow : White, FontSize.Small);
            Flow(c, t, [PDxgw, PEq, PHq], Pink, 2);
        };
        Painters["s9_check"] = (c, t, x) =>
        {
            Bg(c, Black);
            (string, int)[] lines =
            [
                ("Reachability Analyzer (例)", Silver),
                ("送信元 eni-alb (10.10.0.20) → 宛先 eni-app :8080", White),
                ("  ルート: 10.20.0.0/16 → TGW", Green),
                ("  TGW: 10.20.0.0/16 → 非公開 VPC", Green),
                ("  SG sg-app: 8080 from 10.10.0.0/24 許可", Green),
                ("結果: 到達可能", Yellow),
            ];
            TypedTerminal(c, t, 10, 20, 364, 100, "経路の分析", lines);
            c.Text("C キーの管理コンソール「経路」で試せる", 14, 128, Silver, FontSize.Small);
        };

        /*------------------------------------------------ 10 監視に組み込む */
        Painters["s10_alarms"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Block(c, 20, 40, 120, 20, "ターゲット追跡 CPU 50%", Forest);
            c.Arrow(140, 50, 200, 50, Yellow);
            Block(c, 200, 30, 160, 16, "AlarmHigh (自動作成)", Red);
            Block(c, 200, 54, 160, 16, "AlarmLow (自動作成)", Sky, Black);
            c.Text("アラームは Auto Scaling が作って管理する", 20, 96, White, FontSize.Small);
        };
        Painters["s10_dash"] = (c, t, x) =>
        {
            Bg(c, Black);
            double?[] a = [.. Enumerable.Range(0, 12).Select(i => (double?)(0.3 + 0.1 * Math.Sin(i + t)))];
            double?[] b = [.. Enumerable.Range(0, 12).Select(i => (double?)(0.9))];
            Chart(c, 8, 18, 180, 56, a, 0.8, 12, Green, "アプリ CPU");
            Chart(c, 196, 18, 180, 56, b, 1.0, 12, Sky, "ConnectionState");
            Chart(c, 8, 80, 180, 56, a, 0.7, 12, Orange, "ALB 応答時間");
            Chart(c, 196, 80, 180, 56, a, 0.9, 12, Pink, "RDS 接続数");
        };
        Painters["s10_logs"] = (c, t, x) =>
        {
            Bg(c, Black);
            (string, int)[] lines =
            [
                ("fields @timestamp, @message", Sky),
                ("| filter @message like /ERROR/", Sky),
                ("| stats count(*) by bin(5m)", Sky),
                ("09:00  3", White),
                ("09:05  27   ← 急増", Red),
                ("09:10  4", White),
            ];
            TypedTerminal(c, t, 10, 20, 364, 92, "Logs Insights (例)", lines);
            c.Text("保持期間は既定で無期限 → ロググループごとに決める", 14, 120, Yellow, FontSize.Small);
        };
        Painters["s10_change"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Window(14, 22, 356, 112, Black, Silver);
            c.Text("Change Calendar (例)", 22, 26, White, FontSize.Small);
            for (var d = 0; d < 14; d++)
            {
                var closed = d is 3 or 4 or 10;
                Block(c, 22 + d * 24, 44, 22, 22, (d + 1).ToString(), closed ? Red : Forest);
            }
            c.Text("赤 = 作業しない日 (決算・繁忙など想定)", 22, 76, Red, FontSize.Small);
            c.Text("Change Manager は 2025-11-07 から新規受付終了", 22, 98, Yellow, FontSize.Small);
        };
        Painters["s10_runbook"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Table(c, 10, 22, [130, 120, 114], [["見るもの", "合図", "最初の一手 (想定)"],
                ["ConnectionState", "0 = down", "AWS Health と回線を確認"],
                ["VIF の BGP 状態", "0 = down", "経路数の上限を確認"],
                ["StatusCheckFailed_System", "1", "停止・起動で移す"],
                ["予算の予測", "超え", "Cost Explorer で内訳"],
                ["GuardDuty 検出", "新規", "重要度で振り分け"]], Navy, Black, (int)(t) % 5 + 1);
            c.Text("管理コンソールの「運用表」に一覧", 10, 120, Yellow, FontSize.Small);
        };
        Painters["s10_wa"] = (c, t, x) =>
        {
            Bg(c, Navy);
            string[] p = ["運用上の優秀性", "セキュリティ", "信頼性", "パフォーマンス効率", "コスト最適化", "持続可能性"];
            for (var i = 0; i < 6; i++)
            {
                var xx = 14 + i * 60;
                c.Fill(xx, 40, 50, 80, i == (int)(t * 1.5) % 6 ? Yellow : Silver);
                c.Rect(xx, 40, 50, 80, Black);
                var lines = PixelCanvas.Wrap(p[i], 46, FontSize.Small);
                for (var k = 0; k < lines.Count; k++) c.Text(lines[k], xx + 3, 46 + k * 11, Black, FontSize.Small);
            }
            c.Fill(8, 120, 368, 8, Brown);
            c.Fill(8, 32, 368, 8, Brown);
        };

        /*------------------------------------------------ 11 iPad */
        Painters["s11_request"] = (c, t, x) =>
        {
            Office(c, t, "hakase", "hero");
            c.Sprite("tablet", 110, 60, 2);
            Bubble(c, 120, 18, "社外で iPad から\n社内アプリを見たい", 106, 80);
            Tag(c, "依頼は想定", 300, 20, false);
        };
        Painters["s11_now"] = (c, t, x) =>
        {
            Topo(c, t, T.Ipad);
            var p = P(t % 3, 0.2, 1.2);
            Packet(c, L(PIpad.X, 196, p), L(PIpad.Y, 108, p), L(PIpad.X, 196, p), L(PIpad.Y, 108, p), 1, Pink);
            if (p >= 1) Cross(c, 192, 102, 9);
            c.Label("非公開 VPC に入口が無い", 90, 128, White, Red);
        };
        Painters["s11_cvpn"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Sprite("tablet", 30, 44, 4);
            c.Text("iPad", 40, 100, White, FontSize.Small);
            Block(c, 100, 44, 120, 20, "OpenVPN アプリ", Slate);
            Paper(c, 100, 72, 120, 40, "設定ファイル (.ovpn)", ["管理者から受け取る"]);
            Flow(c, t, [(220, 54), (300, 54)], Pink, 1.4);
            Block(c, 300, 40, 74, 28, "Client VPN", Pink, Black);
            Tag(c, "AWS 利用者ガイドに iOS の手順", 100, 120, true);
        };
        Painters["s11_cvpn2"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Table(c, 10, 22, [150, 214], [["AWS 提供クライアント", "公式の記載"],
                ["対応 OS", "Windows / macOS / Ubuntu"],
                ["iOS / iPadOS 版", "ダウンロードページに無い"],
                ["SAML (SSO)", "AWS 提供クライアントが必須"],
                ["デバイスポスチャ", "AWS 提供クライアント 6.2.0 以降"]], Navy, Black, (int)(t) % 4 + 1);
            c.Text("→ iPad では SAML とポスチャが使えない", 10, 92, Red, FontSize.Small);
        };
        Painters["s11_cvpn3"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Table(c, 10, 22, [150, 90, 124], [["認証の方式", "iPad", "根拠"],
                ["相互認証 (証明書)", "条件付き", "OpenVPN アプリの手順"],
                ["Active Directory", "未確認", "iOS での明記なし"],
                ["SAML フェデレーション", "不可", "AWS 提供クライアント必須"]], Navy, Black, (int)(t) % 3 + 1);
            for (var i = 0; i < 4; i++) c.Sprite("person", 20 + i * 30, 96, 1);
            Cross(c, 112, 98, 7);
            c.Text("証明書は 1 人ずつ → 個別に失効できる", 150, 104, Yellow, FontSize.Small);
        };
        Painters["s11_tgw"] = (c, t, x) =>
        {
            Topo(c, t, T.Tgw | T.Ipad);
            var path = new (int X, int Y)[] { PIpad, (148, 60), PTgw, PPrivEdge, PApp };
            PathLine(c, t, path, Pink);
            Flow(c, t, path, Pink, 3);
            c.Window(4, 108, 190, 36, Black, Pink);
            c.Text("TGW に直接アタッチ (検討案)", 8, 110, Pink, FontSize.Small);
            c.Text("送信元 IP のまま → VPC に戻り経路", 8, 122, White, FontSize.Small);
        };
        Painters["s11_va"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Sprite("tablet", 24, 22, 3);
            c.Text("ブラウザー", 18, 64, White, FontSize.Small);
            Flow(c, t, [(60, 42), (160, 42)], Green, 1.4);
            Block(c, 160, 28, 90, 28, "Verified Access", Green, Black);
            c.Text("要求ごとに評価", 160, 60, White, FontSize.Small);
            Flow(c, t, [(250, 42), (330, 42)], Green, 1.4, 0.7);
            c.Sprite("app", 334, 30, 2);
            Table(c, 10, 84, [140, 150], [["種類", "iPad"], ["Web (HTTP/HTTPS)", "名指しの記載なし"], ["非 HTTP (TCP 等)", "クライアントは Mac/Win"]]);
        };
        Painters["s11_ws"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Sprite("tablet", 24, 22, 3);
            Flow(c, t, [(60, 42), (200, 42)], Sky, 1.6);
            c.Fill(200, 20, 170, 56, Black);
            c.Rect(200, 20, 170, 56, Sky);
            c.Text("WorkSpaces の画面", 206, 24, Sky, FontSize.Small);
            c.Sprite("app", 250, 40, 2);
            Table(c, 10, 84, [120, 120, 124], [["方式", "iPad", "状況"], ["DCV + Web Access", "Safari・Chrome", "使える"], ["PCoIP + iPad アプリ", "使える", "新規受付終了"]]);
        };
        Painters["s11_wsa"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Table(c, 10, 22, [180, 184], [["サービス", "公式の記載 (調査時)"],
                ["WorkSpaces Applications", "iPad の Safari・Chrome で接続可"],
                ["(旧 AppStream 2.0)", "iOS 11 以降・1024x768 以上"],
                ["WorkSpaces Secure Browser", "2026-10-29 に新規受付終了"],
                ["WorkSpaces Pools", "2026-07-31 から新規受付なし"]], Navy, Black, Blink(t) ? 3 : 1);
            c.Text("終了予定の多い分野 → 公式の確認が欠かせない", 10, 96, Yellow, FontSize.Small);
        };
        Painters["s11_cost"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Table(c, 10, 22, [200, 80, 84], [["東京 (Price List API)", "USD", "単位"],
                ["Client VPN 関連付け", x.V("price.cvpn-assoc"), "時間"],
                ["Client VPN 接続", x.V("price.cvpn-conn"), "接続・時間"],
                ["Verified Access (Web アプリ)", x.V("price.va-app"), "アプリ・時間"],
                ["Site-to-Site VPN (参考)", x.V("price.s2s-conn"), "接続・時間"]], Navy, Black, (int)(t) % 4 + 1);
            c.Text("例: 関連付け 1 つを 1 か月 (744 時間) = " + Month(x.V("price.cvpn-assoc")), 10, 90, White, FontSize.Small);
            c.Text("WorkSpaces は別料金体系 (この表には含めていない)", 10, 104, Silver, FontSize.Small);
        };
        Painters["s11_decide"] = (c, t, x) =>
        {
            Bg(c, Navy);
            string[] q = ["使うアプリは Web だけ？", "認証はどれ？ (SSO / 証明書)", "iPad の管理 (MDM) は？", "画面だけ送れば足りる？"];
            for (var i = 0; i < q.Length; i++)
            {
                Block(c, 20, 26 + i * 26, 220, 18, q[i], i == (int)(t) % 4 ? Plum : Slate);
            }
            c.Sprite("tablet", 280, 40, 4);
            c.Text("C キー → iPad 案", 260, 100, Yellow, FontSize.Small);
        };

        /*------------------------------------------------ 12 鮮度 */
        Painters["s12_change"] = (c, t, x) =>
        {
            Bg(c, Black);
            (string, int)[] lines =
            [
                ("Direct Connect Release Notes (RSS)", Silver),
                ("2026-09-15  Flat-rate billing for dedicated connections", Yellow),
                ("2026-07-30  BGP route visibility", Yellow),
                ("2026-06-30  GDS No. 3 Data Center, Shenzhen end of support", White),
                ("2025-07-24  Support for long ASN", White),
            ];
            TypedTerminal(c, t, 10, 20, 364, 76, "更新履歴", lines);
            c.Text("調査のあいだにも機能が加わっている", 14, 104, White, FontSize.Small);
        };
        Painters["s12_sources"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Paper(c, 20, 22, 200, 112, "事実 1 件の持ち方", ["日本語: ConnectionState は 1 が up", "出典: monitoring-cloudwatch.html", "一節: (英文をそのまま)", "値: -", "状態: 公式確認"]);
            c.Text(x.Facts.Value("catalog.sources") + " ページ", 240, 40, Yellow);
            c.Text(x.Facts.Value("catalog.facts") + " 件", 240, 62, Yellow);
            c.Sprite("file", 300, 90, 2);
        };
        Painters["s12_md"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Text(".../UserGuide/limits.html", 20, 34, White, FontSize.Small);
            c.Arrow(140, 50, 140, 70, Yellow);
            c.Text(".../UserGuide/limits.md", 20, 76, Yellow, FontSize.Small);
            Terminal(c, 200, 24, 176, 96, "limits.md", [("# Direct Connect quotas", Sky), ("| Component | Quota |", Silver), ("| Transit VIFs ... | 4 |", White)]);
            c.Text("公式の Markdown 版を比べる", 20, 104, White, FontSize.Small);
        };
        Painters["s12_rss"] = (c, t, x) =>
        {
            Bg(c, Navy);
            string[] s = ["ドキュメント本文 (.md)", "Release notes (RSS)", "What's New (RSS)", "Price List API (CSV)"];
            for (var i = 0; i < s.Length; i++)
            {
                Block(c, 20, 26 + i * 26, 160, 18, s[i], Slate);
                Flow(c, t, [(180, 35 + i * 26), (260, 70)], Yellow, 1.5, i * 0.35);
            }
            c.Sprite("eye", 264, 58, 3);
            c.Text("公式情報の確認", 260, 90, Yellow, FontSize.Small);
        };
        Painters["s12_verdict"] = (c, t, x) =>
        {
            Bg(c, Navy);
            Table(c, 14, 24, [120, 236], [["判定", "意味"], ["変化なし", "本文も一節も同じ"], ["本文に変化", "本文は変わったが一節は残る"], ["要確認", "一節が見つからない・値が変わった"], ["取得失敗", "取れなかった (基準はそのまま)"]], Navy, Black, 3);
            c.Text("要確認 → 差分と近い行を見て「反映」", 14, 92, Yellow, FontSize.Small);
            c.Text("反映した値はすぐに台詞へ", 14, 106, White, FontSize.Small);
        };
        Painters["s12_routine"] = (c, t, x) =>
        {
            Bg(c, Navy);
            c.Window(20, 24, 200, 100, Black, Orange);
            c.Text("U キー: 公式情報の確認", 28, 30, Orange, FontSize.Small);
            c.Text("R: 報告書 (HTML) を書き出す", 28, 52, White, FontSize.Small);
            c.Text("A: 要確認を反映", 28, 66, White, FontSize.Small);
            c.Sprite("file", 250, 50, 3);
            c.Text("チームで共有", 246, 92, White, FontSize.Small);
        };
    }
}
