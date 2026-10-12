using System.Diagnostics;
using System.Text;
using AwsQuest.App.Engine;
using AwsQuest.Core.Official;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Scenes;

/// <summary>
/// 公式情報の確認。事前調査のカタログにある全出典 (AWS 公式ドキュメントの Markdown 版など)・更新履歴の RSS・
/// What's New・Price List API を取り直し、基準と比べる。変化を確かめたら「反映」して、次の基準と台詞の値を更新する。
/// </summary>
public sealed class OfficialScene : Scene
{
    public static readonly string[] Views = ["出典", "更新履歴", "What's New", "料金"];

    private readonly Func<Scene> _back;
    private Task<VerifyReport>? _job;
    private CancellationTokenSource? _cts;
    private int _done;
    private int _total;
    private string _status;

    public int View { get; set; }
    public int Cursor { get; set; }
    private int _top;
    public bool ShowDiff { get; set; }
    private int _diffTop;

    /// <summary>自動撮影用: 例の結果を表示中。</summary>
    public bool Demo { get; private set; }

    public OfficialScene(Game game, Func<Scene> back) : base(game)
    {
        _back = back;
        _status = game.LastReport is null
            ? $"基準は事前調査 ({game.Facts.Catalog.CapturedAt}) の本文。Enter で、いまの公式サイトと比べます。"
            : $"{game.LastReport.FinishedAt:MM/dd HH:mm} の確認結果を表示中。Enter で取り直します。";
    }

    public bool Busy => _job is { IsCompleted: false };

    private VerifyReport? Report => Game.LastReport;

    public override void Update(double dt)
    {
        base.Update(dt);
        if (_job is { IsCompleted: true } j)
        {
            _job = null;
            if (j.IsCompletedSuccessfully)
            {
                Finish(j.Result);
                Game.Sfx.Play(j.Result.Count(SourceStatus.FactChanged) + j.Result.Count(SourceStatus.Failed) == 0 ? Sound.Correct : Sound.Wrong);
            }
            else
            {
                _status = j.IsCanceled ? "取りやめました。" : "確認に失敗しました: " + j.Exception?.GetBaseException().Message;
                Game.Sfx.Play(Sound.Wrong);
            }
        }
    }

    private void Finish(VerifyReport r)
    {
        Game.LastReport = r;
        Game.Facts.State.Record(r);
        Game.SaveOfficial();
        _status = $"{r.FinishedAt:HH:mm:ss} 確認: 変化なし {r.Count(SourceStatus.Same)}・本文に変化 {r.Count(SourceStatus.TextChanged)}・要確認 {r.Count(SourceStatus.FactChanged)}・失敗 {r.Count(SourceStatus.Failed)}・新着 {r.FreshFeedItems}";
        Cursor = 0;
        _top = 0;
    }

    private void Run()
    {
        if (Busy || Game.Headless) return;
        _status = "取得中… (Esc で取りやめ)";
        _done = 0;
        _total = Game.Facts.Catalog.Sources.Count + Game.Facts.Catalog.Feeds.Count + 1 + Game.Facts.Catalog.PriceLists.Count;
        Game.Sfx.Play(Sound.Confirm);
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var facts = Game.Facts;
        _job = Task.Run(async () =>
        {
            using var http = OfficialVerifier.CreateClient();
            var v = new OfficialVerifier(facts.Catalog, facts.State, OfficialVerifier.HttpFetch(http))
            {
                Progress = (d, t, _) => { _done = d; _total = t; },
            };
            return await v.RunAsync(ct: ct);
        }, ct);
    }

