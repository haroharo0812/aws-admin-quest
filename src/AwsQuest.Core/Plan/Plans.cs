namespace AwsQuest.Core.Plan;

public enum Verdict
{
    Yes,
    Conditional,
    No,
    NotApplicable,
}

/// <summary>iPad からの接続案 1 つ。理由は公式資料で確かめた事実 (Keys) だけで書き、確かめられなかった点は Open に分ける。</summary>
public sealed record RemoteOption(string Name, Verdict Ipad, string Why, string[] Keys, string[] Open, string? PriceKey = null);

/// <summary>運用表の 1 行 (どこを見て、何が合図で、最初に何をするか)。</summary>
public sealed record WatchItem(string Target, string Signal, string FirstStep, string[] Keys, bool Assumed);

public static class Plans
{
    public static string Name(Verdict v) => v switch
    {
        Verdict.Yes => "可",
        Verdict.Conditional => "条件付き",
        Verdict.No => "不可",
        _ => "対象外",
    };

    /// <summary>事前調査 (2026-10-12) で比べた iPad 接続案。</summary>
    public static readonly IReadOnlyList<RemoteOption> Remote =
    [
        new("Client VPN + OpenVPN アプリ (証明書)", Verdict.Conditional,
            "AWS の利用者ガイドに iOS で OpenVPN クライアントアプリを使って設定ファイルを取り込み接続する手順がある。AWS 提供クライアントは Windows・macOS・Ubuntu のみ。証明書は利用者ごとに作れば個別に失効できる。",
            ["cvpn.openvpn.ios", "cvpn.ios.import", "cvpn.awsclient.os", "dl.cvpn.desktop", "cvpn.mutual.revoke", "faq.cvpn.mix"],
            ["アプリ自体は OpenVPN 側の製品 (使い方は OpenVPN の文書)", "iPad への設定ファイルと証明書の配り方 (MDM) は AWS 文書の範囲外"], "cvpn-assoc"),
        new("Client VPN + OpenVPN アプリ (AD 認証)", Verdict.Conditional,
            "FAQ は、認証方式がその OpenVPN クライアントで使えるものなら AWS クライアントと混在できるとしている。オンプレの AD を使うなら AD Connector が必要。",
            ["faq.cvpn.mix", "cvpn.auth.types", "cvpn.ad.connector", "cvpn.ad.mfa"],
            ["AD 認証が iOS の OpenVPN アプリで動くことは AWS 文書に明記がない"], "cvpn-assoc"),
        new("Client VPN + SAML (IdP の MFA)", Verdict.No,
            "SAML フェデレーション認証は AWS 提供クライアントが必須で、OpenVPN 系クライアントでは接続できない。AWS 提供クライアントに iOS / iPadOS 版は無い。",
            ["cvpn.saml.awsclient", "cvpn.openvpn.no-saml", "faq.cvpn.saml-3rdparty", "cvpn.awsclient.os"], []),
        new("Client VPN + デバイスポスチャ", Verdict.No,
            "デバイスポスチャは AWS 提供クライアント 6.2.0 以降が必須。対応表 (CrowdStrike・Jamf・JumpCloud) にも iOS / iPadOS は無い。",
            ["cvpn.awsclient.posture-only", "cvpn.awsclient.posture-os", "cvpn.posture.jamf-mac"], []),
        new("Client VPN を Transit Gateway に直接アタッチ", Verdict.Conditional,
            "複数 VPC やオンプレへつなげる。送信元 IP は変換されないので、各 VPC にクライアント CIDR 宛ての戻り経路が要る。SG による認可は使えず、ルートは手動で書く。",
            ["cvpn.tgw.native", "cvpn.tgw.no-snat", "cvpn.tgw.return-route", "cvpn.tgw.no-sg", "cvpn.tgw.no-propagation"],
            ["iPad で使えるかは、上の認証方式の条件に従う"]),
        new("Verified Access (Web アプリをブラウザーで)", Verdict.Conditional,
            "HTTP アプリはドメイン名をブラウザーに入れて使い、VPN は要らない。ポリシーを定義するまで既定で拒否。",
            ["va.gs.browser", "va.what.no-vpn", "va.how.default-deny", "va.device.list"],
            ["iPad / Safari を名指しした対応記載は見つからない", "デバイストラストが iPadOS で使えるかは AWS 文書に記載がない"], "va-app"),
        new("Verified Access (非 HTTP: TCP・SSH・RDP)", Verdict.No,
            "非 HTTP アプリには Connectivity Client が必要で、配布は Mac 版と Windows x64 版だけ。",
            ["va.cc.purpose", "va.cc.mac", "va.cc.win"], [], "va-nonhttp"),
        new("WorkSpaces Personal (DCV) + Web Access", Verdict.Yes,
            "iPad では Safari と Chrome の最新 3 版で DCV の Web Access に対応し、PWA も使える。全画面表示とウェブカメラは Safari で不可。VPC につないだ VPN 経由ではなくインターネット経由で接続する。",
            ["ws.clients.ipad-pcoip", "ws.web.ipad-browsers", "ws.web.ipad-safari", "ws.web.no-fullscreen", "ws.web.pwa", "ws.net.no-vpc-vpn", "ws.net.dcv-rtt"],
            ["WorkSpaces の料金はこのアプリでは追っていない"]),
        new("WorkSpaces Personal (PCoIP) + iPad アプリ", Verdict.Conditional,
            "iPad アプリは PCoIP のみ。PCoIP 版は 2026 年 7 月 31 日から新規顧客を受け付けず、2027 年 10 月 31 日にサポート終了。",
            ["ws.ipad.no-dcv", "ws.proto.pcoip-ipad", "ws.eos.pcoip-new", "ws.eos.pcoip-after"],
            ["iPad アプリの要件欄 (iOS 8.0〜17.0) と一覧 (iPadOS current) の表記が食い違う"]),
        new("WorkSpaces Applications (旧 AppStream 2.0)", Verdict.Yes,
            "iPad (iOS 11 以降) の Chrome または Safari でストリーミングに接続できると明記。1024x768 未満の画面は対象外。",
            ["wsa.what.name", "wsa.req.ipad", "wsa.req.no-plugin", "wsa.req.resolution"], []),
        new("WorkSpaces Secure Browser", Verdict.Conditional,
            "既存のブラウザーで使え VPN は要らないが、2026 年 10 月 29 日から新規顧客に閉じられる。AWS は代替に WorkSpaces Applications を推奨。",
            ["wsb.what.no-vpn", "wsb.maint.close", "wsb.maint.alt", "wsb.client.internet"],
            ["iPad ブラウザーへの対応記載は確認できなかった"]),
        new("Site-to-Site VPN", Verdict.NotApplicable,
            "VPC と自社オンプレのネットワークをつなぐ IPsec 接続で、相手はカスタマーゲートウェイ。端末 1 台ずつの接続手段ではない。専用線の予備には使える。",
            ["s2s.what.def", "s2s.what.cgw", "s2s.what.two-tunnels", "s2s.tun.dx-backup"], [], "s2s-conn"),
    ];

