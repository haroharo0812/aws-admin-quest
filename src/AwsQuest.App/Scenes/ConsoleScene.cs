using AwsQuest.App.Engine;
using AwsQuest.Core.Monitor;
using AwsQuest.Core.Net;
using AwsQuest.Core.Official;
using AwsQuest.Core.Plan;
using static AwsQuest.Core.Pixel.Palette;

namespace AwsQuest.App.Scenes;

/// <summary>
/// 管理コンソール。題材の基盤で試す 5 つの道具。
/// 経路 = 通信を 1 区間ずつたどる (設定を壊してみる・Client VPN 案を入れてみる)、
/// アラーム = CloudWatch の評価を公式の決まりどおりに再現、iPad 案 = 公式で確かめた比較、
/// 料金 = Price List API の単価で月額の目安、運用表 = 見張りどころ。
/// </summary>
public sealed class ConsoleScene : Scene
{
    public static readonly string[] Tabs = ["経路", "アラーム", "iPad 案", "料金", "運用表"];

    private static readonly (Faults Flag, string Name)[] FaultList =
    [
        (Faults.DxDown, "専用線断"), (Faults.NatDeleted, "NAT 削除"), (Faults.TgwDefaultRouteMissing, "TGW 既定経路なし"),
        (Faults.AppSgAlbRuleMissing, "SG: ALB 許可なし"), (Faults.DbNaclDeny, "DB の ACL 拒否"), (Faults.AllowedPrefixMissing, "許可プレフィックス漏れ"),
        (Faults.ClientVpnPlanned, "案: CVPN (サブネット)"), (Faults.ClientVpnTgw, "案: CVPN (TGW)"),
    ];

    private readonly Func<Scene> _back;
    public int Tab { get; set; }

    // 経路
    public int FlowIndex { get; set; }
    public Faults Faults { get; set; }
    private int _faultCursor;

    /// <summary>区間の一覧を末尾から何行さかのぼって見せるか (PageUp / PageDown)。</summary>
    private int _hopBack;

    // アラーム
    private readonly List<DataPoint> _points = AlarmEvaluator.ParsePoints("0 0 X - X - - 0 X X");
    private int _pointCursor;
    private int _alarmRow;
    private int _n = 3;
    private int _m = 2;
    private MissingData _treat = MissingData.Missing;

    // iPad 案・運用表
    public int OptionIndex { get; set; }
    private int _watchTop;

    // 料金
    public int Users { get; set; } = 30;

    public ConsoleScene(Game game, Func<Scene> back) : base(game) => _back = back;

    private NetworkModel Net => new(Faults);

    public override void Draw(PixelCanvas c)
    {
        c.Clear(Navy);
        Ui.Hud(c, "管理コンソール", "題材の基盤 (細部は想定)", Orange);
        for (var i = 0; i < Tabs.Length; i++)
        {
            var x = 4 + i * 76;
            c.Fill(x, 16, 72, 13, i == Tab ? Orange : Black);
            c.Rect(x, 16, 72, 13, i == Tab ? Yellow : Slate);
            c.TextCenter($"{i + 1} {Tabs[i]}", x + 36, 17, i == Tab ? Black : Silver, FontSize.Small);
        }
        switch (Tab)
        {
            case 0: DrawRoute(c); break;
            case 1: DrawAlarm(c); break;
            case 2: DrawRemote(c); break;
            case 3: DrawPrice(c); break;
            default: DrawWatch(c); break;
        }
    }

    /*------------------------------------------------ 経路 */