    /// <summary>自動撮影・テスト用。ネットワークを使わずに、基準の本文を一部書き換えたものを「取り直した本文」として比べる。</summary>
    public void LoadDemo()
    {
        Demo = true;
        var facts = Game.Facts;
        var v = new OfficialVerifier(facts.Catalog, facts.State, (_, _) => Task.FromResult(""));
        var r = new VerifyReport { StartedAt = DateTime.Now, FinishedAt = DateTime.Now };
        foreach (var s in facts.Catalog.Sources)
        {
            var text = facts.State.BaselineText(s.Id) ?? "";
            if (s.Id == "dx-quotas") text = text.Replace("is now four (4)", "is now eight (8)", StringComparison.Ordinal);
            if (s.Id == "cw-alarm-eval") text += "\n## (例) New section added\n";
            r.Sources.Add(v.Compare(s, text));
        }
        foreach (var f in facts.Catalog.Feeds)
        {
            var entries = f.Items.Select(i => new RssEntry(DateTime.Parse(i.Date), i.Title, i.Link, "", i.Link)).ToList();
            r.Feeds.Add(new FeedResult { Feed = f, Entries = entries, Fresh = f.Id == facts.Catalog.Feeds[0].Id ? [.. entries.Take(1)] : [] });
        }
        var wn = facts.Catalog.WhatsNew.Items.Select(i => new RssEntry(DateTime.Parse(i.Date), i.Title, i.Link, "", i.Link)).ToList();
        var matched = RssParser.Filter(wn, facts.Catalog.WhatsNew.Keywords);
        r.WhatsNew = new WhatsNewResult { Entries = wn, Matched = matched, Fresh = [.. matched.Take(2)] };
        foreach (var pl in facts.Catalog.PriceLists)
            r.Prices.Add(new PriceResult { List = pl, Publication = pl.Publication, Rows = [.. pl.Items.Select(i => new PriceCheck(i, i.Price, i.Price))] });
        Game.LastReport = r;
        Game.Facts.State.Record(r);
        _status = "(例) 基準の本文を書き換えて比べた結果です。実際の確認は Enter で。";
    }

    /*------------------------------------------------ 描画 */

    private List<SourceResult> SortedSources() =>
        Report is null ? [] : [.. Report.Sources.OrderBy(s => s.Status switch { SourceStatus.FactChanged => 0, SourceStatus.Failed => 1, SourceStatus.TextChanged => 2, _ => 3 }).ThenBy(s => s.Source.Category)];

    private int RowCount => View switch
    {
        0 => Report is null ? Game.Facts.Catalog.Sources.Count : Report.Sources.Count,
        1 => Report?.Feeds.Count ?? Game.Facts.Catalog.Feeds.Count,
        2 => Report?.WhatsNew?.Matched.Count ?? Game.Facts.Catalog.WhatsNew.Items.Count,
        _ => PriceRows().Count,
    };

    /// <summary>料金の一覧の行 (料金表の見出し行も 1 行に数える)。</summary>
    private List<(PriceListConfig List, PriceItem? Item)> PriceRows() =>
        [.. Game.Facts.Catalog.PriceLists.SelectMany(pl => new[] { (pl, (PriceItem?)null) }.Concat(pl.Items.Select(i => (pl, (PriceItem?)i))))];

    public override void Draw(PixelCanvas c)
    {
        c.Clear(Navy);
        var f = Game.Facts;
        Ui.Hud(c, "公式情報の確認" + (Demo ? " (例)" : ""), $"出典 {f.Catalog.Sources.Count}・事実 {f.Catalog.AllFacts.Count()}・更新履歴 {f.Catalog.Feeds.Count}", Orange);
        for (var i = 0; i < Views.Length; i++)
        {
            var x = 4 + i * 95;
            c.Fill(x, 16, 91, 13, i == View ? Orange : Black);
            c.Rect(x, 16, 91, 13, i == View ? Yellow : Slate);
            c.TextCenter(Views[i], x + 45, 17, i == View ? Black : Silver, FontSize.Small);
        }
        if (ShowDiff && View == 0) DrawDiff(c);
        else
        {
            switch (View)
            {
                case 0: DrawSources(c); break;
                case 1: DrawFeeds(c); break;
                case 2: DrawWhatsNew(c); break;
                default: DrawPrices(c); break;
            }
        }

        c.Window(2, 176, 380, 38, Navy, Busy ? Yellow : Sky);
        if (Busy)
        {
            c.Bar(8, 180, 368, 5, _total == 0 ? 0 : _done / (double)_total, Yellow);
            c.Text($"取得中 {_done} / {_total}  (Esc で取りやめ)", 8, 188, Yellow, FontSize.Small);
        }
        else
        {
            var st = PixelCanvas.Wrap(_status, 368, FontSize.Small);
            for (var i = 0; i < st.Count && i < 2; i++) c.Text(st[i], 8, 179 + i * 11, White, FontSize.Small);
        }
        c.Text(View switch
        {
            0 => ShowDiff ? "↑↓ スクロール  D/Esc 一覧へ" : "Enter 確認  ↑↓ 選ぶ  D 差分  A 反映  B 本文変化を一括反映  X 取消  O 開く  R 報告書",
            1 or 2 => "Enter 確認  ↑↓ 選ぶ  K 既読にする  O 開く  R 報告書  Tab 切替",
            _ => "Enter 確認  A 料金を反映  R 報告書  Tab 切替",
        }, 8, 202, Silver, FontSize.Small);
    }