    /// <summary>この基盤の運用表。合図と出典は公式で確かめたもの、最初の一手は想定。</summary>
    public static readonly IReadOnlyList<WatchItem> Watch =
    [
        new("Direct Connect の接続", "ConnectionState が 0 (down)", "AWS Health のメンテナンス予定と、Equinix 側の回線を確かめる", ["dx.cw.connection_state", "dx.maint.health"], true),
        new("トランジット VIF の BGP", "VirtualInterfaceBgpStatus が 0", "広告している経路数が上限を超えていないか確かめる", ["dx.cw.vif_bgp_status", "dx.bgp.private.over_limit"], true),
        new("受け取った経路の数", "VirtualInterfaceBgpPrefixesAccepted の急変", "BGP 経路の可視化で、受け入れた経路を見る", ["dx.cw.vif_prefixes", "dx.routes.visibility"], true),
        new("専用線の光レベル", "ConnectionLightLevelTx の低下", "Equinix 側の配線・光モジュールを確かめる", ["dx.cw.light_tx"], true),
        new("EC2 (アプリ)", "StatusCheckFailed_System", "AWS 側の問題。簡易自動復旧の結果を確かめる", ["ec2.status.metricSystem", "ec2.recover.simplifiedDefault"], true),
        new("EC2 の予定", "AWS Health / メールで予定イベント", "メンテナンスウィンドウの前に止めて移す", ["ec2.sched.email", "health.eventbridge.free"], true),
        new("ALB のターゲット", "ヘルスチェックの失敗", "全部異常なら fail open になる点に注意して原因を見る", ["alb.hc.unhealthy", "alb.hc.failopen"], true),
        new("RDS", "マルチ AZ のフェイルオーバー", "DNS の向き先が変わる。アプリの DNS キャッシュを確かめる", ["rds.failover.dns", "rds.failover.jvm"], true),
        new("拒否された通信", "VPC フローログの REJECT", "SG と ACL を Reachability Analyzer で確かめる", ["fl.action_reject", "ra.blocking"], true),
        new("脅威", "GuardDuty の検出", "検出結果を Security Hub CSPM で一覧して振り分ける", ["gd.src.flow", "sh.cspm.findings"], true),
        new("設定の逸脱", "AWS Config ルールの違反", "変更した人を CloudTrail で確かめる", ["config.rules.what", "ct.history.90days"], true),
        new("費用", "AWS Budgets の予測超え", "Cost Anomaly Detection の根本原因で内訳を見る", ["budgets.forecast", "cad.rootCause"], true),
        new("公式情報", "要確認・更新履歴の新着", "差分を読んで反映し、影響する設定・手順を見直す", [], true),
    ];
}
