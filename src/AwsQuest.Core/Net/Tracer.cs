namespace AwsQuest.Core.Net;

public sealed record Hop(string Where, string What, bool Ok);

public sealed class TraceResult
{
    public List<Hop> Hops { get; } = [];
    public bool Reached { get; set; }

    /// <summary>行きは届いたが、戻りの経路が無い。</summary>
    public bool ReturnOk { get; set; } = true;

    public bool Success => Reached && ReturnOk;
    public string Summary { get; set; } = "";
}

/// <summary>確かめる通信 1 本 (管理コンソールの「経路をたどる」)。</summary>
public sealed record Flow(string Id, string Name, string From, uint Dst, int Port, bool ShouldReach, string Watch);

/// <summary>
/// 通信を 1 区間ずつたどる。ルートテーブルは最長一致、セキュリティグループは受信側で判定 (戻りは自動で許可 = ステートフル)、
/// ネットワーク ACL は行きの受信側だけ見る (この題材では既定の全許可、故障の練習で拒否を足す)。
/// 届いたあとは、戻りの経路があるかも確かめる (経路だけ。フィルターはステートフルなので見ない)。
/// </summary>
public static class Tracer
{
    public static readonly IReadOnlyList<Flow> Flows =
    [
        new("web", "インターネット → ALB → アプリ", "internet", Ip.Parse("54.250.10.20"), 443, true,
            "ALB の HealthyHostCount・HTTPCode_ELB_5XX_Count"),
        new("egress", "アプリ → インターネット (更新の取得)", "eni-app", NetworkModel.UpdateServer, 443, true,
            "NAT ゲートウェイの ErrorPortAllocation・PacketsDropCount"),
        new("onprem-app", "オンプレの PC → アプリ", "onprem", Ip.Parse("10.20.1.10"), 8080, true,
            "Direct Connect の ConnectionState・VIF の BGP 状態"),
        new("app-db", "アプリ → RDS", "eni-app", Ip.Parse("10.20.11.20"), 5432, true,
            "RDS の DatabaseConnections・VPC フローログの REJECT"),
        new("onprem-db", "オンプレの PC → RDS (直接)", "onprem", Ip.Parse("10.20.11.20"), 5432, false,
            "届かないのが正しい (DB はアプリからだけ)"),
        new("s3", "アプリ → S3 (ゲートウェイエンドポイント)", "eni-app", NetworkModel.S3Endpoint, 443, true,
            "S3 は NAT を通らない (NAT の処理料金がかからない)"),
        new("internet-app", "インターネット → アプリ (直接)", "internet", Ip.Parse("10.20.1.10"), 8080, false,
            "届かないのが正しい (非公開 VPC に入口は無い)"),
        new("ipad", "iPad (社外) → アプリ", "ipad", Ip.Parse("10.20.1.10"), 8080, false,
            "いまは VPN が無いので届かない (検討事項)"),
    ];

    public static Flow Get(string id) => Flows.First(f => f.Id == id);

    public static TraceResult Trace(NetworkModel net, Flow flow)
    {
        var r = new TraceResult();
        var ctx = new Ctx(net, r, flow.Port);
        switch (flow.From)
        {
            case "internet":
                ctx.FromInternet(NetworkModel.InternetUser, flow.Dst);
                break;
            case "onprem":
                ctx.FromOnPrem(NetworkModel.OnPremPc, flow.Dst);
                break;
            case "ipad":
                ctx.FromIpad(flow.Dst);
                break;
            default:
                var eni = net.Eni(flow.From);
                ctx.FromEni(eni, eni.Ip, flow.Dst);
                break;
        }
        r.Reached = ctx.Delivered is not null;
        if (r.Reached && ctx.ReplyFrom is { } back)
        {
            var rr = new TraceResult();
            var rc = new Ctx(net, rr, 0) { RouteOnly = true };
            back(rc);
            // 戻りは、通信を始めた所まで届いて初めて成功 (別の出口から外へ出てしまうのは失敗)
            r.ReturnOk = rc.Delivered is not null && rc.Delivered == Origin(net, flow);
            if (rc.Delivered is not null && !r.ReturnOk)
                rr.Hops.Add(new Hop("戻り", $"{Origin(net, flow)} ではなく {rc.Delivered} に出てしまう", false));
            r.Hops.Add(new Hop("戻り", r.ReturnOk ? "戻りの経路あり (セキュリティグループはステートフルなので戻りは自動で許可)" : "戻りの経路が無い: " + (rr.Hops.LastOrDefault()?.What ?? ""), r.ReturnOk));
        }
        var should = Expected(net, flow);
        r.Summary = r.Success
            ? (should ? "届いた (設計どおり)" : "届いてしまった (設計と違う)")
            : (should ? "届かない: " : "届かない (設計どおり): ") + (r.Hops.LastOrDefault(h => !h.Ok)?.What ?? "");
        return r;
    }

