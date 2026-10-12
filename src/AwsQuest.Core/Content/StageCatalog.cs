using AwsQuest.Core.Game;

namespace AwsQuest.Core.Content;

/// <summary>
/// 全 12 ステージの台本。Scene はアニメーションの種類 (App 側の StageArt が描く)。
/// 台詞は 1 コマ 3 行 (全角 29 文字 × 3 行) に収まる長さにしてある。
/// 事実は 2026-10-12 に AWS 公式サイト (docs.aws.amazon.com・aws.amazon.com・Price List API) で確かめたもの。
/// {key} は公式情報カタログの値に置き換わり、Refs と合わせて「その台詞の拠りどころ」になる。
/// 題材の会社の細部 (アドレス・機器の置き方・依頼の内容) は想定で、台詞でもそう言う。
/// </summary>
public static class StageCatalog
{
    public const string Senpai = "先輩";
    public const string You = "あなた";
    public const string Boss = "部長";
    public const string Cw = "CloudWatch";

    public static IReadOnlyList<Stage> All { get; } = Build();

    public static Stage Get(int no) => All.First(s => s.No == no);

    static StageCatalog()
    {
        // 新規構築と検討事項の章は、運用監視を終えていなくても始められる
        foreach (var s in All.Where(s => s.Phase is Phase.Build or Phase.Plan).GroupBy(s => s.Phase).Select(g => g.Min(s => s.No)))
            GameProgress.ChapterStarts.Add(s);
    }

