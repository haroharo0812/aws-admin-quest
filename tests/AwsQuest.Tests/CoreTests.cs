using AwsQuest.Core.Content;
using AwsQuest.Core.Game;
using AwsQuest.Core.Monitor;
using AwsQuest.Core.Net;
using AwsQuest.Core.Official;
using AwsQuest.Core.Plan;

namespace AwsQuest.Tests;

/// <summary>公式の表 (alarms-and-missing-data) の 10 行を、そのまま再現できるか。</summary>
public static class AlarmTests
{
    private static readonly MissingData[] Order = [MissingData.Missing, MissingData.Ignore, MissingData.Breaching, MissingData.NotBreaching];

    private static void Row(string points, int n, int m, params string[] expected)
    {
        for (var i = 0; i < 4; i++)
        {
            // 「Retain current state」は、今の状態がどれでも保つことを 2 通りで確かめる
            foreach (var current in new[] { AlarmState.Ok, AlarmState.Alarm })
            {
                var r = AlarmEvaluator.Evaluate(AlarmEvaluator.ParsePoints(points), n, m, Order[i], current);
                var want = expected[i] == "retain" ? current : expected[i] switch { "OK" => AlarmState.Ok, "ALARM" => AlarmState.Alarm, _ => AlarmState.InsufficientData };
                Assert.Equal(want, r.State, $"{points} {m}/{n} {AlarmEvaluator.Name(Order[i])}");
                Assert.True(r.Documented, $"{points} {m}/{n} {AlarmEvaluator.Name(Order[i])} は公式の表にある");
            }
        }
    }

    [Test]
    public static void 公式の表_3of3()
    {
        Row("0 - X - X", 3, 3, "OK", "OK", "OK", "OK");
        Row("0 - - - -", 3, 3, "OK", "OK", "OK", "OK");
        Row("- - - - -", 3, 3, "INSUFFICIENT", "retain", "ALARM", "OK");
        Row("0 X X - X", 3, 3, "ALARM", "ALARM", "ALARM", "ALARM");
        Row("- - X - -", 3, 3, "ALARM", "retain", "ALARM", "OK");
    }

    [Test]
    public static void 公式の表_2of3()
    {
        Row("0 - X - X", 3, 2, "ALARM", "ALARM", "ALARM", "ALARM");
        Row("0 0 X 0 X", 3, 2, "ALARM", "ALARM", "ALARM", "ALARM");
        Row("0 - X - -", 3, 2, "OK", "OK", "ALARM", "OK");
        Row("- - - - 0", 3, 2, "OK", "OK", "ALARM", "OK");
        Row("- - - X -", 3, 2, "ALARM", "retain", "ALARM", "OK");
    }

    [Test]
    public static void 公式の文章_次の点を待つ例は推定として返す()
    {
        // 「- - - - X」は M=3 ならすぐには ALARM にならない (公式の文章)。どの状態になるかは表に無いので推定
        var r = AlarmEvaluator.Evaluate(AlarmEvaluator.ParsePoints("- - - - X"), 3, 3, MissingData.Missing, AlarmState.Ok);
        Assert.False(r.State == AlarmState.Alarm);
        Assert.False(r.Documented);
    }

    [Test]
    public static void 入力の誤りは例外()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AlarmEvaluator.Evaluate(AlarmEvaluator.ParsePoints("0 0 0"), 2, 3, MissingData.Missing, AlarmState.Ok));
        Assert.Throws<FormatException>(() => AlarmEvaluator.ParsePoints("0 Y"));
        Assert.Equal("0 X -", AlarmEvaluator.Format(AlarmEvaluator.ParsePoints("0 X -")));
    }

    [Test]
    public static void 時系列は先頭を欠けとして評価する()
    {
        var tl = AlarmEvaluator.Timeline(AlarmEvaluator.ParsePoints("X X X 0 0 0"), 3, 3, MissingData.Missing);
        Assert.Equal(AlarmState.Alarm, tl[2].State);
        Assert.Equal(AlarmState.Ok, tl[5].State);
    }
}