    /// <summary>通信を始めた所 (戻りが届くべき所) の名前。</summary>
    private static string Origin(NetworkModel net, Flow f) => f.From switch
    {
        "internet" => "インターネット",
        "onprem" => "オンプレ (本社)",
        "ipad" => net.ClientVpnTgw ? "iPad (Client VPN)" : "Client VPN (関連付け)",
        _ => net.Eni(f.From).Name,
    };

    /// <summary>届くのが正しいか。iPad は検討案 (Client VPN) を入れたときだけ届くのが正しい。</summary>
    public static bool Expected(NetworkModel net, Flow f) => f.Id == "ipad" ? net.ClientVpn || net.ClientVpnTgw : f.ShouldReach;

    /// <summary>判定が設計どおりか (届くべきものが届き、届くべきでないものが届かない)。</summary>
    public static bool AsDesigned(NetworkModel net, Flow f) => Trace(net, f).Success == Expected(net, f);

    private sealed class Ctx(NetworkModel net, TraceResult r, int port)
    {
        public bool RouteOnly { get; init; }
        public string? Delivered { get; private set; }
        public Action<Ctx>? ReplyFrom { get; private set; }
        private int _steps;

        private void Hop(string where, string what, bool ok = true) => r.Hops.Add(new Hop(where, what, ok));

        private bool Fail(string where, string what)
        {
            Hop(where, what, false);
            return false;
        }

        private void Deliver(string name)
        {
            Delivered = name;
            Hop(name, "届いた");
        }

        public void FromInternet(uint src, uint dst)
        {
            Hop("インターネット", $"{Ip.Format(src)} → {Ip.Format(dst)}:{port}");
            if (Ip.IsPrivate(dst))
            {
                Fail("インターネット", "宛先が私設アドレス (10.x) なのでインターネットでは運ばれない");
                return;
            }
            var eni = net.EniByPublic(dst);
            if (eni is null)
            {
                Fail("インターネット", "その公開 IP を持つ機器が無い");
                return;
            }
            var sub = net.SubnetOf(eni);
            Hop("インターネットゲートウェイ", $"公開 IP {Ip.Format(dst)} → {eni.Name} の私設 IP {Ip.Format(eni.Ip)} に変換");
            if (!RouteOnly && !CheckIn(eni, sub, src, null)) return;
            switch (eni.Kind)
            {
                case EniKind.Alb:
                    Hop(eni.Name, "HTTPS をここで受け、ターゲット (アプリ 10.20.1.10:8080) へ新しい接続を張る");
                    ReplyFrom = c => c.FromEni(eni, eni.Ip, src);
                    var inner = new Ctx(net, r, 8080) { RouteOnly = RouteOnly };
                    inner.FromEni(eni, eni.Ip, Ip.Parse("10.20.1.10"));
                    if (inner.Delivered is null) return;
                    if (inner.ReplyFrom is { } innerBack)
                    {
                        var rr = new TraceResult();
                        var rc = new Ctx(net, rr, 0) { RouteOnly = true };
                        innerBack(rc);
                        if (rc.Delivered is null)
                        {
                            Fail("アプリ → ALB の戻り", rr.Hops.LastOrDefault()?.What ?? "戻りの経路が無い");
                            return;
                        }
                    }
                    Delivered = inner.Delivered;
                    break;
                case EniKind.Nat:
                    // 戻りの通信: NAT が元の送信元へ戻す
                    Hop(eni.Name, "変換表から元の送信元へ戻す");
                    if (_pendingNatBack is { } orig) RouteFrom(sub, eni, eni.Ip, orig);
                    break;
                case EniKind.ClientVpn:
                    Deliver(eni.Name);
                    break;
                default:
                    Deliver(eni.Name);
                    break;
            }
        }