    private void DrawRoute(PixelCanvas c)
    {
        var net = Net;
        c.Window(2, 32, 150, 118, Black, Silver);
        for (var i = 0; i < Tracer.Flows.Count; i++)
        {
            var f = Tracer.Flows[i];
            var ok = Tracer.AsDesigned(net, f);
            var y = 36 + i * 14;
            if (i == FlowIndex) c.Fill(5, y - 1, 144, 13, Plum);
            c.Fill(8, y + 3, 5, 5, ok ? Green : Red);
            c.Text(PixelCanvas.Ellipsis(f.Name, 130, FontSize.Small), 16, y, i == FlowIndex ? Yellow : White, FontSize.Small);
        }

        var flow = Tracer.Flows[FlowIndex];
        var r = Tracer.Trace(net, flow);
        c.Window(154, 32, 228, 118, Black, r.Success == Tracer.Expected(net, flow) ? Green : Red);
        var lines = new List<(string, int)>();
        foreach (var h in r.Hops)
            foreach (var l in PixelCanvas.Wrap($"{h.Where}: {h.What}", 214, FontSize.Small))
                lines.Add((l, h.Ok ? White : Red));
        const int max = 8;
        _hopBack = Math.Clamp(_hopBack, 0, Math.Max(0, lines.Count - max));
        var first = Math.Max(0, lines.Count - max - _hopBack);
        for (var i = first; i < Math.Min(lines.Count, first + max); i++) c.Text(lines[i].Item1, 160, 36 + (i - first) * 11, lines[i].Item2, FontSize.Small);
        if (lines.Count > max) c.Text(_hopBack > 0 ? "▼" : "▲", 372, 36, Silver, FontSize.Small);
        var sum = PixelCanvas.Ellipsis(r.Summary, 214, FontSize.Small);
        c.Text(sum, 160, 126, r.Success == Tracer.Expected(net, flow) ? Green : Orange, FontSize.Small);
        c.Text(PixelCanvas.Ellipsis("見張り: " + flow.Watch, 214, FontSize.Small), 160, 137, Silver, FontSize.Small);

        c.Window(2, 152, 380, 50, Navy, Orange);
        c.Text("設定を壊す / 案を入れる (←→ 選ぶ・Space 切り替え)", 8, 155, Orange, FontSize.Small);
        for (var i = 0; i < FaultList.Length; i++)
        {
            var x = 8 + i % 4 * 93;
            var y = 167 + i / 4 * 15;
            var on = Faults.HasFlag(FaultList[i].Flag);
            c.Fill(x, y, 90, 13, on ? (i >= 6 ? Pink : Red) : Black);
            if (i == _faultCursor) c.Rect(x - 1, y - 1, 92, 15, Yellow);
            c.Text(PixelCanvas.Ellipsis(FaultList[i].Name, 86, FontSize.Small), x + 2, y + 1, on ? Black : Silver, FontSize.Small);
        }
        c.Text("↑↓ 通信を選ぶ  PageUp/Down 区間を読む  緑 = 設計どおり  赤 = 違う", 8, 204, Silver, FontSize.Small);
    }

    public void ToggleFault(Faults f)
    {
        Faults ^= f;
        if (f == Faults.ClientVpnPlanned && Faults.HasFlag(Faults.ClientVpnPlanned)) Faults &= ~Faults.ClientVpnTgw;
        if (f == Faults.ClientVpnTgw && Faults.HasFlag(Faults.ClientVpnTgw)) Faults &= ~Faults.ClientVpnPlanned;
    }

    /*------------------------------------------------ アラーム */

    private void DrawAlarm(PixelCanvas c)
    {
        var tl = AlarmEvaluator.Timeline(_points, _n, _m, _treat);
        c.Window(2, 32, 380, 120, Black, Pink);
        c.Text("データ点 (古い → 新しい)   0 = 正常  X = 超過  - = 欠け", 8, 35, Pink, FontSize.Small);
        for (var i = 0; i < _points.Count; i++)
        {
            var x = 10 + i * 37;
            var col = _points[i] switch { DataPoint.Bad => Red, DataPoint.Good => Green, _ => Slate };
            c.Fill(x, 50, 32, 22, col);
            if (_alarmRow == 0 && i == _pointCursor) c.Rect(x - 2, 48, 36, 26, Yellow);
            c.TextCenter(_points[i] switch { DataPoint.Bad => "X", DataPoint.Good => "0", _ => "-" }, x + 16, 54, White);
            var st = tl[i].State;
            c.Label(st switch { AlarmState.Alarm => "ALARM", AlarmState.Ok => "OK", _ => "INSUF" }, x, 78, Black,
                st switch { AlarmState.Alarm => Red, AlarmState.Ok => Green, _ => Lavender });
            if (!tl[i].Documented) c.Text("推定", x + 4, 90, Lavender, FontSize.Small);
        }
        var sel = tl[Math.Clamp(_pointCursor, 0, tl.Count - 1)];
        var lines = PixelCanvas.Wrap($"{_pointCursor + 1} 点目: " + sel.Reason, 366, FontSize.Small);
        for (var i = 0; i < lines.Count && i < 3; i++) c.Text(lines[i], 8, 104 + i * 11, Yellow, FontSize.Small);
        c.Text("評価範囲は N+2 点 (公式の例と同じ)。表に無い組み合わせは「推定」", 8, 138, Silver, FontSize.Small);

        c.Window(2, 154, 380, 48, Navy, Pink);
        (string Label, string Value)[] rows =
        [
            ("Evaluation Periods (N)", _n.ToString()), ("Datapoints to Alarm (M)", _m.ToString()), ("欠けの扱い", AlarmEvaluator.Name(_treat)),
        ];
        for (var i = 0; i < rows.Length; i++)
        {
            var x = 8 + i * 125;
            var on = _alarmRow == i + 1;
            c.Text(rows[i].Label, x, 158, on ? Yellow : Silver, FontSize.Small);
            c.Text("◀ " + rows[i].Value + " ▶", x, 172, on ? Yellow : White);
        }
        c.Text("↑↓ 行を選ぶ  ←→ 変える  Space 点を切り替え  T 公式の表の例", 8, 204, Silver, FontSize.Small);
    }

