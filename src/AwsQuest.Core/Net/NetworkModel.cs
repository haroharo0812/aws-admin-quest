namespace AwsQuest.Core.Net;

/// <summary>ルート 1 行。Target は local / igw / nat / tgw / vpce-s3 / att-pub / att-priv / att-dx / cvpn。</summary>
public sealed record Route(Cidr Dest, string Target, string Note = "", bool Propagated = false);

public sealed class RouteTable
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public List<Route> Routes { get; } = [];

    /// <summary>最長一致 (いちばん細かい経路が勝つ)。</summary>
    public Route? Lookup(uint ip) => Routes.Where(r => r.Dest.Contains(ip)).OrderByDescending(r => r.Dest.Prefix).FirstOrDefault();
}

public sealed record Subnet(string Id, string Name, string Vpc, Cidr Cidr, string RouteTable, string Az, bool Public);

public enum EniKind
{
    Alb,
    Ec2,
    Rds,
    Nat,
    ClientVpn,
}

public sealed record Eni(string Id, string Name, uint Ip, string Subnet, string SecurityGroup, EniKind Kind, uint? PublicIp = null);

/// <summary>セキュリティグループの受信ルール。送信元は CIDR か、別のセキュリティグループ。</summary>
public sealed record SgRule(int Port, Cidr? From = null, string? FromSg = null, string Note = "");

public sealed class SecurityGroup
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public List<SgRule> Inbound { get; } = [];
}

/// <summary>ネットワーク ACL のルール (番号の小さい順に最初に一致したもの)。</summary>
public sealed record NaclRule(int No, bool Inbound, bool Allow, int PortFrom, int PortTo, Cidr Cidr);

/// <summary>壊してみる (運用監視の練習用)。</summary>
[Flags]
public enum Faults
{
    None = 0,
    DxDown = 1,
    NatDeleted = 2,
    TgwDefaultRouteMissing = 4,
    AppSgAlbRuleMissing = 8,
    DbNaclDeny = 16,
    AllowedPrefixMissing = 32,

    /// <summary>故障ではなく検討中の案: Client VPN を非公開 VPC のサブネットに関連付けた場合 (送信元は ENI の IP に変換)。</summary>
    ClientVpnPlanned = 64,

    /// <summary>検討中の案: Client VPN を Transit Gateway に直接アタッチした場合 (送信元 IP のまま)。</summary>
    ClientVpnTgw = 128,
}

/// <summary>
/// 題材の基盤 (架空の会社)。補足で与えられた前提 = Equinix 経由の Direct Connect・公開/非公開を別 VPC に分離・VPN なし。
/// それ以外の細部 (アドレス・Transit Gateway で束ねる・NAT を公開 VPC に集約・ポート番号) は、
/// AWS の公開資料にある一般的な形を当てはめた「想定」。画面にも想定と書く。
/// </summary>
public sealed class NetworkModel
{
    public Faults Faults { get; }
    public Dictionary<string, RouteTable> RouteTables { get; } = [];
    public List<Subnet> Subnets { get; } = [];
    public List<Eni> Enis { get; } = [];
    public Dictionary<string, SecurityGroup> Groups { get; } = [];
    public Dictionary<string, List<NaclRule>> Nacls { get; } = [];
    public RouteTable Tgw { get; } = new() { Id = "tgw-rtb", Name = "Transit Gateway ルートテーブル" };

    /// <summary>Transit Gateway のアタッチメント → その VPC 側の TGW 用サブネット。</summary>
    public Dictionary<string, string> Attachments { get; } = [];

    public Cidr OnPrem { get; } = Cidr.Parse("10.0.0.0/16");
    public Cidr S3Prefix { get; } = Cidr.Parse("52.219.0.0/16");
    public Cidr ClientCidr { get; } = Cidr.Parse("10.250.0.0/22");
    public List<Cidr> AllowedToOnPrem { get; } = [];
    public bool DxUp => !Faults.HasFlag(Faults.DxDown);
    public bool ClientVpn => Faults.HasFlag(Faults.ClientVpnPlanned) && !ClientVpnTgw;
    public bool ClientVpnTgw => Faults.HasFlag(Faults.ClientVpnTgw);

    /// <summary>Client VPN で iPad に割り当てられる (想定の) アドレス。</summary>
    public static readonly uint IpadClientIp = Ip.Parse("10.250.0.10");

    public const string PublicVpc = "公開 VPC";
    public const string PrivateVpc = "非公開 VPC";

    public static readonly uint OnPremPc = Ip.Parse("10.0.5.20");
    public static readonly uint InternetUser = Ip.Parse("203.0.113.10");
    public static readonly uint UpdateServer = Ip.Parse("198.51.100.20");
    public static readonly uint S3Endpoint = Ip.Parse("52.219.4.10");
    public static readonly uint IpadAddress = Ip.Parse("198.51.100.77");