public static class NetTests
{
    [Test]
    public static void CIDRと最長一致()
    {
        var c = Cidr.Parse("10.20.0.0/16");
        Assert.True(c.Contains(Ip.Parse("10.20.11.20")));
        Assert.False(c.Contains(Ip.Parse("10.21.0.1")));
        Assert.True(Cidr.Parse("0.0.0.0/0").Contains(Ip.Parse("8.8.8.8")));
        Assert.True(Cidr.Parse("10.0.0.0/8").Contains(c));
        Assert.Equal("10.20.0.0/16", Cidr.Parse("10.20.3.4/16").ToString());
        var net = new NetworkModel();
        var r = net.RouteTables["rtb-app"].Lookup(Ip.Parse("10.20.11.20"))!;
        Assert.Equal("local", r.Target);
        Assert.Equal("vpce-s3", net.RouteTables["rtb-app"].Lookup(NetworkModel.S3Endpoint)!.Target);
        Assert.Equal("tgw", net.RouteTables["rtb-app"].Lookup(Ip.Parse("8.8.8.8"))!.Target);
    }

    [Test]
    public static void 既定の構成では全部の通信が設計どおり()
    {
        var net = new NetworkModel();
        foreach (var f in Tracer.Flows)
        {
            var r = Tracer.Trace(net, f);
            Assert.Equal(f.ShouldReach, r.Success, $"{f.Name}: {r.Summary}");
        }
    }

    [Test]
    public static void 外向きはTGWと公開VPCのNATを通り戻りも届く()
    {
        var r = Tracer.Trace(new NetworkModel(), Tracer.Get("egress"));
        Assert.True(r.Reached && r.ReturnOk, r.Summary);
        Assert.True(r.Hops.Any(h => h.Where == "Transit Gateway"));
        Assert.True(r.Hops.Any(h => h.Where == "NAT ゲートウェイ"));
    }

    [Test]
    public static void 壊すと止まる場所()
    {
        (Faults Fault, string Flow, string Where)[] cases =
        [
            (Faults.DxDown, "onprem-app", "Direct Connect"),
            (Faults.NatDeleted, "egress", "NAT ゲートウェイ"),
            (Faults.TgwDefaultRouteMissing, "egress", "Transit Gateway"),
            (Faults.AppSgAlbRuleMissing, "web", "セキュリティグループ"),
            (Faults.DbNaclDeny, "app-db", "ネットワーク ACL"),
            (Faults.AllowedPrefixMissing, "onprem-app", "Direct Connect ゲートウェイ"),
        ];
        foreach (var (fault, flow, where) in cases)
        {
            var net = new NetworkModel(fault);
            var r = Tracer.Trace(net, Tracer.Get(flow));
            Assert.False(r.Success, $"{fault} で {flow} が届いてしまう");
            Assert.Equal(where, r.Hops.Last(h => !h.Ok).Where, $"{fault} / {flow}");
            Assert.False(Tracer.AsDesigned(net, Tracer.Get(flow)));
        }
    }

    [Test]
    public static void ほかの通信は巻き込まない()
    {
        // 専用線が切れても、インターネット側の通信と VPC 内の通信は届く
        var net = new NetworkModel(Faults.DxDown);
        Assert.True(Tracer.Trace(net, Tracer.Get("web")).Success);
        Assert.True(Tracer.Trace(net, Tracer.Get("app-db")).Success);
        Assert.True(Tracer.Trace(net, Tracer.Get("s3")).Success);
    }