    private static readonly (string Points, int N, int M)[] OfficialExamples =
    [
        ("0 - X - X", 3, 3), ("0 - - - -", 3, 3), ("- - - - -", 3, 3), ("0 X X - X", 3, 3), ("- - X - -", 3, 3),
        ("0 - X - X", 3, 2), ("0 0 X 0 X", 3, 2), ("0 - X - -", 3, 2), ("- - - - 0", 3, 2), ("- - - X -", 3, 2),
    ];

    private int _example = -1;

    private void LoadExample()
    {
        _example = (_example + 1) % OfficialExamples.Length;
        var e = OfficialExamples[_example];
        _points.Clear();
        _points.AddRange(AlarmEvaluator.ParsePoints(e.Points));
        _n = e.N;
        _m = e.M;
        _pointCursor = _points.Count - 1;
    }

    /*------------------------------------------------ iPad 案 */

    private void DrawRemote(PixelCanvas c)
    {
        var opts = Plans.Remote;
        c.Window(2, 32, 176, 170, Black, Pink);
        for (var i = 0; i < opts.Count; i++)
        {
            var y = 36 + i * 13;
            if (i == OptionIndex) c.Fill(5, y - 1, 170, 12, Plum);
            var col = opts[i].Ipad switch { Verdict.Yes => Green, Verdict.Conditional => Yellow, Verdict.No => Red, _ => Slate };
            c.Label(Plans.Name(opts[i].Ipad), 8, y, Black, col);
            c.Text(PixelCanvas.Ellipsis(opts[i].Name, 112, FontSize.Small), 62, y, i == OptionIndex ? Yellow : White, FontSize.Small);
        }
        var o = opts[OptionIndex];
        c.Window(180, 32, 202, 170, Black, Silver);
        var y0 = 36;
        foreach (var l in PixelCanvas.Wrap(o.Name, 190, FontSize.Small).Take(2))
        {
            c.Text(l, 186, y0, Yellow, FontSize.Small);
            y0 += 11;
        }
        foreach (var l in PixelCanvas.Wrap(o.Why, 190, FontSize.Small).Take(6))
        {
            c.Text(l, 186, y0, White, FontSize.Small);
            y0 += 11;
        }
        if (o.Open.Length > 0)
        {
            c.Text("未確認・範囲外:", 186, y0 + 2, Lavender, FontSize.Small);
            y0 += 13;
            foreach (var l in o.Open.SelectMany(s => PixelCanvas.Wrap("・" + s, 190, FontSize.Small)).Take(3))
            {
                c.Text(l, 186, y0, Lavender, FontSize.Small);
                y0 += 11;
            }
        }
        var flagged = Game.Facts.Flags(o.Keys).Count();
        c.Text($"根拠 {o.Keys.Length} 件{(flagged > 0 ? $" (うち要確認 {flagged})" : " 公式確認済み")}", 186, 176, flagged > 0 ? Orange : Green, FontSize.Small);
        if (o.PriceKey is { } pk) c.Text($"単価 {Game.Facts.Value("price." + pk)} USD/時 (東京)", 186, 188, Silver, FontSize.Small);
        c.Text("↑↓ 案を選ぶ", 8, 204, Silver, FontSize.Small);
    }

    /*------------------------------------------------ 料金 */

