namespace AwsQuest.Core.Official;

public enum SourceStatus
{
    /// <summary>本文が基準と同じ。</summary>
    Same,

    /// <summary>本文は変わったが、使っている事実の一節はすべて残っていて値も同じ。</summary>
    TextChanged,

    /// <summary>使っている事実の一節が見つからない、または値が変わった (人が確かめる)。</summary>
    FactChanged,

    /// <summary>取得できなかった。</summary>
    Failed,
}

public static class StatusText
{
    public static string Name(SourceStatus s) => s switch
    {
        SourceStatus.Same => "変化なし",
        SourceStatus.TextChanged => "本文に変化",
        SourceStatus.FactChanged => "要確認",
        _ => "取得失敗",
    };
}

public sealed class FactCheck
{
    public required OfficialFact Fact { get; init; }
    public bool Found { get; init; }

    /// <summary>Pattern で新しい本文から取り出した値。</summary>
    public string? Extracted { get; init; }

    /// <summary>いま基準になっている値。</summary>
    public string? Known { get; init; }

    public List<string> Nearest { get; init; } = [];

    public bool ValueChanged => Extracted is not null && Known is not null && Extracted != Known;

    public bool Ok => Found && !ValueChanged;
}

public sealed class SourceResult
{
    public required OfficialSource Source { get; init; }
    public SourceStatus Status { get; set; }
    public string? Error { get; init; }
    public string? NewText { get; init; }
    public string? BaseText { get; init; }
    public string NewHash { get; init; } = "";
    public List<FactCheck> Facts { get; init; } = [];
    public int Added { get; init; }
    public int Removed { get; init; }

    public List<DiffLine> Diff() => BaseText is null || NewText is null ? [] : LineDiff.Compute(BaseText, NewText);
}

public sealed class FeedResult
{
    public required OfficialFeed Feed { get; init; }
    public List<RssEntry> Entries { get; init; } = [];

    /// <summary>まだ読んでいない (基準日・既読日より新しい) 項目。</summary>
    public List<RssEntry> Fresh { get; init; } = [];
    public string? Error { get; init; }
}

public sealed class WhatsNewResult
{
    public List<RssEntry> Entries { get; init; } = [];
    public List<(RssEntry Entry, string Keyword)> Matched { get; init; } = [];
    public List<(RssEntry Entry, string Keyword)> Fresh { get; init; } = [];
    public string? Error { get; init; }
}

public sealed record PriceCheck(PriceItem Item, decimal Known, decimal? NewPrice)
{
    public bool Changed => NewPrice is not null && NewPrice != Known;
}

public sealed class PriceResult
{
    public required PriceListConfig List { get; init; }
    public string Publication { get; init; } = "";
    public List<PriceCheck> Rows { get; init; } = [];
    public string? Error { get; init; }
}

public sealed class VerifyReport
{
    public DateTime StartedAt { get; init; }
    public DateTime FinishedAt { get; set; }
    public List<SourceResult> Sources { get; } = [];
    public List<FeedResult> Feeds { get; } = [];
    public WhatsNewResult? WhatsNew { get; set; }
    public List<PriceResult> Prices { get; } = [];

    public int Count(SourceStatus s) => Sources.Count(r => r.Status == s);

    public int FreshFeedItems => Feeds.Sum(f => f.Fresh.Count) + (WhatsNew?.Fresh.Count ?? 0);
}

/// <summary>
/// 公式情報の確認。カタログの全出典を取り直し、基準 (反映済みの本文、無ければ事前調査の本文) と比べる。
/// 取得の仕方は Fetch に渡す (テストでは偽物を渡す)。
/// </summary>
public sealed class OfficialVerifier(OfficialCatalog catalog, OfficialState state, Func<string, CancellationToken, Task<string>> fetch)
{
    public int Parallel { get; init; } = 6;

    /// <summary>1 件終わるごとに (済んだ数, 全体の数, 名前)。</summary>
    public Action<int, int, string>? Progress { get; init; }

    public async Task<VerifyReport> RunAsync(bool sources = true, bool feeds = true, bool whatsNew = true, bool price = true, CancellationToken ct = default)
    {
        var report = new VerifyReport { StartedAt = DateTime.Now };
        var total = (sources ? catalog.Sources.Count : 0) + (feeds ? catalog.Feeds.Count : 0) + (whatsNew ? 1 : 0) + (price ? catalog.PriceLists.Count : 0);
        var done = 0;
        void Tick(string name) => Progress?.Invoke(Interlocked.Increment(ref done), total, name);

        using var gate = new SemaphoreSlim(Math.Max(1, Parallel));
        async Task<T> Gated<T>(Func<Task<T>> f)
        {
            await gate.WaitAsync(ct);
            try
            {
                return await f();
            }
            finally
            {
                gate.Release();
            }
        }

        var srcTasks = sources
            ? catalog.Sources.Select(s => Gated(async () =>
            {
                var r = await CheckSourceAsync(s, ct);
                Tick(s.Title);
                return r;
            })).ToList()
            : [];
        var feedTasks = feeds
            ? catalog.Feeds.Select(f => Gated(async () =>
            {
                var r = await CheckFeedAsync(f, ct);
                Tick(f.Title);
                return r;
            })).ToList()
            : [];
        var wnTask = whatsNew ? Gated(async () =>
        {
            var r = await CheckWhatsNewAsync(ct);
            Tick("What's New");
            return r;
        }) : null;
        var priceTasks = price
            ? catalog.PriceLists.Select(pl => Gated(async () =>
            {
                var r = await CheckPriceAsync(pl, ct);
                Tick("Price List " + pl.Name);
                return r;
            })).ToList()
            : [];

        report.Sources.AddRange(await Task.WhenAll(srcTasks));
        report.Feeds.AddRange(await Task.WhenAll(feedTasks));
        if (wnTask is not null) report.WhatsNew = await wnTask;
        report.Prices.AddRange(await Task.WhenAll(priceTasks));
        report.FinishedAt = DateTime.Now;
        return report;
    }