        private uint? _pendingNatBack;

        public void FromOnPrem(uint src, uint dst)
        {
            Hop("オンプレ (本社)", $"{Ip.Format(src)} → {Ip.Format(dst)}:{port}");
            if (net.OnPrem.Contains(dst))
            {
                Deliver("オンプレ (本社)");
                return;
            }
            if (!net.DxUp)
            {
                Fail("Direct Connect", "専用線の BGP が落ちていて、AWS への経路がオンプレのルーターから消えている");
                return;
            }
            if (!net.AllowedToOnPrem.Any(c => c.Contains(dst)))
            {
                Fail("Direct Connect ゲートウェイ", "許可されたプレフィックスに宛先が無いので、オンプレへ広告されていない");
                return;
            }
            Hop("Equinix TY2", "クロスコネクト → Direct Connect の専用接続");
            Hop("トランジット VIF", "BGP で受け取った経路で AWS へ");
            Hop("Direct Connect ゲートウェイ", "Transit Gateway に関連付け");
            Tgw("att-dx", src, dst);
        }

        public void FromIpad(uint dst)
        {
            Hop("iPad (社外)", $"{Ip.Format(NetworkModel.IpadAddress)} → {Ip.Format(dst)}:{port}");
            if (net.ClientVpnTgw)
            {
                Hop("Client VPN エンドポイント", $"OpenVPN 系アプリで接続 (検討案)。{Ip.Format(NetworkModel.IpadClientIp)} を割り当て");
                Hop("Client VPN エンドポイント", "Transit Gateway に直接アタッチ。送信元は変換しない");
                Tgw("att-cvpn", NetworkModel.IpadClientIp, dst);
                return;
            }
            if (!net.ClientVpn)
            {
                Fail("インターネット", "VPN の入口が無く、宛先は私設アドレスなので届かない (いまの構成)");
                return;
            }
            var cv = net.Enis.First(e => e.Kind == EniKind.ClientVpn);
            Hop("Client VPN エンドポイント", $"OpenVPN 系アプリで接続 (検討案)。利用者の範囲 {net.ClientCidr} から割り当て");
            Hop("Client VPN エンドポイント", $"承認ルールで {Ip.Format(dst)} への通信を許可");
            Hop("Client VPN エンドポイント", $"関連付けたサブネットの ENI {Ip.Format(cv.Ip)} に送信元を変換");
            FromEni(cv, cv.Ip, dst);
        }

        public void FromEni(Eni eni, uint src, uint dst)
        {
            var sub = net.SubnetOf(eni);
            Hop(eni.Name, $"{Ip.Format(src)} → {Ip.Format(dst)}:{port}  ({sub.Name})");
            RouteFrom(sub, eni, src, dst);
        }

        private void RouteFrom(Subnet sub, Eni? srcEni, uint src, uint dst)
        {
            if (++_steps > 16)
            {
                Fail("経路", "経路が循環している");
                return;
            }
            var rt = net.RouteTables[sub.RouteTable];
            var route = rt.Lookup(dst);
            if (route is null)
            {
                Fail(rt.Name, $"{Ip.Format(dst)} に一致する経路が無い");
                return;
            }
            Hop(rt.Name, $"{route.Dest} → {TargetName(route.Target)}{(route.Note.Length > 0 ? " (" + route.Note + ")" : "")}");
            switch (route.Target)
            {
                case "local":
                    var dstEni = net.EniAt(dst);
                    var dstSub = net.SubnetAt(sub.Vpc, dst);
                    if (dstEni is null || dstSub is null)
                    {
                        Fail(sub.Vpc, "その私設 IP を持つ機器が無い");
                        return;
                    }
                    if (!RouteOnly && !CheckIn(dstEni, dstSub, src, srcEni)) return;
                    Deliver(dstEni.Name);
                    ReplyFrom = c => c.FromEni(dstEni, dstEni.Ip, src);
                    return;
                case "igw":
                    var pub = srcEni?.PublicIp;
                    if (pub is null)
                    {
                        Fail("インターネットゲートウェイ", "送信元に公開 IP が無いので、そのままでは外へ出られない");
                        return;
                    }
                    Hop("インターネットゲートウェイ", $"送信元 {Ip.Format(src)} → 公開 IP {Ip.Format(pub.Value)}");
                    Deliver("インターネット");
                    if (srcEni!.Kind == EniKind.Nat && _natOrig is { } o)
                        ReplyFrom = c =>
                        {
                            c._pendingNatBack = o;
                            c.FromInternet(dst, pub.Value);
                        };
                    else ReplyFrom = c => c.FromInternet(dst, pub.Value);
                    return;
                case "nat":
                    var nat = net.Enis.FirstOrDefault(e => e.Kind == EniKind.Nat);
                    if (nat is null)
                    {
                        Fail("NAT ゲートウェイ", "NAT ゲートウェイが無い (経路はブラックホール)");
                        return;
                    }
                    Hop(nat.Name, $"送信元 {Ip.Format(src)} → {Ip.Format(nat.Ip)} に変換");
                    _natOrig = src;
                    RouteFrom(net.SubnetOf(nat), nat, nat.Ip, dst);
                    return;
                case "tgw":
                    var att = net.Attachments.First(a => net.Subnets.First(s => s.Id == a.Value).Vpc == sub.Vpc).Key;
                    Tgw(att, src, dst);
                    return;
                case "vpce-s3":
                    Deliver("S3 (ゲートウェイエンドポイント経由)");
                    return;
                default:
                    Fail(rt.Name, "対応していない宛先です");
                    return;
            }
        }