    [Test]
    public static void iPadはVPNが無いと届かず_案を入れると届く()
    {
        var f = Tracer.Get("ipad");
        Assert.False(Tracer.Trace(new NetworkModel(), f).Success);
        Assert.True(Tracer.AsDesigned(new NetworkModel(), f));

        var sub = Tracer.Trace(new NetworkModel(Faults.ClientVpnPlanned), f);
        Assert.True(sub.Success, sub.Summary);
        Assert.True(sub.Hops.Any(h => h.What.Contains("送信元を変換")));

        var tgw = Tracer.Trace(new NetworkModel(Faults.ClientVpnTgw), f);
        Assert.True(tgw.Success, tgw.Summary);
        Assert.True(tgw.Hops.Any(h => h.What.Contains("変換しない")));
        Assert.True(tgw.ReturnOk, "戻りは TGW のクライアント範囲の経路で iPad へ");
    }

    [Test]
    public static void ClientVpnのTGW案で戻り経路が無いと届かない()
    {
        var net = new NetworkModel(Faults.ClientVpnTgw);
        net.Tgw.Routes.RemoveAll(r => r.Target == "att-cvpn");
        var r = Tracer.Trace(net, Tracer.Get("ipad"));
        Assert.True(r.Reached, "行きは届く");
        Assert.False(r.ReturnOk, "VPC 側から iPad へ戻れない");
    }
}

public static class OfficialTextTests
{
    [Test]
    public static void Markdown版のURL()
    {
        Assert.Equal("https://docs.aws.amazon.com/vpc/latest/userguide/x.md", OfficialText.FetchUrlOf("https://docs.aws.amazon.com/vpc/latest/userguide/x.html"));
        Assert.Equal("https://aws.amazon.com/vpn/pricing/", OfficialText.FetchUrlOf("https://aws.amazon.com/vpn/pricing/"));
    }

    [Test]
    public static void 正規化は改行と行末と空行だけをそろえる()
    {
        var a = OfficialText.Normalize("# T\r\n\r\n\r\nline  \r\n", false);
        Assert.Equal("# T\n\nline\n", a);
        Assert.Equal(OfficialText.Sha256(a), OfficialText.Sha256(OfficialText.Normalize("# T\n\nline\n\n", false)));
    }

    [Test]
    public static void HTMLは本文の文字だけにする()
    {
        var t = OfficialText.Normalize("<html><head><title>x</title><script>var a=1;</script></head><body><p>Hello&nbsp;<b>AWS</b></p><div>Next</div></body></html>", true);
        Assert.True(t.Contains("Hello AWS"), t);
        Assert.True(t.Contains("Next"));
        Assert.False(t.Contains("var a"));
    }

    [Test]
    public static void 一節は強調記号と空白の違いを無視して探す()
    {
        var md = "| Private or public virtual interfaces | **50** |\nThe `ConnectionState` is 1 or 0.\nINSUFFICIENT\\_DATA";
        Assert.True(OfficialText.Contains(md, "Private or public virtual interfaces | 50"));
        Assert.True(OfficialText.Contains(md, "The ConnectionState is 1"));
        Assert.True(OfficialText.Contains(md, "INSUFFICIENT_DATA"));
        Assert.False(OfficialText.Contains(md, "is 2 or 0"));
    }

    [Test]
    public static void 値の取り出しと近い行()
    {
        var md = "| Routes per BGP session on a private virtual interface | 100 | ... |";
        Assert.Equal("100", OfficialText.Extract(md, @"private virtual interface \| ([0-9,]+) \|"));
        Assert.Null(OfficialText.Extract(md, null));
        var near = OfficialText.Nearest("a\nRoutes per BGP session on a transit virtual interface | 200 |\nzzz", "Routes per BGP session on a private virtual interface");
        Assert.Equal(1, near.Count);
        Assert.True(near[0].Contains("transit"));
    }

    [Test]
    public static void 行差分()
    {
        var d = LineDiff.Compute("a\nb\nc\nd\n", "a\nB\nc\nd\ne\n");
        Assert.Equal((2, 1), LineDiff.Count(d));
        Assert.Equal("a", d[0].Text);
        Assert.True(d.Any(x => x.Kind == DiffKind.Removed && x.Text == "b"));
        Assert.True(d.Any(x => x.Kind == DiffKind.Added && x.Text == "B"));
        var h = LineDiff.Hunks(LineDiff.Compute(string.Join("\n", Enumerable.Range(0, 30)), string.Join("\n", Enumerable.Range(0, 30).Select(i => i == 15 ? "x" : i.ToString()))), 1);
        Assert.Equal(4, h.Count);
        Assert.Equal(0, LineDiff.Count(LineDiff.Compute("same\n", "same\n")).Added);
    }

