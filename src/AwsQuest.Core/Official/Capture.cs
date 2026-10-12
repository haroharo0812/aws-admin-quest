using System.Text;

namespace AwsQuest.Core.Official;

/// <summary>
/// 事前調査の取り込み (開発者用)。カタログの全出典を実際に取り直し、
/// 正規化した本文を Data\baseline\&lt;ID&gt;.txt に、そのハッシュをカタログに書く。
/// 更新履歴と料金表も取り直して控えにする。一節が見つからない事実は一覧にして返す (カタログを直す手がかり)。
/// </summary>
public static class Capture
{
    public sealed record Result(int Sources, int Facts, List<string> Problems);

    public static async Task<Result> RunAsync(OfficialCatalog catalog, Func<string, CancellationToken, Task<string>> fetch, string dataDir, Action<string> log, CancellationToken ct = default)
    {
        var problems = new List<string>();
        var dir = Path.Combine(dataDir, "baseline");
        Directory.CreateDirectory(dir);
        using var gate = new SemaphoreSlim(6);
        var done = 0;

        await Task.WhenAll(catalog.Sources.Select(async s =>
        {
            await gate.WaitAsync(ct);
            try
            {
                string raw;
                try
                {
                    raw = await fetch(s.FetchUrl, ct);
                }
                catch (Exception ex)
                {
                    lock (problems) problems.Add($"{s.Id}: 取得失敗 {ex.GetBaseException().Message}");
                    return;
                }
                var text = OfficialText.Normalize(raw, OfficialText.LooksLikeHtml(raw));
                s.Hash = OfficialText.Sha256(text);
                await File.WriteAllTextAsync(Path.Combine(dir, s.Id + ".txt"), text, new UTF8Encoding(false), ct);
                foreach (var f in s.Facts)
                {
                    if (!OfficialText.Contains(text, f.Anchor))
                        lock (problems) problems.Add($"{s.Id} / {f.Key}: 一節が見つからない「{f.Anchor}」");
                    if (f.Pattern is not null)
                    {
                        var v = OfficialText.Extract(text, f.Pattern);
                        if (v is null) lock (problems) problems.Add($"{s.Id} / {f.Key}: Pattern で値が取れない");
                        else if (f.Value is not null && v != f.Value) lock (problems) problems.Add($"{s.Id} / {f.Key}: 値が違う {f.Value} → {v}");
                    }
                }
                log($"  [{Interlocked.Increment(ref done)}/{catalog.Sources.Count}] {s.Id} ({text.Length:N0} 文字)");
            }
            finally
            {
                gate.Release();
            }
        }));

        foreach (var f in catalog.Feeds)
        {
            try
            {
                var entries = RssParser.Parse(await fetch(f.Url, ct));
                f.Items = [.. entries.Take(10).Select(e => new FeedItem(e.Date, e.Title, e.Link))];
                f.BaselineLatest = entries.Count > 0 ? entries[0].Date : "";
                if (f.Title.Length == 0) f.Title = f.Id;
                log($"  更新履歴 {f.Title}: 最新 {f.BaselineLatest}");
            }
            catch (Exception ex)
            {
                problems.Add($"更新履歴 {f.Url}: {ex.GetBaseException().Message}");
            }
        }

        try
        {
            var wn = RssParser.Parse(await fetch(catalog.WhatsNew.Url, ct));
            catalog.WhatsNew.Items = [.. RssParser.Filter(wn, catalog.WhatsNew.Keywords).Take(30).Select(m => new FeedItem(m.Entry.Date, m.Entry.Title, m.Entry.Link))];
            log($"  What's New: {wn.Count} 件中 関係あり {catalog.WhatsNew.Items.Count} 件を控えに");
        }
        catch (Exception ex)
        {
            problems.Add($"What's New: {ex.GetBaseException().Message}");
        }

        foreach (var pl in catalog.PriceLists)
        {
            try
            {
                var parsed = PriceListParser.Parse(await fetch(pl.Url, ct), pl.Items.Select(i => i.UsageType).Distinct().ToList());
                pl.Publication = parsed.Publication;
                foreach (var item in pl.Items)
                {
                    var row = PriceListParser.Find(parsed.Rows, item);
                    if (row is null) problems.Add($"料金 {item.Id}: {item.UsageType} が見つからない");
                    else if (row.Price != item.Price)
                    {
                        problems.Add($"料金 {item.Id}: {item.Price} → {row.Price} (カタログを更新)");
                        item.Price = row.Price;
                    }
                }
                log($"  料金 {pl.Name}: 公開日 {pl.Publication}");
            }
            catch (Exception ex)
            {
                problems.Add($"料金 {pl.Name}: {ex.GetBaseException().Message}");
            }
        }

        await File.WriteAllTextAsync(Path.Combine(dataDir, "official-catalog.json"), catalog.ToJson(), new UTF8Encoding(false), ct);
        return new Result(catalog.Sources.Count, catalog.AllFacts.Count(), problems);
    }
}