        private uint? _natOrig;

        private void Tgw(string fromAtt, uint src, uint dst)
        {
            var route = net.Tgw.Lookup(dst);
            if (route is null)
            {
                Fail("Transit Gateway", $"{Ip.Format(dst)} に一致する経路が TGW のルートテーブルに無い");
                return;
            }
            Hop("Transit Gateway", $"{route.Dest} → {AttName(route.Target)}{(route.Propagated ? " (伝播)" : " (静的)")}");
            if (route.Target == fromAtt)
            {
                Fail("Transit Gateway", "来たアタッチメントへ送り返そうとしている (経路の設定ミス)");
                return;
            }
            if (route.Target == "att-cvpn")
            {
                Hop("Client VPN エンドポイント", "トンネルで iPad へ");
                Deliver("iPad (Client VPN)");
                return;
            }
            if (route.Target == "att-dx")
            {
                if (!net.DxUp)
                {
                    Fail("Direct Connect", "専用線が落ちている");
                    return;
                }
                Hop("Direct Connect ゲートウェイ", "トランジット VIF → Equinix TY2 → オンプレ");
                Deliver("オンプレ (本社)");
                ReplyFrom = c => c.FromOnPrem(dst, src);
                return;
            }
            var subId = net.Attachments[route.Target];
            var sub = net.Subnets.First(s => s.Id == subId);
            Hop(sub.Vpc, $"{sub.Name} の TGW 用 ENI から VPC に入る");
            RouteFrom(sub, null, src, dst);
        }

        private bool CheckIn(Eni dst, Subnet dstSub, uint src, Eni? srcEni)
        {
            if (!net.NaclAllows(dstSub.Id, true, port, src))
                return Fail("ネットワーク ACL", $"{dstSub.Name} の ACL が {port} 番の受信を拒否 (番号の小さいルールが先)");
            var rule = net.SgAllows(dst, port, src, srcEni);
            if (rule is null)
                return Fail("セキュリティグループ", $"{net.Groups[dst.SecurityGroup].Name} に {Ip.Format(src)} からの {port} 番を許可するルールが無い");
            Hop("セキュリティグループ", $"{net.Groups[dst.SecurityGroup].Name}: {port} 番 許可 ({rule.Note})");
            return true;
        }

        private static string TargetName(string t) => t switch
        {
            "local" => "local (VPC 内)",
            "igw" => "インターネットゲートウェイ",
            "nat" => "NAT ゲートウェイ",
            "tgw" => "Transit Gateway",
            "vpce-s3" => "S3 ゲートウェイエンドポイント",
            _ => t,
        };

        private static string AttName(string t) => t switch
        {
            "att-pub" => "公開 VPC のアタッチメント",
            "att-priv" => "非公開 VPC のアタッチメント",
            "att-dx" => "Direct Connect ゲートウェイのアタッチメント",
            "att-cvpn" => "Client VPN のアタッチメント",
            _ => t,
        };
    }
}