    [Test]
    public static void RSSを新しい順に読み_基準日より新しいものを拾う()
    {
        const string xml = """
            <rss version="2.0"><channel><title>t</title>
            <item><title>Old</title><link>https://x/1</link><pubDate>Thu, 30 Jul 2026 19:00:00 GMT</pubDate><guid>1</guid></item>
            <item><title>New &amp; shiny</title><link>https://x/2</link><description>&lt;p&gt;Hello&lt;/p&gt;</description><pubDate>Tue, 15 Sep 2026 19:00:00 GMT</pubDate><guid>2</guid></item>
            </channel></rss>
            """;
        var e = RssParser.Parse(xml);
        Assert.Equal("New & shiny", e[0].Title);
        Assert.Equal("2026-09-15", e[0].Date);
        Assert.Equal("Hello", e[0].Summary);
        Assert.Equal(1, RssParser.NewerThan(e, "2026-08-01").Count);
        Assert.Equal(0, RssParser.NewerThan(e, "2026-09-15").Count);
        Assert.Equal(1, RssParser.Filter(e, ["shiny"]).Count);
    }

    [Test]
    public static void PriceListのCSVを読み_説明と段で選ぶ()
    {
        const string csv = """
            "FormatVersion","v1.0"
            "Disclaimer","x"
            "Publication Date","2026-10-05T16:49:36Z"
            "Version","1"
            "OfferCode","AmazonVPC"
            "SKU","OfferTermCode","RateCode","TermType","PriceDescription","EffectiveDate","StartingRange","EndingRange","Unit","PricePerUnit","Currency","usageType"
            "A","t","r","OnDemand","$0.07 per Transit Gateway VPC Attachment Hour","2026-10-01","0","Inf","hour","0.0700000000","USD","APN1-TransitGateway-Hours"
            "B","t","r","OnDemand","$0.07 per Transit Gateway DirectConnect Attachment Hour","2026-10-01","0","Inf","hour","0.0800000000","USD","APN1-TransitGateway-Hours"
            "C","t","r","OnDemand","USD0.26 per hours, tier 2","2026-10-01","148800","Inf","hours","0.2600000000","USD","APN1-VerifiedAccess-App-Hours"
            "D","t","r","OnDemand","USD0.35 per hours, tier 1","2026-10-01","0","148800","hours","0.3500000000","USD","APN1-VerifiedAccess-App-Hours"
            """;
        var r = PriceListParser.Parse(csv);
        Assert.Equal("2026-10-05T16:49:36Z", r.Publication);
        Assert.Equal(4, r.Rows.Count);
        Assert.Equal(0.08m, PriceListParser.Find(r.Rows, new PriceItem { UsageType = "APN1-TransitGateway-Hours", Match = "DirectConnect" })!.Price);
        Assert.Equal(0.35m, PriceListParser.Find(r.Rows, new PriceItem { UsageType = "APN1-VerifiedAccess-App-Hours" })!.Price);
        Assert.True(PriceListParser.SplitCsv("a,\"b,c\",\"d\"\"e\"").SequenceEqual(["a", "b,c", "d\"e"]));
    }
}

