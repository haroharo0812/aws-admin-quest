using System.Net;
using System.Text;

namespace AwsQuest.Core.Official;

/// <summary>
/// 確認結果の報告書 (HTML 1 枚・外部ファイルなし) と、事前調査の一覧 (調査メモ) を書き出す。
/// 外部リンクはすべて新しいタブで開く。
/// </summary>
public static class ReportWriter
{
    private const string Style = """
        <style>
        :root{--bg:#fbfaf7;--fg:#1d2433;--mute:#5b6372;--line:#d9d4ca;--ok:#1b7f4b;--warn:#b25e00;--bad:#b3261e;--add:#e6f4ea;--del:#fce8e6;--card:#fff}
        @media (prefers-color-scheme:dark){:root{--bg:#14171c;--fg:#e8e6e1;--mute:#9aa3b2;--line:#323844;--ok:#5fd08f;--warn:#f0a44b;--bad:#ff8a80;--add:#17331f;--del:#3a1d1b;--card:#1b1f26}}
        body{margin:0;background:var(--bg);color:var(--fg);font:15px/1.7 "Yu Gothic UI","Meiryo",sans-serif}
        main{max-width:1100px;margin:0 auto;padding:24px 16px 64px}
        h1{font-size:24px;margin:0 0 4px} h2{font-size:19px;margin:32px 0 8px;border-bottom:2px solid var(--line);padding-bottom:4px}
        h3{font-size:16px;margin:20px 0 6px}
        .mute{color:var(--mute)} .ok{color:var(--ok)} .warn{color:var(--warn)} .bad{color:var(--bad)}
        table{border-collapse:collapse;width:100%;margin:8px 0;background:var(--card)}
        th,td{border:1px solid var(--line);padding:4px 8px;vertical-align:top;text-align:left;font-size:14px}
        th{background:color-mix(in srgb,var(--line) 40%,transparent)}
        .tiles{display:flex;flex-wrap:wrap;gap:8px;margin:12px 0}
        .tile{border:1px solid var(--line);background:var(--card);padding:8px 14px;border-radius:6px;min-width:120px}
        .tile b{display:block;font-size:22px}
        pre{background:var(--card);border:1px solid var(--line);padding:8px;overflow-x:auto;font:12px/1.5 Consolas,monospace;white-space:pre-wrap;word-break:break-all}
        .a{background:var(--add)} .d{background:var(--del)} .gap{color:var(--mute)}
        code{font-family:Consolas,monospace;font-size:13px}
        a{color:inherit}
        </style>
        """;

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? "");

    private static string Link(string url, string? text = null) =>
        $"<a href=\"{H(url)}\" target=\"_blank\" rel=\"noopener\">{H(text ?? url)}</a>";

    private static string Cls(SourceStatus s) => s switch
    {
        SourceStatus.Same => "ok",
        SourceStatus.TextChanged => "mute",
        SourceStatus.FactChanged => "warn",
        _ => "bad",
    };

    public static string Report(VerifyReport r, OfficialCatalog catalog)
    {
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html lang=\"ja\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
        sb.Append("<title>AWS 公式情報の確認結果</title>").Append(Style).Append("</head><body><main>");
        sb.Append("<h1>AWS 公式情報の確認結果</h1>");
        sb.Append($"<p class=\"mute\">確認 {r.StartedAt:yyyy-MM-dd HH:mm} 〜 {r.FinishedAt:HH:mm:ss}・基準は事前調査 ({H(catalog.CapturedAt)}) または利用者が反映した本文</p>");
        sb.Append("<div class=\"tiles\">");
        foreach (var s in Enum.GetValues<SourceStatus>())
            sb.Append($"<div class=\"tile\"><span class=\"{Cls(s)}\">{StatusText.Name(s)}</span><b>{r.Count(s)}</b></div>");
        sb.Append($"<div class=\"tile\">更新履歴の新着<b>{r.FreshFeedItems}</b></div></div>");
        sb.Append("<p>「要確認」は、ゲームや管理コンソールが使っている事実の英文の一節が見つからない (または値が変わった) 出典です。本文の差分と、近い行を見て内容を確かめてください。</p>");

        sb.Append("<h2>出典ごとの結果</h2><table><tr><th>分野</th><th>出典</th><th>状態</th><th>増 / 減 (行)</th><th>事実</th></tr>");
        foreach (var s in r.Sources.OrderBy(x => x.Status == SourceStatus.Same).ThenBy(x => x.Source.Category))
        {
            var ok = s.Facts.Count(f => f.Ok);
            sb.Append($"<tr><td>{H(CategoryText.Name(s.Source.Category))}</td><td>{Link(s.Source.Url, s.Source.Title)}<br><span class=\"mute\">{H(s.Source.Service)}</span></td>");
            sb.Append($"<td class=\"{Cls(s.Status)}\">{StatusText.Name(s.Status)}{(s.Error is null ? "" : "<br>" + H(s.Error))}</td>");
            sb.Append($"<td>+{s.Added} / -{s.Removed}</td><td>{ok} / {s.Facts.Count} 確認</td></tr>");
        }
        sb.Append("</table>");

        foreach (var s in r.Sources.Where(x => x.Status is SourceStatus.FactChanged or SourceStatus.TextChanged))
        {
            sb.Append($"<h3 class=\"{Cls(s.Status)}\">{H(s.Source.Title)} — {StatusText.Name(s.Status)}</h3>");
            sb.Append($"<p>{Link(s.Source.Url)}</p>");
            var bad = s.Facts.Where(f => !f.Ok).ToList();
            if (bad.Count > 0)
            {
                sb.Append("<table><tr><th>事実</th><th>探した一節</th><th>近い行 (新しい本文)</th></tr>");
                foreach (var f in bad)
                {
                    sb.Append($"<tr><td><code>{H(f.Fact.Key)}</code><br>{H(f.Fact.Ja)}");
                    if (f.ValueChanged) sb.Append($"<br><b class=\"warn\">値: {H(f.Known)} → {H(f.Extracted)}</b>");
                    sb.Append($"</td><td><code>{H(f.Fact.Anchor)}</code></td><td>{string.Join("<br>", f.Nearest.Select(H))}</td></tr>");
                }
                sb.Append("</table>");
            }
            var hunks = LineDiff.Hunks(s.Diff());
            if (hunks.Count > 0)
            {
                sb.Append("<pre>");
                foreach (var d in hunks.Take(400))
                {
                    if (d is null)
                    {
                        sb.Append("<span class=\"gap\">  …</span>\n");
                        continue;
                    }
                    var (cls, mark) = d.Kind switch { DiffKind.Added => ("a", "+ "), DiffKind.Removed => ("d", "- "), _ => ("", "  ") };
                    sb.Append(cls.Length > 0 ? $"<span class=\"{cls}\">{mark}{H(d.Text)}</span>\n" : $"{mark}{H(d.Text)}\n");
                }
                sb.Append("</pre>");
            }
        }

        sb.Append("<h2>ドキュメントの更新履歴 (Release notes)</h2><table><tr><th>ドキュメント</th><th>新着</th><th>最新の項目</th></tr>");
        foreach (var f in r.Feeds)
        {
            sb.Append($"<tr><td>{Link(f.Feed.Url, f.Feed.Title)}</td>");
            if (f.Error is not null)
            {
                sb.Append($"<td class=\"bad\">取得失敗</td><td>{H(f.Error)}</td></tr>");
                continue;
            }
            sb.Append($"<td class=\"{(f.Fresh.Count > 0 ? "warn" : "ok")}\">{f.Fresh.Count} 件</td><td>");
            foreach (var e in f.Entries.Take(5))
                sb.Append($"{(f.Fresh.Contains(e) ? "<b class=\"warn\">新</b> " : "")}{H(e.Date)} {Link(e.Link.Length > 0 ? e.Link : f.Feed.Url, e.Title)}<br>");
            sb.Append("</td></tr>");
        }
        sb.Append("</table>");

        if (r.WhatsNew is { } w)
        {
            sb.Append($"<h2>What's New (この基盤に関係する語で絞り込み)</h2><p>{Link(catalog.WhatsNew.Url)}</p>");
            if (w.Error is not null) sb.Append($"<p class=\"bad\">取得失敗: {H(w.Error)}</p>");
            else
            {
                sb.Append($"<p>全 {w.Entries.Count} 件のうち関係あり {w.Matched.Count} 件・未読 {w.Fresh.Count} 件</p><table><tr><th>日付</th><th>題名</th><th>一致した語</th></tr>");
                foreach (var (e, k) in w.Matched.Take(60))
                    sb.Append($"<tr><td>{(w.Fresh.Any(x => x.Entry == e) ? "<b class=\"warn\">新</b> " : "")}{H(e.Date)}</td><td>{Link(e.Link, e.Title)}</td><td>{H(k)}</td></tr>");
                sb.Append("</table>");
            }
        }

        foreach (var p in r.Prices)
        {
            sb.Append($"<h2>料金 (Price List API・{H(p.List.Name)})</h2><p>{Link(p.List.Url)}</p>");
            if (p.Error is not null) sb.Append($"<p class=\"bad\">取得失敗: {H(p.Error)}</p>");
            else
            {
                sb.Append($"<p>公開日 {H(p.Publication)}</p><table><tr><th>項目</th><th>usageType</th><th>基準</th><th>最新</th></tr>");
                foreach (var row in p.Rows)
                    sb.Append($"<tr><td>{H(row.Item.Ja)}</td><td><code>{H(row.Item.UsageType)}</code></td><td>{row.Known} USD/{H(row.Item.Unit)}</td><td class=\"{(row.NewPrice is null ? "bad" : row.Changed ? "warn" : "ok")}\">{(row.NewPrice is null ? "見つからない" : row.NewPrice + " USD")}</td></tr>");
                sb.Append("</table>");
            }
        }
        sb.Append("</main></body></html>");
        return sb.ToString();
    }

    /// <summary>事前調査の一覧 (出典ごとの事実と一節)。docs/調査メモ.html になる。</summary>
    public static string CatalogDoc(OfficialCatalog c, IReadOnlyDictionary<string, int>? usage = null, IEnumerable<string>? notes = null)
    {
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html lang=\"ja\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
        sb.Append("<title>AWS 公式情報の事前調査</title>").Append(Style).Append("</head><body><main>");
        sb.Append("<h1>AWS 公式情報の事前調査</h1>");
        sb.Append($"<p class=\"mute\">調査日 {H(c.CapturedAt)}・出典 {c.Sources.Count} ページ・事実 {c.AllFacts.Count()} 件・更新履歴 {c.Feeds.Count} 本。");
        sb.Append("各事実の「一節」は出典の本文にそのまま載っている英文で、アプリの「公式情報の確認」はこの一節が今も載っているかを確かめる。");
        sb.Append("本文は docs.aws.amazon.com なら公式の Markdown 版 (.html を .md に変えた URL)、aws.amazon.com の料金・SLA・ロケーションのページは HTML のタグを外した文字で比べる。料金は Price List API (pricing.us-east-1.amazonaws.com) の東京リージョンの CSV。</p>");
        if (notes is not null)
        {
            sb.Append("<h2>確かめきれなかったこと</h2><ul>");
            foreach (var n in notes) sb.Append($"<li>{H(n)}</li>");
            sb.Append("</ul>");
        }
        foreach (var g in c.Sources.GroupBy(s => s.Category).OrderBy(g => g.Key))
        {
            sb.Append($"<h2>{H(CategoryText.Name(g.Key))} ({g.Count()} ページ)</h2>");
            foreach (var s in g)
            {
                sb.Append($"<h3>{H(s.Title)} <span class=\"mute\">({H(s.Service)})</span></h3><p>{Link(s.Url)}</p>");
                sb.Append("<table><tr><th style=\"width:38%\">確かめたこと</th><th>出典の一節</th><th style=\"width:8%\">値</th>");
                if (usage is not null) sb.Append("<th style=\"width:7%\">使用</th>");
                sb.Append("</tr>");
                foreach (var f in s.Facts)
                {
                    sb.Append($"<tr><td>{H(f.Ja)}<br><code class=\"mute\">{H(f.Key)}</code></td><td><code>{H(f.Anchor)}</code></td><td>{H(f.Value)}</td>");
                    if (usage is not null) sb.Append($"<td>{(usage.TryGetValue(f.Key, out var n) ? n + " 箇所" : "")}</td>");
                    sb.Append("</tr>");
                }
                sb.Append("</table>");
            }
        }
        sb.Append("<h2>ドキュメントの更新履歴 (調査時点の新しい項目)</h2>");
        foreach (var f in c.Feeds)
        {
            sb.Append($"<h3>{H(f.Title)}</h3><p>{Link(f.Url)}</p><ul>");
            foreach (var e in f.Items.Take(8)) sb.Append($"<li>{H(e.Date)} {(e.Link.Length > 0 ? Link(e.Link, e.Title) : H(e.Title))}</li>");
            sb.Append("</ul>");
        }
        foreach (var pl in c.PriceLists)
        {
            sb.Append($"<h2>料金 (Price List API・{H(pl.Name)})</h2>");
            sb.Append($"<p>{Link(pl.Url)}・公開日 {H(pl.Publication)}</p><table><tr><th>項目</th><th>usageType</th><th>単価 (USD)</th></tr>");
            foreach (var p in pl.Items) sb.Append($"<tr><td>{H(p.Ja)}</td><td><code>{H(p.UsageType)}</code></td><td>{p.Price} / {H(p.Unit)}</td></tr>");
            sb.Append("</table>");
        }
        sb.Append("</main></body></html>");
        return sb.ToString();
    }
}