    private void DrawSources(PixelCanvas c)
    {
        var f = Game.Facts;
        c.Window(2, 31, 196, 144, Black, Silver);
        const int rows = 12;
        if (Report is null)
        {
            for (var i = 0; i < rows && _top + i < f.Catalog.Sources.Count; i++)
            {
                var s = f.Catalog.Sources[_top + i];
                var y = 35 + i * 11;
                if (_top + i == Cursor) c.Fill(5, y - 1, 190, 11, Plum);
                c.Fill(8, y + 3, 4, 4, f.State.Checks.TryGetValue(s.Id, out var ck) ? StatusColor(ck.Status) : Slate);
                c.Text(PixelCanvas.Ellipsis(CategoryText.Name(s.Category) + " " + s.Title, 180, FontSize.Small), 15, y, White, FontSize.Small);
            }
            var sel = f.Catalog.Sources[Math.Clamp(Cursor, 0, f.Catalog.Sources.Count - 1)];
            DetailBox(c, sel, null);
            return;
        }
        var list = SortedSources();
        for (var i = 0; i < rows && _top + i < list.Count; i++)
        {
            var r = list[_top + i];
            var y = 35 + i * 11;
            if (_top + i == Cursor) c.Fill(5, y - 1, 190, 11, Plum);
            c.Fill(8, y + 3, 4, 4, StatusColor(r.Status));
            c.Text(PixelCanvas.Ellipsis(r.Source.Title, 180, FontSize.Small), 15, y, White, FontSize.Small);
        }
        var cur = list[Math.Clamp(Cursor, 0, list.Count - 1)];
        DetailBox(c, cur.Source, cur);
    }

    private void DetailBox(PixelCanvas c, OfficialSource s, SourceResult? r)
    {
        var f = Game.Facts;
        c.Window(200, 31, 182, 144, Black, r is null ? Silver : StatusColor(r.Status));
        var y = 34;
        foreach (var l in PixelCanvas.Wrap(s.Title, 172, FontSize.Small).Take(2))
        {
            c.Text(l, 205, y, Yellow, FontSize.Small);
            y += 11;
        }
        c.Text(PixelCanvas.Ellipsis(s.Service + " / " + CategoryText.Name(s.Category), 172, FontSize.Small), 205, y, Silver, FontSize.Small);
        y += 11;
        var acc = f.State.Accepted.GetValueOrDefault(s.Id);
        if (r is null)
        {
            c.Text($"事実 {s.Facts.Count} 件", 205, y, White, FontSize.Small);
            c.Text(acc is null ? "基準: 事前調査の本文" : $"基準: {acc.AcceptedAt:MM/dd} に反映した本文", 205, y + 11, Silver, FontSize.Small);
            foreach (var (fact, k) in s.Facts.Take(7).Select((x, k) => (x, k)))
                c.Text(PixelCanvas.Ellipsis("・" + fact.Ja, 172, FontSize.Small), 205, y + 24 + k * 11, StateColor(f.StateOf(fact.Key)), FontSize.Small);
            return;
        }
        c.Label(StatusText.Name(r.Status), 205, y, Black, StatusColor(r.Status));
        c.Text($"+{r.Added} / -{r.Removed} 行", 262, y, White, FontSize.Small);
        y += 13;
        if (r.Error is not null)
        {
            foreach (var l in PixelCanvas.Wrap(r.Error, 172, FontSize.Small).Take(3))
            {
                c.Text(l, 205, y, Red, FontSize.Small);
                y += 11;
            }
            return;
        }
        c.Text($"事実 {r.Facts.Count(x => x.Ok)} / {r.Facts.Count} 確認{(acc is null ? "" : "・反映済み")}", 205, y, White, FontSize.Small);
        y += 12;
        foreach (var fc in r.Facts.Where(x => !x.Ok).Take(2))
        {
            foreach (var l in PixelCanvas.Wrap("要確認: " + fc.Fact.Ja, 172, FontSize.Small).Take(2))
            {
                c.Text(l, 205, y, Orange, FontSize.Small);
                y += 10;
            }
            if (fc.ValueChanged) c.Text($"値 {fc.Known} → {fc.Extracted}", 205, y, Yellow, FontSize.Small);
            else if (fc.Nearest.Count > 0) c.Text(PixelCanvas.Ellipsis("近い行: " + fc.Nearest[0], 172, FontSize.Small), 205, y, Silver, FontSize.Small);
            y += 11;
        }
        if (r.Facts.All(x => x.Ok)) c.Text(r.Status == SourceStatus.Same ? "変化なし" : "一節は全部残っている (D で差分)", 205, y, Green, FontSize.Small);
    }