public static class VerifierTests
{
    private static OfficialCatalog Mini() => new()
    {
        CapturedAt = "2026-10-12",
        Sources =
        [
            new OfficialSource
            {
                Id = "s1", Title = "Quotas", Url = "https://docs.aws.amazon.com/x/latest/ug/limits.html",
                Hash = OfficialText.Sha256(OfficialText.Normalize("# Q\n| Transit VIFs | 4 |\nfoo\n", false)),
                Facts = [new OfficialFact { Key = "t.vif", Ja = "4 個", Anchor = "Transit VIFs | 4", Value = "4", Pattern = @"Transit VIFs \| ([0-9]+) \|" }],
            },
        ],
        Feeds = [new OfficialFeed { Id = "f1", Title = "RN", Url = "https://feed", BaselineLatest = "2026-09-01" }],
        WhatsNew = new WhatsNewConfig { Url = "https://wn", Keywords = ["Direct Connect"] },
        PriceLists = [new PriceListConfig { Name = "P", Url = "https://price", Items = [new PriceItem { Id = "p1", UsageType = "U1", Price = 1.0m, Ja = "x", Unit = "時間" }] }],
    };

    private static Func<string, CancellationToken, Task<string>> Fake(string md, bool failMd = false) => (url, _) => url switch
    {
        "https://docs.aws.amazon.com/x/latest/ug/limits.md" => failMd ? throw new HttpRequestException("HTTP 404") : Task.FromResult(md),
        "https://feed" => Task.FromResult("<rss><channel><item><title>New</title><pubDate>Tue, 15 Sep 2026 19:00:00 GMT</pubDate></item></channel></rss>"),
        "https://wn" => Task.FromResult("<rss><channel><item><title>AWS Direct Connect adds X</title><pubDate>Tue, 13 Oct 2026 01:00:00 GMT</pubDate></item><item><title>Other</title><pubDate>Tue, 13 Oct 2026 01:00:00 GMT</pubDate></item></channel></rss>"),
        "https://price" => Task.FromResult("\"Publication Date\",\"2026-10-05\"\n\"SKU\",\"a\",\"b\",\"c\",\"PriceDescription\",\"usageType\",\"PricePerUnit\"\n\"1\",\"\",\"\",\"\",\"d\",\"U1\",\"1.2\""),
        _ => throw new InvalidOperationException(url),
    };

    [Test]
    public static void 判定_変化なし_本文変化_要確認_失敗()
    {
        var cat = Mini();
        var state = OfficialState.InMemory();
        var same = new OfficialVerifier(cat, state, Fake("# Q\n| Transit VIFs | 4 |\nfoo\n")).RunAsync().Result;
        Assert.Equal(SourceStatus.Same, same.Sources[0].Status);

        var text = new OfficialVerifier(cat, state, Fake("# Q\n| Transit VIFs | 4 |\nfoo bar\n")).RunAsync().Result;
        Assert.Equal(SourceStatus.TextChanged, text.Sources[0].Status);

        var fact = new OfficialVerifier(cat, state, Fake("# Q\n| Transit VIFs | 8 |\nfoo\n")).RunAsync().Result;
        var fc = fact.Sources[0].Facts[0];
        Assert.Equal(SourceStatus.FactChanged, fact.Sources[0].Status);
        Assert.False(fc.Found);
        Assert.True(fc.ValueChanged);
        Assert.Equal("8", fc.Extracted);

        var fail = new OfficialVerifier(cat, state, Fake("", failMd: true)).RunAsync().Result;
        Assert.Equal(SourceStatus.Failed, fail.Sources[0].Status);
    }

    [Test]
    public static void 更新履歴_WhatsNew_料金()
    {
        var cat = Mini();
        var r = new OfficialVerifier(cat, OfficialState.InMemory(), Fake("# Q\n| Transit VIFs | 4 |\nfoo\n")).RunAsync().Result;
        Assert.Equal(1, r.Feeds[0].Fresh.Count);
        Assert.Equal(1, r.WhatsNew!.Matched.Count);
        Assert.Equal(1, r.WhatsNew.Fresh.Count);
        Assert.Equal(1.2m, r.Prices[0].Rows[0].NewPrice);
        Assert.True(r.Prices[0].Rows[0].Changed);
        Assert.Equal(2, r.FreshFeedItems);
    }