    public NetworkModel(Faults faults = Faults.None)
    {
        Faults = faults;
        var any = Cidr.Parse("0.0.0.0/0");
        var pub = Cidr.Parse("10.10.0.0/16");
        var priv = Cidr.Parse("10.20.0.0/16");

        // 公開 VPC (10.10.0.0/16): ALB と NAT ゲートウェイ
        Subnets.Add(new("pub-a", "公開サブネット a", PublicVpc, Cidr.Parse("10.10.0.0/24"), "rtb-pub", "1a", true));
        Subnets.Add(new("pub-c", "公開サブネット c", PublicVpc, Cidr.Parse("10.10.1.0/24"), "rtb-pub", "1c", true));
        Subnets.Add(new("pub-tgw", "TGW 用 (公開)", PublicVpc, Cidr.Parse("10.10.100.0/28"), "rtb-pub-tgw", "1a", false));
        var rp = Add("rtb-pub", "公開サブネットのルート");
        rp.Routes.Add(new(pub, "local"));
        rp.Routes.Add(new(any, "igw", "インターネットゲートウェイ"));
        rp.Routes.Add(new(priv, "tgw", "非公開 VPC へ"));
        rp.Routes.Add(new(OnPrem, "tgw", "オンプレへ"));
        if (ClientVpn) rp.Routes.Add(new(ClientCidr, "tgw", "Client VPN の利用者へ"));
        var rpt = Add("rtb-pub-tgw", "TGW 用サブネットのルート (公開)");
        rpt.Routes.Add(new(pub, "local"));
        // NAT ゲートウェイを消してもルートは残る (宛先の無いブラックホールになる)
        rpt.Routes.Add(new(any, "nat", "NAT ゲートウェイ (外向きの集約)"));

        // 非公開 VPC (10.20.0.0/16): アプリと DB。インターネットゲートウェイは無い
        Subnets.Add(new("app-a", "アプリ用 a", PrivateVpc, Cidr.Parse("10.20.1.0/24"), "rtb-app", "1a", false));
        Subnets.Add(new("app-c", "アプリ用 c", PrivateVpc, Cidr.Parse("10.20.2.0/24"), "rtb-app", "1c", false));
        Subnets.Add(new("db-a", "DB 用 a", PrivateVpc, Cidr.Parse("10.20.11.0/24"), "rtb-db", "1a", false));
        Subnets.Add(new("db-c", "DB 用 c", PrivateVpc, Cidr.Parse("10.20.12.0/24"), "rtb-db", "1c", false));
        Subnets.Add(new("priv-tgw", "TGW 用 (非公開)", PrivateVpc, Cidr.Parse("10.20.100.0/28"), "rtb-priv-tgw", "1a", false));
        var ra = Add("rtb-app", "アプリ用サブネットのルート");
        ra.Routes.Add(new(priv, "local"));
        ra.Routes.Add(new(any, "tgw", "外向きもオンプレ向きも TGW へ"));
        ra.Routes.Add(new(S3Prefix, "vpce-s3", "S3 ゲートウェイエンドポイント (プレフィックスリスト)"));
        var rd = Add("rtb-db", "DB 用サブネットのルート");
        rd.Routes.Add(new(priv, "local"));
        rd.Routes.Add(new(OnPrem, "tgw", "オンプレへ (戻りの通信用)"));
        var rpv = Add("rtb-priv-tgw", "TGW 用サブネットのルート (非公開)");
        rpv.Routes.Add(new(priv, "local"));

        // Transit Gateway: 3 つのアタッチメントを 1 枚のルートテーブルに関連付け
        Attachments["att-pub"] = "pub-tgw";
        Attachments["att-priv"] = "priv-tgw";
        Tgw.Routes.Add(new(pub, "att-pub", "伝播", true));
        Tgw.Routes.Add(new(priv, "att-priv", "伝播", true));
        if (DxUp) Tgw.Routes.Add(new(OnPrem, "att-dx", "Direct Connect ゲートウェイから伝播 (BGP)", true));
        if (!faults.HasFlag(Faults.TgwDefaultRouteMissing)) Tgw.Routes.Add(new(any, "att-pub", "静的: 外向きは公開 VPC の NAT へ"));
        if (ClientVpn) Tgw.Routes.Add(new(ClientCidr, "att-priv", "静的: Client VPN の利用者は非公開 VPC 側"));
        if (ClientVpnTgw) Tgw.Routes.Add(new(ClientCidr, "att-cvpn", "Client VPN アタッチメント (クライアント範囲)"));

        // Direct Connect ゲートウェイの「許可されたプレフィックス」= オンプレへ広告する範囲
        AllowedToOnPrem.Add(pub);
        if (!faults.HasFlag(Faults.AllowedPrefixMissing)) AllowedToOnPrem.Add(priv);

        // セキュリティグループ
        var alb = Sg("sg-alb", "ALB");
        alb.Inbound.Add(new(443, Cidr.Parse("0.0.0.0/0"), Note: "インターネットから HTTPS"));
        var app = Sg("sg-app", "アプリ");
        if (!faults.HasFlag(Faults.AppSgAlbRuleMissing))
        {
            app.Inbound.Add(new(8080, Cidr.Parse("10.10.0.0/24"), Note: "ALB (公開サブネット a)"));
            app.Inbound.Add(new(8080, Cidr.Parse("10.10.1.0/24"), Note: "ALB (公開サブネット c)"));
        }
        app.Inbound.Add(new(8080, OnPrem, Note: "オンプレの業務 PC"));
        if (ClientVpn) app.Inbound.Add(new(8080, FromSg: "sg-cvpn", Note: "Client VPN のエンドポイント"));
        if (ClientVpnTgw) app.Inbound.Add(new(8080, ClientCidr, Note: "Client VPN の利用者の範囲 (SG 参照は使えない)"));
        var db = Sg("sg-db", "DB");
        db.Inbound.Add(new(5432, FromSg: "sg-app", Note: "アプリのセキュリティグループからだけ"));
        Sg("sg-nat", "NAT");
        Sg("sg-cvpn", "Client VPN");

        if (faults.HasFlag(Faults.DbNaclDeny))
            Nacls["db-a"] = [new NaclRule(90, true, false, 5432, 5432, Cidr.Parse("10.20.0.0/16")), new NaclRule(100, true, true, 0, 65535, any)];

        // 機器
        Enis.Add(new("eni-alb-a", "ALB (a)", Ip.Parse("10.10.0.20"), "pub-a", "sg-alb", EniKind.Alb, Ip.Parse("54.250.10.20")));
        if (!faults.HasFlag(Faults.NatDeleted))
            Enis.Add(new("eni-nat", "NAT ゲートウェイ", Ip.Parse("10.10.0.5"), "pub-a", "sg-nat", EniKind.Nat, Ip.Parse("54.250.10.5")));
        Enis.Add(new("eni-app", "アプリ EC2", Ip.Parse("10.20.1.10"), "app-a", "sg-app", EniKind.Ec2));
        Enis.Add(new("eni-rds", "RDS (主)", Ip.Parse("10.20.11.20"), "db-a", "sg-db", EniKind.Rds));
        if (ClientVpn)
            Enis.Add(new("eni-cvpn", "Client VPN (関連付け)", Ip.Parse("10.20.1.200"), "app-a", "sg-cvpn", EniKind.ClientVpn, Ip.Parse("54.250.10.99")));
    }