    public async Task<SourceResult> CheckSourceAsync(OfficialSource s, CancellationToken ct = default)
    {
        string raw;
        try
        {
            raw = await fetch(s.FetchUrl, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return new SourceResult { Source = s, Status = SourceStatus.Failed, Error = ex.GetBaseException().Message };
        }
        return Compare(s, raw);
    }

    /// <summary>取ってきた本文を基準と比べる (ネットワーク無しでテストできるよう分けてある)。</summary>
    public SourceResult Compare(OfficialSource s, string raw)
    {
        var text = OfficialText.Normalize(raw, OfficialText.LooksLikeHtml(raw));
        var hash = OfficialText.Sha256(text);
        var baseText = state.BaselineText(s.Id);
        var accepted = state.Accepted.GetValueOrDefault(s.Id);

        var facts = s.Facts.Select(f =>
        {
            var found = OfficialText.Contains(text, f.Anchor);
            var known = accepted?.Values.GetValueOrDefault(f.Key) ?? f.Value;
            return new FactCheck
            {
                Fact = f,
                Found = found,
                Extracted = OfficialText.Extract(text, f.Pattern),
                Known = known,
                Nearest = found ? [] : OfficialText.Nearest(text, f.Anchor),
            };
        }).ToList();

        var (added, removed) = baseText is null ? (0, 0) : hash == state.BaselineHash(s) ? (0, 0) : LineDiff.Count(LineDiff.Compute(baseText, text));
        var status = hash == state.BaselineHash(s) && facts.All(f => f.Ok) ? SourceStatus.Same
            : facts.All(f => f.Ok) ? SourceStatus.TextChanged
            : SourceStatus.FactChanged;
        return new SourceResult
        {
            Source = s, Status = status, NewText = text, BaseText = baseText, NewHash = hash, Facts = facts, Added = added, Removed = removed,
        };
    }

    public async Task<FeedResult> CheckFeedAsync(OfficialFeed f, CancellationToken ct = default)
    {
        try
        {
            var entries = RssParser.Parse(await fetch(f.Url, ct));
            var seen = state.FeedSeen.GetValueOrDefault(f.Id) ?? f.BaselineLatest;
            return new FeedResult { Feed = f, Entries = entries, Fresh = RssParser.NewerThan(entries, seen) };
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return new FeedResult { Feed = f, Error = ex.GetBaseException().Message };
        }
    }

    public async Task<WhatsNewResult> CheckWhatsNewAsync(CancellationToken ct = default)
    {
        try
        {
            var entries = RssParser.Parse(await fetch(catalog.WhatsNew.Url, ct));
            var matched = RssParser.Filter(entries, catalog.WhatsNew.Keywords);
            var seen = state.WhatsNewSeen.Length > 0 ? state.WhatsNewSeen : catalog.CapturedAt;
            var freshSet = RssParser.NewerThan(matched.Select(m => m.Entry), seen).ToHashSet();
            return new WhatsNewResult { Entries = entries, Matched = matched, Fresh = [.. matched.Where(m => freshSet.Contains(m.Entry))] };
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return new WhatsNewResult { Error = ex.GetBaseException().Message };
        }
    }

    public async Task<PriceResult> CheckPriceAsync(PriceListConfig pl, CancellationToken ct = default)
    {
        try
        {
            var parsed = PriceListParser.Parse(await fetch(pl.Url, ct), pl.Items.Select(i => i.UsageType).Distinct().ToList());
            var rows = pl.Items.Select(i => new PriceCheck(i, state.PriceOf(i), PriceListParser.Find(parsed.Rows, i)?.Price)).ToList();
            return new PriceResult { List = pl, Publication = parsed.Publication, Rows = rows };
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return new PriceResult { List = pl, Error = ex.GetBaseException().Message };
        }
    }

    public static HttpClient CreateClient()
    {
        var h = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, AutomaticDecompression = System.Net.DecompressionMethods.All })
        {
            Timeout = TimeSpan.FromSeconds(30),
        };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("AwsAdminQuest/1.0 (learning app; checks AWS official docs)");
        return h;
    }

    /// <summary>HttpClient で取る (404 などは例外にする)。</summary>
    public static Func<string, CancellationToken, Task<string>> HttpFetch(HttpClient http) =>
        async (url, ct) =>
        {
            using var res = await http.GetAsync(url, ct);
            if (!res.IsSuccessStatusCode) throw new HttpRequestException($"HTTP {(int)res.StatusCode} {url}");
            return await res.Content.ReadAsStringAsync(ct);
        };
}