    [Test]
    public static void 反映すると次の基準と台詞の値が変わり_取消で戻る()
    {
        var cat = Mini();
        var state = OfficialState.InMemory();
        var book = new FactBook(cat, state);
        Assert.Equal("4", book.Fill("{t.vif}"));
        var r = new OfficialVerifier(cat, state, Fake("# Q\n| Transit VIFs | 8 |\nfoo\n")).RunAsync().Result;
        state.Record(r);
        Assert.Equal(FactState.NeedsReview, book.StateOf("t.vif"));
        Assert.Equal(1, book.CountNeedsReview);

        state.Accept(r.Sources[0]);
        Assert.Equal("8", book.Fill("{t.vif}"));
        Assert.Equal(FactState.NeedsReview, book.StateOf("t.vif"), "一節は見つからないので人の確認が要る");
        var again = new OfficialVerifier(cat, state, Fake("# Q\n| Transit VIFs | 8 |\nfoo\n")).RunAsync().Result;
        Assert.Equal(SourceStatus.FactChanged, again.Sources[0].Status, "一節はカタログの英文のままなので要確認は続く");
        Assert.Equal(0, again.Sources[0].Added + again.Sources[0].Removed);

        state.Revert("s1");
        Assert.Equal("4", book.Fill("{t.vif}"));
        Assert.Equal(FactState.Verified, book.StateOf("t.vif"));

        state.AcceptPrices(r.Prices[0]);
        Assert.Equal("1.2", book.Fill("{price.p1}"));
        Assert.Equal(FactState.Updated, book.StateOf("price.p1"));
        state.MarkFeedsSeen(r);
        Assert.Equal("2026-09-15", state.FeedSeen["f1"]);
    }