    private void DrawDiff(PixelCanvas c)
    {
        var list = SortedSources();
        if (list.Count == 0)
        {
            ShowDiff = false;
            return;
        }
        var r = list[Math.Clamp(Cursor, 0, list.Count - 1)];
        c.Window(2, 31, 380, 144, Black, StatusColor(r.Status));
        c.Text(PixelCanvas.Ellipsis($"差分: {r.Source.Title}  (+{r.Added} / -{r.Removed})", 368, FontSize.Small), 8, 34, Yellow, FontSize.Small);
        var hunks = LineDiff.Hunks(r.Diff());
        if (hunks.Count == 0)
        {
            c.Text("差分はありません。", 8, 50, Green, FontSize.Small);
            return;
        }
        var lines = new List<(string, int)>();
        foreach (var d in hunks)
        {
            if (d is null)
            {
                lines.Add(("  …", Slate));
                continue;
            }
            var (mark, col) = d.Kind switch { DiffKind.Added => ("+ ", Green), DiffKind.Removed => ("- ", Red), _ => ("  ", Silver) };
            foreach (var l in PixelCanvas.Wrap(mark + d.Text, 366, FontSize.Small).Take(3)) lines.Add((l, col));
        }
        _diffTop = Math.Clamp(_diffTop, 0, Math.Max(0, lines.Count - 11));
        for (var i = 0; i < 11 && _diffTop + i < lines.Count; i++) c.Text(lines[_diffTop + i].Item1, 8, 47 + i * 11, lines[_diffTop + i].Item2, FontSize.Small);
    }

    private void DrawFeeds(PixelCanvas c)
    {
        var f = Game.Facts;
        c.Window(2, 31, 196, 144, Black, Silver);
        var feeds = f.Catalog.Feeds;
        for (var i = 0; i < 12 && _top + i < feeds.Count; i++)
        {
            var fd = feeds[_top + i];
            var res = Report?.Feeds.FirstOrDefault(x => x.Feed.Id == fd.Id);
            var y = 35 + i * 11;
            if (_top + i == Cursor) c.Fill(5, y - 1, 190, 11, Plum);
            var fresh = res?.Fresh.Count ?? 0;
            c.Fill(8, y + 3, 4, 4, res?.Error is not null ? Red : fresh > 0 ? Orange : res is null ? Slate : Green);
            c.Text(PixelCanvas.Ellipsis(fd.Title, fresh > 0 ? 150 : 180, FontSize.Small), 15, y, White, FontSize.Small);
            if (fresh > 0) c.Text($"新 {fresh}", 168, y, Orange, FontSize.Small);
        }
        var sel = feeds[Math.Clamp(Cursor, 0, feeds.Count - 1)];
        var r = Report?.Feeds.FirstOrDefault(x => x.Feed.Id == sel.Id);
        c.Window(200, 31, 182, 144, Black, Silver);
        c.Text(PixelCanvas.Ellipsis(sel.Title, 172, FontSize.Small), 205, 34, Yellow, FontSize.Small);
        c.Text("既読: " + (f.State.FeedSeen.GetValueOrDefault(sel.Id) ?? sel.BaselineLatest), 205, 45, Silver, FontSize.Small);
        var items = r?.Entries.Select(e => (e.Date, e.Title, r.Fresh.Contains(e))).ToList()
            ?? sel.Items.Select(i => (i.Date, i.Title, false)).ToList();
        var y0 = 58;
        foreach (var (date, title, fresh) in items.Take(6))
        {
            c.Text((fresh ? "新 " : "") + date, 205, y0, fresh ? Orange : Green, FontSize.Small);
            foreach (var l in PixelCanvas.Wrap(title, 172, FontSize.Small).Take(1)) c.Text(l, 205, y0 + 10, White, FontSize.Small);
            y0 += 20;
        }
        if (r?.Error is not null) c.Text(PixelCanvas.Ellipsis(r.Error, 172, FontSize.Small), 205, 160, Red, FontSize.Small);
    }