    private static List<Stage> Build() =>
    [
        new Stage
        {
            No = 1, Title = "着任 ～基盤の地図～", MapName = "着任の港", Phase = Phase.Arrival,
            Goal = "担当する基盤の全体 (専用線・2 つの VPC・VPN なし) をつかむ",
            Beats =
            [
                new("s1_office", Senpai, "ようこそ。今日から君がこの会社の AWS 管理者だ。仕事は 2 つ。いま動いている基盤の運用監視と、新しいサービスの構築だよ。"),
                new("s1_map", Senpai, "本社のネットワークは、Equinix TY2 (東京) の Direct Connect で AWS につながっている。TY2 の関連リージョンは東京だ。", ["dx.loc.ty2"]),
                new("s1_vpcs", Senpai, "VPC は 2 つ。インターネットに面した部品は公開 VPC、アプリと DB は非公開 VPC。公開と非公開を VPC ごと分けているんだ。"),
                new("s1_subnet", Senpai, "サブネットの種類は経路で決まる。インターネットゲートウェイへの直接の経路があれば公開、無ければ非公開。名前では決まらない。", ["vpc.subnet.type_by_routing", "vpc.subnet.public"]),
                new("s1_tgw", Senpai, "2 つの VPC と専用線は Transit Gateway で束ねている、という想定で進める。CIDR が重なる VPC 同士は TGW で結べない。", ["tgw.regional_router", "tgw.vpc.no_overlap"]),
                new("s1_novpn", Senpai, "インターネット VPN は今は無い。だから社外の端末からは社内のアプリに入れない。これは後で検討事項として出てくる。"),
                new("s1_assume", Senpai, "アドレスや機器の置き方は、AWS の公開資料にある一般的な形を当てはめた想定だ。画面に「想定」とあるところは自社の設計書で確かめてくれ。"),
                new("s1_fresh", Senpai, "AWS の仕様はよく変わる。このゲームの事実は {catalog.date} に公式サイトで確かめた。U キーで、いまの公式と比べられる。"),
            ],
            Quiz =
            [
                new("「公開サブネット」と呼ばれる条件は？", ["インターネットゲートウェイへの直接の経路がある", "名前に public が付いている", "パブリック IP を持つ EC2 がある"], 0,
                    "サブネットの種類はルーティングで決まる。IGW への直接の経路があるのが公開サブネット。", ["vpc.subnet.type_by_routing"]),
                new("この会社の本社と AWS をつないでいるのは？", ["Equinix 経由の Direct Connect", "インターネット VPN", "VPC ピアリング"], 0,
                    "Equinix TY2 の Direct Connect。インターネット VPN は今は無い (検討事項)。"),
                new("CIDR が重なる 2 つの VPC を Transit Gateway で結ぶと？", ["ルーティングできない", "自動で NAT される", "片方が優先される"], 0,
                    "Transit Gateway は CIDR が同じ・重なる VPC 間のルーティングに対応しない。", ["tgw.vpc.no_overlap"]),
            ],
            Terms =
            [
                new("VPC", "AWS の中に作る自分専用のネットワーク。この会社では公開用と非公開用の 2 つに分けている。", 1),
                new("サブネット", "VPC を区切った範囲。1 つの AZ の中に収まる。公開か非公開かは経路で決まる。", 1),
                new("Direct Connect", "自社のネットワークと AWS を専用線でつなぐサービス。この会社は Equinix TY2 で接続。", 1),
                new("Transit Gateway", "VPC やオンプレのネットワークを束ねる、リージョンの仮想ルーター。", 1),
                new("想定", "この題材で、補足に無い細部を一般的な形で埋めたところ。実物は自社の設計書で確かめる。", 1),
            ],
        },
        new Stage
        {
            No = 2, Title = "専用線の見張り ～Direct Connect～", MapName = "専用線の灯台", Phase = Phase.Operate,
            Goal = "Equinix 経由の専用線の仕組みと、見張りどころを知る",
            Beats =
            [
                new("s2_xc", Senpai, "専用線は、Equinix の建物の中で自社の機器と AWS の機器をクロスコネクトでつないでいる。依頼には AWS が出す LOA-CFA が要る。", ["dx.loa.purpose", "dx.xc.ty2"]),
                new("s2_loa", Senpai, "LOA-CFA は {dx.xc.loa_expire} 日以内にクロスコネクトを終えないと失効する。課金はポートが有効になった時か、発行 90 日後の早い方からだ。", ["dx.billing.start"]),
                new("s2_vif", Senpai, "専用線の上には仮想インターフェース (VIF) を作る。Transit Gateway につなぐのはトランジット VIF で、専用接続 1 本に {dx.quota.transit_vif.per_dedicated} 個まで。", ["dx.vif.transit"]),
                new("s2_bgp", Senpai, "VIF の上で BGP が経路を交換する。オンプレから広告できる経路は既定で {dx.bgp.private.routes} まで。超えるとセッションが idle になり DOWN と出る。", ["dx.bgp.private.over_limit"]),
                new("s2_metrics", Cw, "見張りは私の役目。ConnectionState は 1 が up、0 が down。VIF の BGP も VirtualInterfaceBgpStatus で 1 と 0。間隔は既定で {dx.cw.interval} 分だ。", ["dx.cw.connection_state", "dx.cw.vif_bgp_status"]),
                new("s2_maint", Senpai, "AWS 側の計画メンテナンスは {dx.maint.planned_14d} 日前に予定され、AWS Health で知らせが来る。冗長な接続を同時に落とす計画は組まれない。", ["dx.maint.never_both", "dx.maint.health"]),
                new("s2_resilience", Senpai, "AWS の回復性モデルでは、最大回復性で SLA {dx.resiliency.max} を狙う。複数のロケーションで別々の機器に終端する形だ。", ["dx.resiliency.max.detail"]),
                new("s2_backup", Senpai, "専用線の予備に Site-to-Site VPN を使う手もある。Transit Gateway では、同じ宛先なら Direct Connect の経路が VPN より優先される。", ["tgw.prio.dxgw_before_vpn", "dx.flat.single_vpn"]),
            ],
            Quiz =
            [
                new("ConnectionState が 0 のとき、意味するのは？", ["接続が down", "接続が up", "データが無い"], 0,
                    "ConnectionState は 1 が up、0 が down。", ["dx.cw.connection_state"]),
                new("オンプレからトランジット VIF に広告できる経路 (既定) は？", ["{dx.bgp.private.routes} まで", "1,000 まで", "上限なし"], 0,
                    "既定は IPv4・IPv6 それぞれ {dx.bgp.private.routes}。超えると BGP が idle になる。", ["dx.bgp.private.routes"]),
                new("LOA-CFA の役割は？", ["クロスコネクトを発注するための接続許可書", "BGP の設定ファイル", "月々の請求書"], 0,
                    "LOA-CFA は AWS への接続許可書。事業者がクロスコネクトを発注するのに必要。", ["dx.loa.purpose"]),
            ],
            Terms =
            [
                new("クロスコネクト", "データセンターの中で、自社の機器と AWS の機器を結ぶ配線。Equinix TY2 では Equinix に依頼する。", 2),
                new("LOA-CFA", "AWS が出す接続許可書。90 日以内にクロスコネクトを終えないと失効する。", 2),
                new("VIF (仮想インターフェース)", "専用線の上に作る論理的な接続。プライベート・パブリック・トランジットの 3 種類。", 2),
                new("BGP", "経路を交換する仕組み。VIF ごとに 1 本のセッションを張る。", 2),
                new("ConnectionState", "Direct Connect の CloudWatch メトリクス。1 が up、0 が down。", 2),
            ],
        },
        new Stage
        {
            No = 3, Title = "2 つの VPC ～経路を読む～", MapName = "経路の森", Phase = Phase.Operate,
            Goal = "2 つの VPC の間を通信がどう流れ、どこで止まるか読む",
            Beats =
            [
                new("s3_rt", Senpai, "通信の行き先はルートテーブルが決める。一致する経路が複数あれば、一番細かいものが勝つ。これを最長一致という。", ["vpc.rt.longest_prefix"]),
                new("s3_tgwrt", Senpai, "Transit Gateway にもルートテーブルがある。各アタッチメントは 1 つの表に関連付け、経路は複数の表へ伝播できる。", ["tgw.one_assoc"]),
                new("s3_egress", Senpai, "非公開 VPC からインターネットへの通信は、TGW を通って公開 VPC の NAT ゲートウェイから出る形にしている (想定)。", ["wp.egress.vpc", "vpc.nat.dx_needs_tgw"]),
                new("s3_nat", Senpai, "NAT ゲートウェイは 1 つの AZ に作られる。1 つの IP で同じ宛先へ同時 {vpc.nat.55000} 接続まで。外から接続を始めることはできない。", ["vpc.nat.zonal", "vpc.nat.purpose"]),
                new("s3_sg", Senpai, "守りは 2 段。セキュリティグループはステートフルで許可ルールだけ。ネットワーク ACL はステートレスで、番号の小さいルールから評価する。", ["vpc.cmp.rule_type", "vpc.cmp.eval", "vpc.cmp.return"]),
                new("s3_flow", Senpai, "通らない通信を調べるならフローログ。拒否された記録は action が REJECT になる。集約は既定 10 分、1 分にもできる。", ["fl.action_reject", "fl.max_10min"]),
                new("s3_ra", Senpai, "設定だけで経路を確かめるなら Reachability Analyzer。届かないときは、止めている部品を教えてくれる。管理コンソールの「経路」で練習しよう。", ["ra.blocking"]),
            ],
            Quiz =
            [
                new("10.20.0.0/16 と 0.0.0.0/0 の両方に一致する宛先が使う経路は？", ["10.20.0.0/16 (細かい方)", "0.0.0.0/0", "先に登録した方"], 0,
                    "最長一致。一番具体的な経路で転送される。", ["vpc.rt.longest_prefix"]),
                new("セキュリティグループについて正しいのは？", ["ステートフルで許可ルールだけ", "拒否ルールを書ける", "番号の小さい順に評価する"], 0,
                    "拒否ルールと番号順の評価はネットワーク ACL の特徴。", ["vpc.cmp.rule_type", "vpc.cmp.eval"]),
                new("VPC フローログで、拒否された通信の action は？", ["REJECT", "DENY", "DROP"], 0,
                    "セキュリティグループやネットワーク ACL で許可されなかった通信は REJECT。", ["fl.action_reject"]),
            ],
            Terms =
            [
                new("ルートテーブル", "サブネットから出る通信の行き先を決める表。最長一致で選ぶ。", 3),
                new("NAT ゲートウェイ", "非公開側から外へ出る通信のための変換装置。外から接続を始めることはできない。", 3),
                new("セキュリティグループ", "インスタンス単位の守り。ステートフルで、許可ルールだけを書く。", 3),
                new("ネットワーク ACL", "サブネット単位の守り。ステートレスで、許可と拒否を番号順に評価する。", 3),
                new("VPC フローログ", "通信の記録。拒否されたものは REJECT。DNS への問い合わせなど記録されない通信もある。", 3),
                new("Reachability Analyzer", "設定を分析して、送信元から宛先へ届くか、どこで止まるかを示すツール。", 3),
            ],
        },
        new Stage
        {
            No = 4, Title = "監視の目 ～CloudWatch～", MapName = "監視塔", Phase = Phase.Operate,
            Goal = "メトリクス・アラーム・欠けたデータの扱いを知る",
            Beats =
            [
                new("s4_metrics", Cw, "私はメトリクスを集める。EC2 は既定で基本モニタリング。ステータスチェックは 1 分、それ以外は 5 分間隔で、料金はかからない。", ["ec2.mon.basicDefault", "ec2.mon.basic"]),
                new("s4_agent", Cw, "メモリやディスクの使用率は OS の中の話だ。CloudWatch エージェントを入れると mem_used_percent や disk_used_percent を送れる。", ["cw.agent.memUsedPct", "cw.agent.diskUsedPct"]),
                new("s4_retention", Cw, "データは粒度ごとに保持期間が違う。1 分値は {cw.retention.1min}、5 分値は {cw.retention.5min}、1 時間値は {cw.retention.1hour} 残る。"),
                new("s4_alarm", Cw, "アラームの状態は OK・ALARM・INSUFFICIENT_DATA の 3 つ。N 回の評価のうち M 回超えたら ALARM、という「M out of N」も作れる。", ["cw.alarm.insufficient", "cw.alarm.mOutOfN"]),
                new("s4_missing", Cw, "データが欠けたときの扱いは 4 通り。既定の missing は、評価範囲が全部欠けると INSUFFICIENT_DATA になる。", ["cw.missing.missing", "cw.missing.notBreaching"]),
                new("s4_status", Senpai, "EC2 のステータスチェックは毎分動く。AWS 側の問題ならシステムステータスチェックが失敗し、StatusCheckFailed_System が上がる。", ["ec2.status.everyMinute", "ec2.status.metricSystem"]),
                new("s4_recover", Senpai, "簡易自動復旧は起動時に既定で有効だ。ただし復旧するとメモリの中身は消え、OS の稼働時間はゼロから始まる。", ["ec2.recover.simplifiedDefault", "ec2.recover.ramLost"]),
                new("s4_composite", Senpai, "通知が多すぎると誰も見なくなる。複合アラームなら、まとめた単位でだけ動かしてノイズを減らせる。", ["cw.composite.noise"]),
                new("s4_lab", Senpai, "欠けたデータの扱いは公式の表どおりに再現してある。管理コンソールの「アラーム」で M・N・扱いを変えて確かめよう。", ["cw.alarm.datapoints"]),
            ],
            Quiz =
            [
                new("基本モニタリングで、ステータスチェック以外のメトリクスの間隔は？", ["5 分", "1 分", "10 秒"], 0,
                    "基本モニタリングはステータスチェックが 1 分、その他が 5 分。詳細モニタリングで 1 分にできる。", ["ec2.mon.basic", "ec2.mon.detailed"]),
                new("既定の扱い (missing) で、評価範囲のデータが全部欠けると？", ["INSUFFICIENT_DATA", "ALARM", "OK"], 0,
                    "missing は、評価範囲がすべて欠けると INSUFFICIENT_DATA になる。", ["cw.missing.missing"]),
                new("EC2 のメモリ使用率を CloudWatch で見るには？", ["CloudWatch エージェントで送る", "詳細モニタリングを有効にする", "何もしなくてよい"], 0,
                    "エージェントで mem_used_percent を集められる。詳細モニタリングは間隔を 1 分にするもの。", ["cw.agent.memUsedPct", "ec2.mon.detailed"]),
            ],
            Terms =
            [
                new("メトリクス", "時刻ごとの数値の並び。粒度ごとに保持期間が違う (1 分値は 15 日など)。", 4),
                new("CloudWatch エージェント", "OS の中からメモリ・ディスクなどのメトリクスやログを集めて送るソフト。", 4),
                new("M out of N", "直近 N 個のデータ点のうち M 個がしきい値を超えたら ALARM にする設定。連続でなくてよい。", 4),
                new("INSUFFICIENT_DATA", "アラームの状態の 1 つ。データが足りず判定できない。", 4),
                new("複合アラーム", "ほかのアラームの状態を組み合わせて判定するアラーム。通知のノイズを減らせる。", 4),
                new("ステータスチェック", "EC2 を毎分確かめる仕組み。システム・インスタンス・EBS・アプリの 4 種類。", 4),
            ],
        },
        new Stage
        {
            No = 5, Title = "記録と変化 ～CloudTrail・Config～", MapName = "記録の書庫", Phase = Phase.Operate,
            Goal = "誰が何を変えたか・設定が守られているか・AWS 側の予定を追う",
            Beats =
            [
                new("s5_trail", Senpai, "「誰がいつ何を変えたか」は CloudTrail。既定で有効で、イベント履歴で過去 {ct.history.90days}の管理イベントが見られる。", ["ct.history.default"]),
                new("s5_trail2", Senpai, "90 日より長く残すなら証跡 (トレイル) を作る。S3 のオブジェクト操作のようなデータイベントは、既定では記録されない。", ["ct.history.ongoing", "ct.data.notDefault"]),
                new("s5_config", Senpai, "AWS Config は「あるべき設定」をルールにして、リソースが守っているか評価する。ルールと修復をまとめたのがコンフォーマンスパック。", ["config.rules.what", "config.cp.what"]),
                new("s5_eb", Senpai, "イベントを拾って通知や自動処理につなぐのが EventBridge のルール。1 つのルールから複数の宛先へ同時に送れる。", ["eb.rule.what"]),
                new("s5_health", Senpai, "AWS 側の障害や予定は AWS Health。追加料金なしで EventBridge でも受け取れる。専用線のメンテナンスの知らせもここから来る。", ["health.eventbridge.free", "dx.maint.health"]),
                new("s5_sched", Senpai, "EC2 も、AWS の都合で再起動や停止が予定されることがある。そのときはアカウントのメールアドレスに前もって知らせが来る。", ["ec2.sched.what", "ec2.sched.email"]),
            ],
            Quiz =
            [
                new("CloudTrail のイベント履歴で見られるのは？", ["過去 90 日の管理イベント", "過去 1 年のすべてのイベント", "過去 7 日のデータイベント"], 0,
                    "イベント履歴はリージョンごとに過去 90 日の管理イベント。長く残すなら証跡を作る。", ["ct.history.90days"]),
                new("AWS Config のルールがすることは？", ["リソースの設定があるべき姿か評価する", "API の呼び出しを記録する", "料金を予測する"], 0,
                    "Config ルールは理想的な構成を表し、リソースの構成を評価する。", ["config.rules.what"]),
                new("AWS Health のイベントを EventBridge で受け取る費用は？", ["追加料金なし", "1 件ごとに課金", "上位のサポート契約が必要"], 0,
                    "すべての顧客が追加料金なしで EventBridge 経由で受け取れる。", ["health.eventbridge.free"]),
            ],
            Terms =
            [
                new("CloudTrail", "AWS の操作の記録。既定で有効。イベント履歴は過去 90 日の管理イベント。", 5),
                new("証跡 (トレイル)", "CloudTrail の記録を継続して S3 などに残す設定。", 5),
                new("AWS Config", "リソースの設定を記録し、ルールで評価するサービス。", 5),
                new("EventBridge", "イベントを受けて、条件に合うものを宛先 (通知・自動処理) へ送る仕組み。", 5),
                new("AWS Health", "AWS 側の障害・メンテナンス・予定の知らせ。設定不要で使える。", 5),
            ],
        },
        new Stage
        {
            No = 6, Title = "守りと手当て ～GuardDuty・SSM～", MapName = "守りの砦", Phase = Phase.Operate,
            Goal = "脅威の検知・ポートを開けない保守・バックアップを知る",
            Beats =
            [
                new("s6_gd", Senpai, "GuardDuty は CloudTrail・VPC フローログ・DNS のログを独立した複製で読む。だから自分でフローログを用意しなくても分析が始まる。", ["gd.src.ctIndependent", "gd.src.flow", "gd.src.dns"]),
                new("s6_sh", Senpai, "GuardDuty は全リージョンでの有効化が推奨されている。Security Hub CSPM はベストプラクティスに照らして評価し、検出結果も集める。", ["gd.allRegions", "sh.cspm.what", "sh.cspm.findings"]),
                new("s6_ssm", Senpai, "サーバーの保守は Session Manager で。受信ポートを開けなくてよく、踏み台も SSH 鍵の管理も要らない。", ["ssm.session.noInbound"]),
                new("s6_vpce", Senpai, "非公開 VPC から使うなら ssm・ssmmessages などのエンドポイントを置く。SSM Agent {ssm.vpce.ec2messages} 以降は ssmmessages を使う。", ["ssm.vpce.privatelink", "ssm.vpce.ssmmessages"]),
                new("s6_patch", Senpai, "パッチはメンテナンスウィンドウで時間を決めて当てる。設定方法は Quick Setup のパッチポリシーが推奨だ。", ["ssm.mw.what", "ssm.patch.policy"]),
                new("s6_backup", Senpai, "バックアップは AWS Backup のプランで。Vault Lock のコンプライアンスモードは、猶予期間が過ぎると誰も、AWS も変えられない。", ["backup.plan.what", "backup.lock.compliance", "backup.lock.grace"]),
                new("s6_rds", Senpai, "RDS の自動バックアップは 0〜35 日で保持できる。マルチ AZ のフェイルオーバーは通常 {rds.failover.time}で、DNS の向き先が変わる。", ["rds.retention.range", "rds.failover.dns"]),
            ],
            Quiz =
            [
                new("Session Manager を使うと、要らなくなるものは？", ["受信ポートの開放と踏み台", "IAM のロール", "SSM Agent"], 0,
                    "受信ポート・踏み台ホスト・SSH 鍵の管理が要らない。SSM Agent は必要。", ["ssm.session.noInbound"]),
                new("Vault Lock のコンプライアンスモード (猶予期間後) を解除できるのは？", ["だれもできない (AWS も)", "管理者だけ", "ルートユーザーだけ"], 0,
                    "コンプライアンスモードのロックは、どのユーザーも AWS も変更・削除できない。", ["backup.lock.compliance"]),
                new("RDS マルチ AZ のフェイルオーバーで自動で変わるのは？", ["DB の DNS レコードの向き先", "アプリの接続文字列", "VPC の CIDR"], 0,
                    "DNS レコードがスタンバイを指すように変わる。だから DNS のキャッシュ時間に注意。", ["rds.failover.dns", "rds.failover.jvm"]),
            ],
            Terms =
            [
                new("GuardDuty", "ログを分析して脅威を検知するサービス。全リージョンでの有効化が推奨。", 6),
                new("Security Hub CSPM", "セキュリティの状態をベストプラクティスに照らして評価し、検出結果を集める。", 6),
                new("Session Manager", "受信ポートを開けずにサーバーへ入れる Systems Manager の機能。", 6),
                new("メンテナンスウィンドウ", "パッチ適用など止まる作業を行う時間帯を決める仕組み。", 6),
                new("Vault Lock", "バックアップを書き換え・削除できなくする (WORM) 仕組み。ガバナンスとコンプライアンスの 2 方式。", 6),
                new("マルチ AZ", "別の AZ に同期スタンバイを置く RDS の構成。スタンバイは読み取りに使えない。", 6),
            ],
        },
        new Stage
        {
            No = 7, Title = "費用の番人", MapName = "金庫の町", Phase = Phase.Operate,
            Goal = "専用線の料金のかかり方と、費用を見張る仕組みを知る",
            Beats =
            [
                new("s7_port", Senpai, "専用線の料金はポート時間とデータ転送アウト。Equinix TY2 の 10G 専用ポートは 1 時間 {price.dx-10g} USD で、通信が無くてもかかる。", ["dx.price.port_hours"]),
                new("s7_dto", Senpai, "AWS からオンプレへの転送は 1 GB {price.dx-dto} USD、AWS へ入る方は無料だ。クロスコネクト代は AWS ではなく施設側が請求する。", ["dx.price.dti_free", "dx.price.xc_fee"]),
                new("s7_flat", Senpai, "専用接続に定額課金が加わった。10G の定額 (ティア 1) は 1 時間 {price.dx-flat10g} USD。課金モードの変更は 6 か月で {dx.flat.switch_limit} 回まで。", ["dx.flat.dedicated_only"]),
                new("s7_budgets", Senpai, "予算は AWS Budgets。実績だけでなく予測でも通知できる。情報の更新は 1 日最大 3 回で、ふつうは前回から 8〜12 時間後だ。", ["budgets.forecast", "budgets.update"]),
                new("s7_cad", Senpai, "いつもと違う使い方は Cost Anomaly Detection が機械学習で見つける。原因はサービス・アカウント・リージョン・使用タイプの軸で調べられる。", ["cad.ml", "cad.rootCause"]),
                new("s7_co", Senpai, "サイズの見直しは Compute Optimizer。オプトインが必要で、CloudWatch の過去 {co.14days}の利用状況を分析する。", ["co.optin"]),
                new("s7_support", Senpai, "サポートプランも変わる。Developer と Business は 2027 年 1 月 1 日に終了すると公式に書かれている。自社の契約を確かめておこう。", ["ta.devEnd", "ta.bizEnd"]),
            ],
            Quiz =
            [
                new("専用線のポート時間料金がかかるのは？", ["接続がある時間すべて (通信が無くても)", "通信した時間だけ", "月に 1 回だけ"], 0,
                    "ポート時間料金はトラフィックの有無に関係なく、接続が存在する時間ごとにかかる。", ["dx.price.port_hours"]),
                new("Direct Connect で AWS に入るデータ転送 (イン) の料金は？", ["無料", "1 GB ごとに課金", "定額"], 0,
                    "AWS へのデータ転送 (イン) は無料。かかるのはアウト。", ["dx.price.dti_free"]),
                new("AWS Budgets の情報が更新される頻度は？", ["1 日最大 3 回", "毎分", "月に 1 回"], 0,
                    "1 日最大 3 回、通常は前回から 8〜12 時間後。", ["budgets.update"]),
            ],
            Terms =
            [
                new("ポート時間", "Direct Connect の接続が存在する時間に対してかかる料金。通信が無くてもかかる。", 7),
                new("データ転送アウト", "AWS から外へ出るデータ量への料金。Direct Connect 経由は専用の単価。", 7),
                new("定額課金 (flat-rate)", "専用接続を定額で使う課金モード。ティアは接続ごとに自分で選ぶ。", 7),
                new("AWS Budgets", "予算を決め、実績や予測が超えそうなときに通知する。", 7),
                new("Cost Anomaly Detection", "機械学習で、いつもと違う支出を見つけて知らせる。", 7),
                new("Compute Optimizer", "利用状況から、インスタンスなどの適切なサイズを提案する。オプトインが必要。", 7),
            ],
        },
        new Stage
        {
            No = 8, Title = "設計図を描く ～統制と IaC～", MapName = "設計の工房", Phase = Phase.Build,
            Goal = "新しいサービスを、統制の効いた場所にコードで作る準備をする",
            Beats =
            [
                new("s8_request", Boss, "新しい社内サービスを作ってほしい。社内からは専用線で、取引先からはインターネットで使えるようにしたい。(依頼は想定)"),
                new("s8_org", Senpai, "まず置き場所。Organizations の管理アカウントにはワークロードを置かない。SCP は管理アカウントには効かないからね。", ["org.mgmt.noworkload", "org.scp.mgmt"]),
                new("s8_scp", Senpai, "SCP は権限を与えない。できることの上限を決めるガードレールだ。権限そのものは IAM や Identity Center の許可セットで与える。", ["org.scp.nogrant", "org.scp.guardrail", "sso.ps.template"]),
                new("s8_ct", Senpai, "Control Tower のコントロールは 3 種類。予防は SCP など、検出は Config ルール、プロアクティブは CloudFormation フックで動く。", ["ct.prev.impl", "ct.det.impl", "ct.pro.impl"]),
                new("s8_cfn", Senpai, "構築はコードで。CloudFormation の変更セットで、稼働中のリソースへの影響を先に確かめてから反映する。", ["cfn.cs.preview"]),
                new("s8_drift", Senpai, "コンソールで直接いじるとコードとずれる。ドリフト検出で、CloudFormation の外で変わったリソースを見つけられる。", ["cfn.drift.what"]),
                new("s8_delete", Senpai, "DeletionPolicy を書かないリソースはスタック削除で消える。ただし RDS の DB クラスターなどは既定でスナップショットを残す。", ["cfn.dp.default", "cfn.dp.rds"]),
                new("s8_tags", Senpai, "タグはキーと値のラベル。大文字と小文字を区別するので、タグポリシーで書き方をそろえる。", ["tag.kv", "tag.casesensitive", "org.tagpol.consistent"]),
            ],
            Quiz =
            [
                new("SCP について正しいのは？", ["権限を与えず、上限を決める", "IAM の代わりに権限を与える", "管理アカウントにも効く"], 0,
                    "SCP は権限を与えない。管理アカウントには影響しない。", ["org.scp.nogrant", "org.scp.mgmt"]),
                new("反映の前に、稼働中のリソースへの影響を確かめる機能は？", ["変更セット", "ドリフト検出", "スタックポリシー"], 0,
                    "変更セットで影響を事前に確認できる。ドリフト検出は管理外の変更を見つけるもの。", ["cfn.cs.preview", "cfn.drift.what"]),
                new("DeletionPolicy を書かないリソース (RDS クラスター等を除く) はスタック削除で？", ["削除される", "残る", "スナップショットが残る"], 0,
                    "既定は削除。RDS の DB クラスターなどは例外で Snapshot が既定。", ["cfn.dp.default", "cfn.dp.rds"]),
            ],
            Terms =
            [
                new("SCP", "Organizations で、アカウントで使える権限の上限を決めるポリシー。権限は与えない。", 8),
                new("管理アカウント", "組織を管理するアカウント。SCP が効かないので、ワークロードは置かない。", 8),
                new("Control Tower", "マルチアカウント環境 (ランディングゾーン) とコントロールをまとめて用意するサービス。", 8),
                new("変更セット", "CloudFormation で、反映前に変更の影響を確かめる仕組み。", 8),
                new("ドリフト検出", "CloudFormation の外で変わったリソースを見つける機能。", 8),
                new("DeletionPolicy", "スタック削除のときにリソースを消すか残すかを決める属性。", 8),
            ],
        },
        new Stage
        {
            No = 9, Title = "新サービスを建てる", MapName = "建設の丘", Phase = Phase.Build,
            Goal = "2 つの VPC にまたがる新サービスを既定値に注意して建てる",
            Beats =
            [
                new("s9_layout", Senpai, "入口の ALB は公開 VPC、アプリと DB は非公開 VPC に置く。ALB のターゲットを IP で登録すれば、私設アドレスの別 VPC も指せる。", ["alb.tg.ip_ranges", "wp.inbound.alb_private"]),
                new("s9_alb", Senpai, "ALB のヘルスチェックは既定で {alb.hc.interval}ごと。{alb.hc.unhealthy} 回続けて失敗で異常。全部が異常だと fail open で全ターゲットに送る。", ["alb.hc.failopen"]),
                new("s9_asg", Senpai, "Auto Scaling は既定では ELB のヘルスチェック結果を見ない。アプリが応答しないときに入れ替えたいなら、有効にしておく。", ["asg.hc.elb", "asg.hc.replace"]),
                new("s9_ebs", Senpai, "ディスクは gp3。容量に関係なく {ebs.gp3.iops} と {ebs.gp3.tput} が、ストレージ料金に含まれている。"),
                new("s9_rds", Senpai, "DB は RDS のマルチ AZ に。暗号化は作るときにしか設定できないので最初から有効にする。作った後は KMS キーも変えられない。", ["rds.enc.create", "rds.enc.key"]),
                new("s9_s3", Senpai, "S3 は新しいバケットなら既定でパブリックアクセスを許可しない。2023 年 1 月 5 日以降の新しいオブジェクトは自動で暗号化される。", ["s3.bpa.default", "s3.enc.2023"]),
                new("s9_secrets", Senpai, "DB のパスワードは Secrets Manager でローテーション。証明書は ACM で、有効期間は {acm.validity}。DNS 検証なら自動で更新される。", ["sm.rot.what", "acm.renew.dns"]),
                new("s9_prefix", Senpai, "オンプレから届かせるには、Direct Connect ゲートウェイの許可プレフィックスに範囲を入れる。TGW の関連付けではそれがそのまま広告される。", ["dx.tgw.allowed_prefixes", "dx.allowed.tgw_advertise"]),
                new("s9_check", Senpai, "仕上げに Reachability Analyzer で、意図した経路になっているか確かめる。管理コンソールの「経路」では、わざと壊した設定も試せる。", ["ra.verify"]),
            ],
            Quiz =
            [
                new("ALB のターゲットが全部異常と判定されたら？", ["全ターゲットに送る (fail open)", "すべて止める", "固定の応答を返す"], 0,
                    "全ターゲットが異常だと ALB は fail open し、全ターゲットにトラフィックを送る。", ["alb.hc.failopen"]),
                new("RDS の DB インスタンスの暗号化を設定できるのは？", ["作成するときだけ", "いつでも", "停止中だけ"], 0,
                    "作成時のみ。既存のものはスナップショットの暗号化コピーや Blue/Green で対応する。", ["rds.enc.create", "rds.enc.snapshot"]),
                new("TGW と関連付けた DXGW の許可プレフィックスは？", ["そのままオンプレへ広告される", "フィルターとして働くだけ", "無視される"], 0,
                    "Transit Gateway 関連付けでは、入力した許可プレフィックスがオンプレに広告される。", ["dx.allowed.tgw_advertise"]),
            ],
            Terms =
            [
                new("ALB", "HTTP/HTTPS を受けて、ターゲットに振り分けるロードバランサー。", 9),
                new("ヘルスチェック", "ターゲットが正常か定期的に確かめる仕組み。既定は 30 秒ごと。", 9),
                new("Auto Scaling", "台数を自動で増減し、異常なインスタンスを入れ替える仕組み。", 9),
                new("gp3", "EBS の汎用 SSD。3,000 IOPS と 125 MiB/s が料金に含まれる。", 9),
                new("Secrets Manager", "パスワードなどの秘密情報を保管し、自動でローテーションする。", 9),
                new("ACM", "SSL/TLS 証明書を発行・更新するサービス。証明書はリージョン単位。", 9),
                new("許可プレフィックス", "Direct Connect ゲートウェイで、オンプレへ広告する (または通す) アドレス範囲。", 9),
            ],
        },
        new Stage
        {
            No = 10, Title = "監視に組み込む", MapName = "引き継ぎの橋", Phase = Phase.Build,
            Goal = "作ったサービスを、運用監視の仕組みに組み込んで引き継ぐ",
            Beats =
            [
                new("s10_alarms", Senpai, "作って終わりじゃない。新サービスにもアラームを付ける。ターゲット追跡のスケーリングなら、アラームは Auto Scaling が作って管理する。", ["asg.tt.alarms"]),
                new("s10_dash", Senpai, "ダッシュボードは、複数のリージョンのリソースも 1 画面で見られる。Systems Manager 側の CloudWatch ダッシュボードは提供が終わった。", ["cw.dash.what", "ssm.cwdash"]),
                new("s10_logs", Senpai, "ログは CloudWatch Logs へ。保持期間は既定で無期限なので、ロググループごとに決める。調べ物は Logs Insights でできる。", ["logs.retentionDefault", "logs.insights.what"]),
                new("s10_change", Senpai, "Change Manager は 2025 年 11 月 7 日から新規の受け付けを終えた。作業してよい日時は Change Calendar で決められる。", ["ssm.cm.closed", "ssm.cal.what"]),
                new("s10_runbook", Senpai, "引き継ぎには、どのアラームで誰が何をするかを書く。管理コンソールの「運用表」に、この基盤の見張りどころをまとめた。"),
                new("s10_wa", Senpai, "迷ったら Well-Architected の 6 つの柱で見直そう。運用上の優秀性・セキュリティ・信頼性・パフォーマンス効率・コスト最適化・持続可能性だ。", ["wa.six"]),
            ],
            Quiz =
            [
                new("CloudWatch Logs のログの保持期間 (既定) は？", ["無期限", "30 日", "90 日"], 0,
                    "既定では無期限に保存される。ロググループごとに保持期間を設定できる。", ["logs.retentionDefault"]),
                new("ターゲット追跡スケーリングのアラームを作るのは？", ["Auto Scaling が自動で", "管理者が手で", "AWS Config"], 0,
                    "ターゲット追跡では Auto Scaling が CloudWatch アラームを作成・管理する。", ["asg.tt.alarms"]),
                new("Well-Architected フレームワークの柱の数は？", ["6 つ", "5 つ", "7 つ"], 0,
                    "運用上の優秀性・セキュリティ・信頼性・パフォーマンス効率・コスト最適化・持続可能性。", ["wa.six"]),
            ],
            Terms =
            [
                new("ダッシュボード", "メトリクスやアラームを並べて見る画面。複数リージョンのものも 1 つにまとめられる。", 10),
                new("CloudWatch Logs", "ログを集めて保管するサービス。保持期間は既定で無期限。", 10),
                new("Logs Insights", "CloudWatch Logs のログを対話的に検索・分析する機能。", 10),
                new("Change Calendar", "作業してよい・いけない日時の範囲を決める Systems Manager の機能。", 10),
                new("Well-Architected", "6 つの柱で設計を見直すための AWS の考え方と質問集。", 10),
            ],
        },
        new Stage
        {
            No = 11, Title = "iPad からつなぎたい", MapName = "検討の丘", Phase = Phase.Plan,
            Goal = "VPN の無い今の基盤に、iPad からつなぐ案を公式資料で比べる",
            Beats =
            [
                new("s11_request", Boss, "営業から、社外で iPad から社内アプリを見たいと言われた。今は VPN が無いけど、何とかならないか？ (依頼は想定)"),
                new("s11_now", Senpai, "今の構成では、社外の iPad から非公開 VPC のアプリには届かない。入口が無いからだ。候補を公式資料で 1 つずつ確かめよう。"),
                new("s11_cvpn", Senpai, "1 つ目は Client VPN。AWS の手順書には、iOS では OpenVPN のクライアントアプリで設定ファイルを取り込んで接続する方法が載っている。", ["cvpn.openvpn.ios", "cvpn.ios.import"]),
                new("s11_cvpn2", Senpai, "ただし AWS 提供のクライアントは Windows・macOS・Ubuntu だけ。SAML のシングルサインオンとデバイスポスチャには AWS 提供クライアントが要る。", ["cvpn.awsclient.os", "cvpn.saml.awsclient", "cvpn.awsclient.posture-only"]),
                new("s11_cvpn3", Senpai, "だから iPad なら証明書の相互認証が候補だ。利用者ごとに証明書を作れば、辞めた人の分だけ失効できる。AD 認証は iOS での動作が明記されていない。", ["cvpn.mutual.revoke", "faq.cvpn.mix"]),
                new("s11_tgw", Senpai, "Client VPN は Transit Gateway に直接アタッチもできる。送信元 IP が保たれる代わりに、各 VPC にクライアント範囲への戻り経路が要る。", ["cvpn.tgw.native", "cvpn.tgw.no-snat", "cvpn.tgw.return-route"]),
                new("s11_va", Senpai, "2 つ目は Verified Access。Web アプリならブラウザーで使え、VPN は要らない。ただ、iPad を名指しした公式の記載は見つからなかった。", ["va.gs.browser", "va.what.no-vpn"]),
                new("s11_ws", Senpai, "3 つ目は画面を送る方式。WorkSpaces の DCV は iPad の Safari・Chrome の Web Access で使える。iPad アプリは PCoIP 専用で、PCoIP は新規受付終了。", ["ws.web.ipad-browsers", "ws.clients.ipad-pcoip", "ws.eos.pcoip-new"]),
                new("s11_wsa", Senpai, "WorkSpaces Applications (旧 AppStream 2.0) は iPad の Safari・Chrome で接続できると明記。Secure Browser は 2026 年 10 月 29 日に新規受付終了だ。", ["wsa.req.ipad", "wsb.maint.close"]),
                new("s11_cost", Senpai, "費用も公式の料金表で見る。東京の Client VPN は、関連付け 1 時間 {price.cvpn-assoc} USD と、接続 1 本 1 時間 {price.cvpn-conn} USD だ。", ["cvpn.price.model"]),
                new("s11_decide", Senpai, "決め手は、使うアプリの種類・認証の方式・端末の管理。管理コンソールの「iPad 案」に、確かめた事実と未確認の点を並べた。"),
            ],
            Quiz =
            [
                new("SAML のシングルサインオンで Client VPN に入るには？", ["AWS 提供クライアントが必須 (iOS 版は無い)", "どの OpenVPN アプリでもよい", "ブラウザーだけでよい"], 0,
                    "SAML フェデレーション認証は AWS 提供クライアントが必要。対応 OS は Windows・macOS・Ubuntu。", ["cvpn.saml.awsclient", "cvpn.awsclient.os"]),
                new("Client VPN を TGW に直接アタッチしたとき、必要になるのは？", ["各 VPC にクライアント範囲への戻り経路", "セキュリティグループの参照", "NAT ゲートウェイ"], 0,
                    "送信元 IP が保たれるので、VPC 側にクライアント CIDR 宛ての戻り経路が要る。SG による認可は使えない。", ["cvpn.tgw.return-route", "cvpn.tgw.no-sg"]),
                new("WorkSpaces の iPad アプリが使うプロトコルは？", ["PCoIP だけ", "DCV だけ", "両方"], 0,
                    "iPad アプリは PCoIP のみ。DCV の WorkSpaces へは iPad から Web Access を使う。", ["ws.clients.ipad-pcoip"]),
            ],
            Terms =
            [
                new("Client VPN", "OpenVPN 系のクライアントで AWS とオンプレのリソースへ接続するマネージド VPN。", 11),
                new("相互認証", "Client VPN で、利用者ごとの証明書で認証する方式。証明書を個別に失効できる。", 11),
                new("デバイスポスチャ", "端末の状態を確かめてから接続を認める機能。AWS 提供クライアントが必要。", 11),
                new("Verified Access", "VPN を使わずに、要求ごとに評価してアプリへ入れるサービス。", 11),
                new("WorkSpaces", "クラウドの仮想デスクトップ。DCV と PCoIP の 2 つのプロトコルがある。", 11),
                new("WorkSpaces Applications", "旧 AppStream 2.0。アプリの画面をブラウザーへ送る。iPad の Safari・Chrome に対応。", 11),
            ],
        },
        new Stage
        {
            No = 12, Title = "情報の鮮度を保つ", MapName = "見張りの塔", Phase = Phase.Plan,
            Goal = "変わり続ける公式情報を、確かめて取り込む方法を知る",
            Beats =
            [
                new("s12_change", Senpai, "この調査のあいだにも、Direct Connect には定額課金と BGP 経路の可視化が加わった。AWS の仕様は止まらない。", ["dx.routes.visibility", "dx.flat.dedicated_only"]),
                new("s12_sources", Senpai, "だから、このゲームの事実は出典ページの英文の一節と組で持っている。{catalog.sources} ページ、{catalog.facts} 件だ。"),
                new("s12_md", Senpai, "AWS のドキュメントには公式の Markdown 版がある。.html を .md に変えた場所だ。これを取り直して、基準の本文と比べる。"),
                new("s12_rss", Senpai, "各ガイドの更新履歴 (Release notes) の RSS {catalog.feeds} 本と、新着情報 What's New、料金表の Price List API も一緒に見る。"),
                new("s12_verdict", Senpai, "一節が見つからなければ「要確認」。差分と近い行を見て内容を確かめ、「反映」する。反映した値は台詞にもすぐ出る。"),
                new("s12_routine", Senpai, "確認は U キーでいつでもできる。結果は HTML の報告書に書き出せるから、チームでも同じものを見られる。"),
            ],
            Quiz =
            [
                new("AWS ドキュメントの Markdown 版の場所は？", [".html を .md に変える", "末尾に ?md を付ける", "公開されていない"], 0,
                    "各ページに Markdown 版があり、.html を .md に変えた URL で取れる。"),
                new("確認で「要確認」になるのは？", ["使っている事実の一節が見つからないとき", "ページが少しでも変わったとき", "料金が下がったとき"], 0,
                    "本文が変わっても一節が残っていれば「本文に変化」。一節が消えたら「要確認」。"),
                new("「反映」すると何が変わる？", ["その本文が次の比べる基準になり、値が台詞にも出る", "公式サイトが書き換わる", "何も変わらない"], 0,
                    "反映した本文と値は %APPDATA% に保存され、次の確認の基準になる。"),
            ],
            Terms =
            [
                new("Release notes", "各ドキュメントの更新履歴。RSS で配られている。", 12),
                new("What's New", "AWS 全体の新着情報。RSS で配られている。", 12),
                new("Price List API", "認証なしで取れる AWS の料金表。リージョン・サービスごとの CSV/JSON。", 12),
                new("要確認", "使っている事実の一節が、取り直した本文に見つからない状態。", 12),
                new("反映", "取り直した本文を新しい基準にすること。値が変わればゲームにも出る。", 12),
            ],
        },
    ];
}