    [Test]
    public static void 反映はファイルに保存され読み直せる()
    {
        var dir = Path.Combine(Path.GetTempPath(), "awsq_state_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var cat = Mini();
            var state = OfficialState.Load(dir);
            var r = new OfficialVerifier(cat, state, Fake("# Q\n| Transit VIFs | 4 |\nfoo bar\n")).RunAsync().Result;
            state.Record(r);
            state.Accept(r.Sources[0]);
            state.Save();
            var back = OfficialState.Load(dir);
            Assert.Equal(r.Sources[0].NewHash, back.Accepted["s1"].Hash);
            Assert.Equal("# Q\n| Transit VIFs | 4 |\nfoo bar\n", back.BaselineText("s1"));
            var same = new OfficialVerifier(cat, back, Fake("# Q\n| Transit VIFs | 4 |\nfoo bar\n")).RunAsync().Result;
            Assert.Equal(SourceStatus.Same, same.Sources[0].Status);
            File.WriteAllText(Path.Combine(dir, "state.json"), "{ broken");
            Assert.Equal(0, OfficialState.Load(dir).Accepted.Count);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}

/// <summary>埋め込みの事前調査 (カタログと本文) の整合。</summary>
public static class CatalogTests
{
    private static OfficialCatalog C => OfficialCatalog.Bundled;

    [Test]
    public static void 事前調査の規模()
    {
        Assert.True(C.Sources.Count >= 200, $"出典 {C.Sources.Count}");
        Assert.True(C.AllFacts.Count() >= 800, $"事実 {C.AllFacts.Count()}");
        Assert.True(C.Feeds.Count >= 15);
        Assert.Equal(2, C.PriceLists.Count);
        Assert.Equal("2026-10-12", C.CapturedAt);
        foreach (var cat in Enum.GetValues<Category>().Where(c => c != Category.Overview))
            Assert.True(C.Sources.Any(s => s.Category == cat), $"分野 {CategoryText.Name(cat)} の出典が無い");
    }

    [Test]
    public static void IDと名前が重ならない()
    {
        Assert.Equal(C.Sources.Count, C.Sources.Select(s => s.Id).Distinct().Count());
        Assert.Equal(C.AllFacts.Count(), C.AllFacts.Select(f => f.Key).Distinct().Count());
        Assert.Equal(C.AllPrices.Count(), C.AllPrices.Select(p => p.Id).Distinct().Count());
        Assert.Equal(C.Feeds.Count, C.Feeds.Select(f => f.Id).Distinct().Count());
    }

    [Test]
    public static void 出典はすべて公式サイト()
    {
        foreach (var s in C.Sources)
            Assert.True(s.Url.StartsWith("https://docs.aws.amazon.com/") || s.Url.StartsWith("https://aws.amazon.com/"), s.Url);
        foreach (var p in C.PriceLists) Assert.True(p.Url.StartsWith("https://pricing.us-east-1.amazonaws.com/offers/"), p.Url);
        foreach (var f in C.Feeds) Assert.True(f.Url.StartsWith("https://docs.aws.amazon.com/") && f.Url.EndsWith(".rss"), f.Url);
    }

    [Test]
    public static void 全出典の控えの本文があり_ハッシュが合い_全部の一節が載っている()
    {
        foreach (var s in C.Sources)
        {
            var text = OfficialCatalog.BundledBaseline(s.Id);
            Assert.NotNull(text, $"{s.Id} の控えが無い");
            Assert.Equal(s.Hash, OfficialText.Sha256(text!), s.Id);
            foreach (var f in s.Facts)
            {
                Assert.True(f.Anchor.Length >= 8, $"{f.Key} の一節が短すぎる");
                Assert.True(OfficialText.Contains(text!, f.Anchor), $"{s.Id} / {f.Key}: 「{f.Anchor}」");
                Assert.True(f.Ja.Length > 4, f.Key);
            }
        }
    }

    [Test]
    public static void 控えをそのまま比べると全部変化なし()
    {
        var v = new OfficialVerifier(C, OfficialState.InMemory(), (_, _) => Task.FromResult(""));
        foreach (var s in C.Sources)
        {
            var r = v.Compare(s, OfficialCatalog.BundledBaseline(s.Id)!);
            Assert.Equal(SourceStatus.Same, r.Status, s.Id);
        }
    }

    [Test]
    public static void 料金の控え()
    {
        Assert.Equal(2.142m, C.Price("dx-10g")!.Price);
        Assert.Equal(0.15m, C.Price("cvpn-assoc")!.Price);
        foreach (var p in C.PriceLists) Assert.True(p.Publication.StartsWith("2026-"), p.Name);
        foreach (var i in C.AllPrices) Assert.True(i.Price > 0 && i.UsageType.StartsWith("APN1-"), i.Id);
    }

    [Test]
    public static void 確かめきれなかったことも同梱()
    {
        using var s = typeof(OfficialCatalog).Assembly.GetManifestResourceStream("unverified.json");
        Assert.NotNull(s);
        var list = System.Text.Json.JsonSerializer.Deserialize<List<string>>(s!)!;
        Assert.True(list.Count >= 20);
        Assert.True(list.Any(x => x.Contains("iPad") || x.Contains("iOS")));
    }
}

/// <summary>台本・比較表が、カタログにある事実だけを拠りどころにしているか。</summary>
public static class ContentTests
{
    private static readonly FactBook Book = new(OfficialCatalog.Bundled, OfficialState.InMemory());

    [Test]
    public static void 台詞の差し込みと拠りどころはすべてカタログにある()
    {
        foreach (var s in StageCatalog.All)
        {
            foreach (var b in s.Beats)
                foreach (var k in b.AllRefs)
                    Assert.True(Book.Knows(k), $"STAGE {s.No} {b.Scene}: {k}");
            foreach (var q in s.Quiz)
            {
                foreach (var k in (q.Refs ?? []).Concat(FactBook.KeysIn(q.Question + string.Join("", q.Choices) + q.Explanation)))
                    Assert.True(Book.Knows(k), $"STAGE {s.No} クイズ: {k}");
            }
        }
    }

    [Test]
    public static void 差し込みは値に置き換わり_括弧が残らない()
    {
        foreach (var b in StageCatalog.All.SelectMany(s => s.Beats))
        {
            var t = Book.Fill(b.Text);
            Assert.False(t.Contains('{') || t.Contains('}'), t);
            Assert.False(t.Contains(FactBook.Missing), t);
        }
        Assert.Equal("100", Book.Fill("{dx.bgp.private.routes}"));
        Assert.Equal("2.142", Book.Fill("{price.dx-10g}"));
        Assert.Equal("{no.such.key}", Book.Fill("{no.such.key}"));
    }

    [Test]
    public static void 多くのコマが公式の事実を拠りどころにしている()
    {
        var beats = StageCatalog.All.SelectMany(s => s.Beats).ToList();
        var withRefs = beats.Count(b => b.AllRefs.Any());
        Assert.True(withRefs * 100 / beats.Count >= 70, $"{withRefs}/{beats.Count}");
    }

    [Test]
    public static void ステージとクイズの形()
    {
        Assert.Equal(12, StageCatalog.All.Count);
        Assert.True(Enumerable.Range(1, 12).SequenceEqual(StageCatalog.All.Select(s => s.No)));
        foreach (var s in StageCatalog.All)
        {
            Assert.True(s.Beats.Count >= 6, $"STAGE {s.No}");
            Assert.Equal(3, s.Quiz.Count, $"STAGE {s.No}");
            Assert.True(s.Terms.Count >= 5, $"STAGE {s.No}");
            foreach (var q in s.Quiz)
            {
                Assert.True(q.Answer >= 0 && q.Answer < q.Choices.Length);
                Assert.Equal(q.Choices.Length, q.Choices.Distinct().Count(), q.Question);
            }
            Assert.True(s.Terms.All(t => t.Stage == s.No));
        }
        Assert.Equal(StageCatalog.All.SelectMany(s => s.Terms).Count(), StageCatalog.All.SelectMany(s => s.Terms).Select(t => t.Word).Distinct().Count());
    }

    [Test]
    public static void 章の最初は最初から選べる()
    {
        _ = StageCatalog.All;
        var p = new GameProgress();
        Assert.True(p.IsUnlocked(1));
        Assert.False(p.IsUnlocked(2), "運用監視は着任の続き");
        Assert.True(p.IsUnlocked(StageCatalog.All.First(s => s.Phase == Phase.Build).No));
        Assert.True(p.IsUnlocked(StageCatalog.All.First(s => s.Phase == Phase.Plan).No));
        p.Record(2, 300, 2);
        Assert.True(p.IsUnlocked(3));
    }

    [Test]
    public static void iPad案と運用表の根拠はカタログにある()
    {
        foreach (var o in Plans.Remote)
        {
            Assert.True(o.Keys.Length > 0, o.Name);
            foreach (var k in o.Keys) Assert.True(Book.Knows(k), $"{o.Name}: {k}");
            if (o.PriceKey is { } pk) Assert.True(Book.Knows("price." + pk), pk);
        }
        foreach (var w in Plans.Watch) foreach (var k in w.Keys) Assert.True(Book.Knows(k), $"{w.Target}: {k}");
        Assert.True(Plans.Remote.Any(o => o.Ipad == Verdict.Yes));
        Assert.True(Plans.Remote.Any(o => o.Ipad == Verdict.No));
    }

    [Test]
    public static void 採点と保存()
    {
        Assert.Equal(450, GameProgress.Score([1, 1, 1]));
        Assert.Equal(200, GameProgress.Score([1, 2, 3]));
        Assert.Equal(3, GameProgress.Stars(3, 3));
        var path = Path.Combine(Path.GetTempPath(), "awsq_p_" + Guid.NewGuid().ToString("N")[..8] + ".json");
        var p = new GameProgress();
        p.Record(3, 300, 2);
        p.Save(path);
        Assert.True(GameProgress.Load(path).Of(3).Cleared);
        File.Delete(path);
    }
}