    private decimal Price(string id) => Game.Facts.Catalog.Price(id) is { } p ? Game.Facts.State.PriceOf(p) : 0;

    private void DrawPrice(PixelCanvas c)
    {
        c.Window(2, 32, 380, 110, Black, Yellow);
        c.Text("Price List API の単価 (東京・USD)", 8, 35, Yellow, FontSize.Small);
        var items = Game.Facts.Catalog.AllPrices.ToList();
        var perCol = (items.Count + 1) / 2;
        for (var i = 0; i < items.Count; i++)
        {
            var x = 8 + i / perCol * 188;
            var y = 47 + i % perCol * 10;
            c.Text(PixelCanvas.Ellipsis(items[i].Ja, 140, FontSize.Small), x, y, White, FontSize.Small);
            var st = Game.Facts.StateOf("price." + items[i].Id);
            c.Text(Game.Facts.State.PriceOf(items[i]).ToString("0.###"), x + 146, y, st == FactState.Updated ? Orange : Green, FontSize.Small);
        }

        c.Window(2, 144, 380, 58, Navy, Yellow);
        const int hours = 744;
        var dx = Price("dx-10g") * hours;
        var dto = Price("dx-dto") * 1024;
        var cvpn = Price("cvpn-assoc") * hours + Price("cvpn-conn") * Users * 8 * 20;
        c.Text($"専用 10G を 1 か月 ({hours} 時間): {dx:N0} USD   1 TB を AWS→オンプレ: {dto:N0} USD", 8, 147, White, FontSize.Small);
        c.Text($"Client VPN: 関連付け 1 つ × {hours} 時間 + {Users} 人 × 8 時間 × 20 日", 8, 159, White, FontSize.Small);
        c.Text($"= {cvpn:N0} USD / 月 (目安・利用時間は想定)", 8, 171, Yellow);
        c.Text("TGW・データ処理・WorkSpaces などは含まない", 8, 188, Silver, FontSize.Small);
        c.Text("←→ 利用者の人数を変える   公開日: " + string.Join(" / ", Game.Facts.Catalog.PriceLists.Select(p => p.Publication.Length >= 10 ? p.Publication[..10] : p.Publication)), 8, 204, Silver, FontSize.Small);
    }

    /*------------------------------------------------ 運用表 */

    private void DrawWatch(PixelCanvas c)
    {
        c.Window(2, 32, 380, 170, Black, Green);
        c.Text("見るもの", 8, 35, Green, FontSize.Small);
        c.Text("合図 (公式)", 112, 35, Green, FontSize.Small);
        c.Text("最初の一手 (想定)", 252, 35, Lavender, FontSize.Small);
        var rows = Plans.Watch;
        const int per = 7;
        for (var i = 0; i < per && _watchTop + i < rows.Count; i++)
        {
            var w = rows[_watchTop + i];
            var y = 48 + i * 22;
            var flagged = Game.Facts.Flags(w.Keys).Any();
            c.Fill(6, y + 2, 4, 4, flagged ? Orange : Green);
            foreach (var (l, k) in PixelCanvas.Wrap(w.Target, 96, FontSize.Small).Take(2).Select((l, k) => (l, k))) c.Text(l, 14, y + k * 10, White, FontSize.Small);
            foreach (var (l, k) in PixelCanvas.Wrap(w.Signal, 136, FontSize.Small).Take(2).Select((l, k) => (l, k))) c.Text(l, 112, y + k * 10, Yellow, FontSize.Small);
            foreach (var (l, k) in PixelCanvas.Wrap(w.FirstStep, 126, FontSize.Small).Take(2).Select((l, k) => (l, k))) c.Text(l, 252, y + k * 10, Silver, FontSize.Small);
        }
        c.Text($"↑↓ スクロール ({_watchTop + 1}〜{Math.Min(rows.Count, _watchTop + per)} / {rows.Count})   緑 = 根拠が公式確認済み", 8, 204, Silver, FontSize.Small);
    }

    /*------------------------------------------------ 操作 */