    private RouteTable Add(string id, string name)
    {
        var t = new RouteTable { Id = id, Name = name };
        RouteTables[id] = t;
        return t;
    }

    private SecurityGroup Sg(string id, string name)
    {
        var g = new SecurityGroup { Id = id, Name = name };
        Groups[id] = g;
        return g;
    }

    public Subnet SubnetOf(Eni e) => Subnets.First(s => s.Id == e.Subnet);

    public Subnet? SubnetAt(string vpc, uint ip) => Subnets.FirstOrDefault(s => s.Vpc == vpc && s.Cidr.Contains(ip));

    public Eni? EniAt(uint ip) => Enis.FirstOrDefault(e => e.Ip == ip);

    public Eni? EniByPublic(uint ip) => Enis.FirstOrDefault(e => e.PublicIp == ip);

    public Eni Eni(string id) => Enis.First(e => e.Id == id);

    /// <summary>NACL の判定 (指定が無ければ既定の「すべて許可」)。</summary>
    public bool NaclAllows(string subnet, bool inbound, int port, uint peer)
    {
        if (!Nacls.TryGetValue(subnet, out var rules)) return true;
        foreach (var r in rules.Where(r => r.Inbound == inbound).OrderBy(r => r.No))
            if (port >= r.PortFrom && port <= r.PortTo && r.Cidr.Contains(peer)) return r.Allow;
        return false;
    }

    /// <summary>セキュリティグループの受信判定。送信元の ENI が分かれば、グループ参照も見る。</summary>
    public SgRule? SgAllows(Eni dst, int port, uint srcIp, Eni? srcEni)
    {
        var g = Groups[dst.SecurityGroup];
        return g.Inbound.FirstOrDefault(r => r.Port == port &&
            ((r.From is { } c && c.Contains(srcIp)) || (r.FromSg is not null && srcEni?.SecurityGroup == r.FromSg)));
    }
}