    private void DrawWhatsNew(PixelCanvas c)
    {
        var f = Game.Facts;
        c.Window(2, 31, 380, 144, Black, Silver);
        var w = Report?.WhatsNew;
        var rows = w is null
            ? f.Catalog.WhatsNew.Items.Select(i => (i.Date, i.Title, "", false)).ToList()
            : w.Matched.Select(m => (m.Entry.Date, m.Entry.Title, m.Keyword, w.Fresh.Any(x => x.Entry == m.Entry))).ToList();
        c.Text(w is null ? $"控え (事前調査の時点で関係ありと判定した {rows.Count} 件)" : $"全 {w.Entries.Count} 件のうち関係あり {w.Matched.Count}・未読 {w.Fresh.Count}", 8, 34, Silver, FontSize.Small);
        for (var i = 0; i < 12 && _top + i < rows.Count; i++)
        {
            var (date, title, kw, fresh) = rows[_top + i];
            var y = 46 + i * 10;
            if (_top + i == Cursor) c.Fill(5, y - 1, 374, 10, Plum);
            c.Text((fresh ? "新 " : "   ") + date, 8, y, fresh ? Orange : Green, FontSize.Small);
            c.Text(PixelCanvas.Ellipsis(title, 296, FontSize.Small), 80, y, White, FontSize.Small);
        }
        if (w?.Error is not null) c.Text(PixelCanvas.Ellipsis("取得失敗: " + w.Error, 368, FontSize.Small), 8, 164, Red, FontSize.Small);
    }

    private void DrawPrices(PixelCanvas c)
    {
        var f = Game.Facts;
        c.Window(2, 31, 380, 144, Black, Yellow);
        c.Text("項目", 8, 34, Yellow, FontSize.Small);
        c.Text("いまの値", 262, 34, Yellow, FontSize.Small);
        c.Text("最新", 322, 34, Yellow, FontSize.Small);
        var rows = PriceRows();
        for (var k = 0; k < 11 && _top + k < rows.Count; k++)
        {
            var (pl, item) = rows[_top + k];
            var y = 46 + k * 11;
            if (_top + k == Cursor) c.Fill(5, y - 1, 374, 11, Plum);
            var res = Report?.Prices.FirstOrDefault(p => p.List.Name == pl.Name);
            if (item is null)
            {
                c.Text(PixelCanvas.Ellipsis(pl.Name + "  公開日 " + (res?.Publication ?? pl.Publication), 368, FontSize.Small), 8, y, Sky, FontSize.Small);
                continue;
            }
            var row = res?.Rows.FirstOrDefault(r => r.Item.Id == item.Id);
            c.Text(PixelCanvas.Ellipsis(item.Ja, 244, FontSize.Small), 14, y, White, FontSize.Small);
            c.Text(f.State.PriceOf(item).ToString("0.####"), 262, y, Green, FontSize.Small);
            if (row is not null)
                c.Text(row.NewPrice is null ? "なし" : row.NewPrice.Value.ToString("0.####"), 322, y, row.NewPrice is null ? Red : row.Changed ? Orange : Green, FontSize.Small);
        }
    }

    private static int StatusColor(SourceStatus s) => s switch
    {
        SourceStatus.Same => Green,
        SourceStatus.TextChanged => Sky,
        SourceStatus.FactChanged => Orange,
        _ => Red,
    };

    private static int StateColor(FactState s) => s switch
    {
        FactState.Verified => White,
        FactState.Updated => Yellow,
        _ => Orange,
    };

    /*------------------------------------------------ 操作 */

    private void Accept(SourceResult r)
    {
        if (r.NewText is null) return;
        Game.Facts.State.Accept(r);
        Game.SaveOfficial();
        _status = $"「{r.Source.Title}」の本文を新しい基準にしました。" + (r.Facts.Any(f => !f.Found) ? " 一節が見つからない事実は「要確認」のまま残ります。" : "");
        Game.Sfx.Play(Sound.Correct);
    }