    public override void Key(Keys key)
    {
        if (key is >= Keys.D1 and <= Keys.D5)
        {
            Tab = key - Keys.D1;
            Game.Sfx.Play(Sound.Select);
            return;
        }
        switch (key)
        {
            case Keys.Tab:
                Tab = (Tab + 1) % Tabs.Length;
                Game.Sfx.Play(Sound.Select);
                return;
            case Keys.Escape:
                Game.Go(_back());
                return;
        }
        switch (Tab)
        {
            case 0:
                if (key == Keys.Up) (FlowIndex, _hopBack) = ((FlowIndex + Tracer.Flows.Count - 1) % Tracer.Flows.Count, 0);
                else if (key == Keys.Down) (FlowIndex, _hopBack) = ((FlowIndex + 1) % Tracer.Flows.Count, 0);
                else if (key == Keys.PageUp) _hopBack += 4;
                else if (key == Keys.PageDown) _hopBack = Math.Max(0, _hopBack - 4);
                else if (key == Keys.Left) _faultCursor = (_faultCursor + FaultList.Length - 1) % FaultList.Length;
                else if (key == Keys.Right) _faultCursor = (_faultCursor + 1) % FaultList.Length;
                else if (key is Keys.Space or Keys.Enter) ToggleFault(FaultList[_faultCursor].Flag);
                else return;
                break;
            case 1:
                if (key == Keys.Up) _alarmRow = (_alarmRow + 3) % 4;
                else if (key == Keys.Down) _alarmRow = (_alarmRow + 1) % 4;
                else if (key is Keys.Left or Keys.Right) ChangeAlarm(key == Keys.Right ? 1 : -1);
                else if (key is Keys.Space or Keys.Enter && _alarmRow == 0)
                    _points[_pointCursor] = (DataPoint)(((int)_points[_pointCursor] + 1) % 3);
                else if (key == Keys.T) LoadExample();
                else return;
                break;
            case 2:
                if (key == Keys.Up) OptionIndex = (OptionIndex + Plans.Remote.Count - 1) % Plans.Remote.Count;
                else if (key == Keys.Down) OptionIndex = (OptionIndex + 1) % Plans.Remote.Count;
                else return;
                break;
            case 3:
                if (key == Keys.Left) Users = Math.Max(1, Users - (Users > 20 ? 10 : 1));
                else if (key == Keys.Right) Users = Math.Min(1000, Users + (Users >= 20 ? 10 : 1));
                else return;
                break;
            default:
                if (key == Keys.Up) _watchTop = Math.Max(0, _watchTop - 1);
                else if (key == Keys.Down) _watchTop = Math.Min(Math.Max(0, Plans.Watch.Count - 7), _watchTop + 1);
                else return;
                break;
        }
        Game.Sfx.Play(Sound.Select);
    }

    private void ChangeAlarm(int d)
    {
        switch (_alarmRow)
        {
            case 0:
                _pointCursor = Math.Clamp(_pointCursor + d, 0, _points.Count - 1);
                break;
            case 1:
                _n = Math.Clamp(_n + d, 1, 5);
                _m = Math.Min(_m, _n);
                break;
            case 2:
                _m = Math.Clamp(_m + d, 1, _n);
                break;
            default:
                _treat = (MissingData)(((int)_treat + d + 4) % 4);
                break;
        }
    }

    public override void Click(int x, int y, MouseButtons button)
    {
        if (button == MouseButtons.Right)
        {
            Game.Go(_back());
            return;
        }
        if (y is >= 16 and < 29)
        {
            var t = (x - 4) / 76;
            if (t is >= 0 and < 5) Tab = t;
            return;
        }
        if (Tab == 0 && x < 152 && y is >= 34 and < 150)
            FlowIndex = Math.Clamp((y - 35) / 14, 0, Tracer.Flows.Count - 1);
        else if (Tab == 0 && y is >= 165 and < 198)
        {
            var i = (x - 8) / 93 + (y - 167) / 15 * 4;
            if (i is >= 0 && i < FaultList.Length)
            {
                _faultCursor = i;
                ToggleFault(FaultList[i].Flag);
            }
        }
        else if (Tab == 1 && y is >= 48 and < 74)
        {
            _alarmRow = 0;
            _pointCursor = Math.Clamp((x - 10) / 37, 0, _points.Count - 1);
            _points[_pointCursor] = (DataPoint)(((int)_points[_pointCursor] + 1) % 3);
        }
        else if (Tab == 2 && x < 178 && y is >= 34 and < 200)
            OptionIndex = Math.Clamp((y - 35) / 13, 0, Plans.Remote.Count - 1);
        Game.Sfx.Play(Sound.Select);
    }
}