    private string WriteReport()
    {
        var dir = Path.Combine(Path.GetTempPath(), "AwsAdminQuest");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"official-check-{DateTime.Now:yyyyMMdd-HHmmss}.html");
        File.WriteAllText(path, ReportWriter.Report(Report!, Game.Facts.Catalog), new UTF8Encoding(false));
        return path;
    }

    private static void Open(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch
        {
            /* 開けなくても続ける */
        }
    }

    public override void Key(Keys key)
    {
        if (key == Keys.Escape)
        {
            if (Busy)
            {
                _cts?.Cancel();
                return;
            }
            if (ShowDiff)
            {
                ShowDiff = false;
                return;
            }
            Game.Go(_back());
            return;
        }
        if (Busy) return;
        switch (key)
        {
            case Keys.Tab:
                View = (View + 1) % Views.Length;
                Cursor = 0;
                _top = 0;
                ShowDiff = false;
                Game.Sfx.Play(Sound.Select);
                return;
            case Keys.Enter:
            case Keys.Space:
                Run();
                return;
            case Keys.Up:
            case Keys.Down:
                if (ShowDiff) _diffTop = Math.Max(0, _diffTop + (key == Keys.Down ? 3 : -3));
                else Move(key == Keys.Down ? 1 : -1);
                return;
            case Keys.PageDown:
                Move(10);
                return;
            case Keys.PageUp:
                Move(-10);
                return;
            case Keys.D when View == 0 && Report is not null:
                ShowDiff = !ShowDiff;
                _diffTop = 0;
                return;
            case Keys.A when View == 0 && Report is not null:
                Accept(SortedSources()[Cursor]);
                return;
            case Keys.A when View == 3 && Report is not null:
                foreach (var p in Report.Prices) Game.Facts.State.AcceptPrices(p);
                Game.SaveOfficial();
                _status = "料金表の最新の単価を反映しました。";
                Game.Sfx.Play(Sound.Correct);
                return;
            case Keys.B when View == 0 && Report is not null:
                var n = 0;
                foreach (var r in Report.Sources.Where(r => r.Status == SourceStatus.TextChanged))
                {
                    Game.Facts.State.Accept(r);
                    n++;
                }
                Game.SaveOfficial();
                _status = $"一節が全部残っている「本文に変化」{n} 件を反映しました (要確認は 1 件ずつ A で)。";
                Game.Sfx.Play(Sound.Correct);
                return;
            case Keys.X when View == 0:
                var id = Report is null ? Game.Facts.Catalog.Sources[Cursor].Id : SortedSources()[Cursor].Source.Id;
                Game.Facts.State.Revert(id);
                Game.SaveOfficial();
                _status = "反映を取り消し、事前調査の本文を基準に戻しました。";
                Game.Sfx.Play(Sound.Select);
                return;
            case Keys.K when Report is not null:
                Game.Facts.State.MarkFeedsSeen(Report);
                Game.SaveOfficial();
                _status = "更新履歴と What's New を既読にしました。";
                Game.Sfx.Play(Sound.Select);
                return;
            case Keys.O when !Game.Headless:
                var url = View switch
                {
                    0 => Report is null ? Game.Facts.Catalog.Sources[Cursor].Url : SortedSources()[Cursor].Source.Url,
                    1 => Game.Facts.Catalog.Feeds[Cursor].Url,
                    2 => Report?.WhatsNew?.Matched.ElementAtOrDefault(Cursor).Entry?.Link ?? Game.Facts.Catalog.WhatsNew.Items.ElementAtOrDefault(Cursor)?.Link,
                    _ => Game.Facts.Catalog.PriceLists[0].Url,
                };
                if (url is { Length: > 0 }) Open(url);
                return;
            case Keys.R when Report is not null && !Game.Headless:
                var path = WriteReport();
                _status = "報告書を書き出しました: " + path;
                Open(path);
                return;
        }
    }

    private void Move(int d)
    {
        var count = RowCount;
        if (count == 0) return;
        Cursor = Math.Clamp(Cursor + d, 0, count - 1);
        var rows = View == 3 ? 11 : 12;
        if (Cursor < _top) _top = Cursor;
        if (Cursor >= _top + rows) _top = Cursor - rows + 1;
        Game.Sfx.Play(Sound.Select);
    }

    public override void Click(int x, int y, MouseButtons button)
    {
        if (button == MouseButtons.Right)
        {
            Key(Keys.Escape);
            return;
        }
        if (y is >= 16 and < 29)
        {
            var v = (x - 4) / 95;
            if (v is >= 0 and < 4)
            {
                View = v;
                Cursor = 0;
                _top = 0;
                ShowDiff = false;
            }
            return;
        }
        if (y is >= 34 and < 168 && (View == 2 || x < 198))
        {
            var row = View == 2 ? (y - 46) / 10 : (y - 35) / 11;
            if (row >= 0) Cursor = Math.Clamp(_top + row, 0, Math.Max(0, RowCount - 1));
            return;
        }
        if (y >= 176) Run();
    }

    public override void Leave() => _cts?.Cancel();
}
