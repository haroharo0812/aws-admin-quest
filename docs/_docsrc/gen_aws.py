import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(__file__))
from common import chap, flow_svg, img, items, sec, table, write

HERE = os.path.dirname(os.path.abspath(__file__))
P = r"C:\Users\HideoA\Desktop\Calude\aws-admin-quest"
SRC = os.path.join(P, "docs", "_docsrc")
stages = json.load(open(os.path.join(HERE, "aws_stages.json"), encoding="utf-8"))
cat = json.load(open(os.path.join(P, "src", "AwsQuest.Core", "Data", "official-catalog.json"), encoding="utf-8"))
unverified = json.load(open(os.path.join(P, "src", "AwsQuest.Core", "Data", "unverified.json"), encoding="utf-8"))

facts = {f["key"]: f for s in cat["sources"] for f in s["facts"]}
prices = {i["id"]: i for pl in cat["priceLists"] for i in pl["items"]}
NFACT = len(facts)
NSRC = len(cat["sources"])


def fill(t):
    def rep(m):
        k = m.group(1)
        if k == "catalog.date":
            return cat["capturedAt"]
        if k == "catalog.sources":
            return f"{NSRC:,}"
        if k == "catalog.facts":
            return f"{NFACT:,}"
        if k == "catalog.feeds":
            return str(len(cat["feeds"]))
        if k.startswith("price."):
            p = prices.get(k[6:])
            return ("%g" % p["price"]) if p else m.group(0)
        f = facts.get(k)
        return f.get("value") or "(未確認)" if f else m.group(0)
    return re.sub(r"\{([a-z0-9][A-Za-z0-9_.\-]*)\}", rep, t)


PHASE = {"Arrival": "着任", "Operate": "運用監視", "Build": "新規構築", "Plan": "検討事項"}
NB = sum(len(s["beats"]) for s in stages)
NQ = sum(len(s["quiz"]) for s in stages)
NT = sum(len(s["terms"]) for s in stages)
COVER = [["版数", "第 1.0 版"], ["発行日", "2026-10-25"], ["対象", "AWS 管理者クエスト 1.0.0 (AwsAdminQuest.exe)"],
         ["動作環境", "Windows 10/11・.NET 10 (net10.0-windows)"]]
HIST = [["第 1.0 版", "2026-10-25", "初版"]]
SYSTEM = "AWS 管理者クエスト ～運用監視と新規構築～"

# ------------------------------------------------------------------ 画面遷移図
NODES = {
    "title": (300, 10, 130, 44, "タイトル", "TitleScene"),
    "map": (40, 100, 130, 44, "マップ", "MapScene"),
    "stage": (40, 190, 130, 44, "ステージ", "StageScene"),
    "quiz": (40, 280, 130, 44, "クイズ", "QuizScene"),
    "result": (40, 370, 130, 44, "結果", "ResultScene"),
    "console": (260, 130, 150, 44, "管理コンソール", "ConsoleScene (C)"),
    "official": (260, 230, 150, 44, "公式情報の確認", "OfficialScene (U)"),
    "glossary": (500, 130, 150, 44, "用語ずかん", "GlossaryScene (G)"),
    "help": (500, 230, 150, 44, "操作説明", "F1 (重ね表示)", "#fff8e1"),
    "browser": (480, 330, 190, 44, "既定のブラウザー", "出典ページ・報告書 (O / R)", "#f4f6f8"),
}
EDGES = [("title", "map", "Enter"), ("title", "console", "C"), ("title", "official", "U"), ("title", "glossary", "メニュー"),
         ("map", "stage", "Enter"), ("stage", "quiz", "最後のコマの後"), ("quiz", "result", "全問正解後"), ("result", "map", "Enter"),
         ("map", "glossary", "G"), ("official", "browser", "O / R")]
TRANSITION = flow_svg(NODES, EDGES, w=700, h=430)


def stage_sections():
    out = []
    for s in stages:
        blocks = [
            {"p": f"地方: {PHASE[s['phase']]}　マップ上の名前: {s['map']}　目標: {s['goal']}"},
            {"p": f"{len(s['beats'])} コマとクイズ {len(s['quiz'])} 問、用語 {len(s['terms'])} 語。各コマの台詞の右下の札は、その台詞が拠りどころにしている公式情報の状態を表す。"},
        ]
        for i, b in enumerate(s["beats"]):
            name = f"s{s['no']:02d}_{i + 1:02d}_{b['scene']}.png"
            refs = f" (拠りどころ: {', '.join(b['refs'])})" if b["refs"] else ""
            blocks.append(img("img/" + name, f"STAGE {s['no']} コマ {i + 1}/{len(s['beats'])} 「{b['scene']}」",
                              f"{b['speaker']}: {fill(b['text'])}{refs}", "64%"))
        out.append(sec(f"STAGE {s['no']}  {s['title']}", blocks, brk=True))
    return out


def quiz_appendix():
    out = []
    for s in stages:
        rows = []
        for i, q in enumerate(s["quiz"]):
            ch = " / ".join(f"{'◎' if k == q['answer'] else '・'}{fill(c)}" for k, c in enumerate(q["choices"]))
            rows.append([str(i + 1), fill(q["q"]), ch, fill(q["exp"])])
        out.append(sec(f"STAGE {s['no']}  {s['title']}", [table(["No", "問題", "選択肢 (◎ が正解)", "解説"], rows, ["9mm", "48mm", "58mm", "65mm"])]))
    return out


def term_appendix():
    rows = []
    for s in stages:
        for t in s["terms"]:
            rows.append([str(s["no"]), t["word"], t["desc"]])
    return [sec("用語一覧", [{"p": f"全 {len(rows)} 語。ステージをクリアすると、そのステージの用語が用語ずかんで読めるようになる。"},
                             table(["STAGE", "用語", "説明"], rows, ["14mm", "40mm", "126mm"])])]


# ------------------------------------------------------------------ 管理コンソールの一覧
FLOWS = [
    ("web", "インターネット → ALB → アプリ", "443", "届く", "ALB の HealthyHostCount・HTTPCode_ELB_5XX_Count"),
    ("egress", "アプリ → インターネット (更新の取得)", "443", "届く", "NAT ゲートウェイの ErrorPortAllocation・PacketsDropCount"),
    ("onprem-app", "オンプレの PC → アプリ", "8080", "届く", "Direct Connect の ConnectionState・VIF の BGP 状態"),
    ("app-db", "アプリ → RDS", "5432", "届く", "RDS の DatabaseConnections・VPC フローログの REJECT"),
    ("onprem-db", "オンプレの PC → RDS (直接)", "5432", "届かない", "DB はアプリからだけ"),
    ("s3", "アプリ → S3 (ゲートウェイエンドポイント)", "443", "届く", "S3 は NAT を通らない"),
    ("internet-app", "インターネット → アプリ (直接)", "8080", "届かない", "非公開 VPC に入口は無い"),
    ("ipad", "iPad (社外) → アプリ", "8080", "届かない (案を入れると届く)", "いまは VPN が無いので届かない"),
]
FAULTS = [
    ("専用線断", "DxDown", "TGW のルートテーブルからオンプレ (10.0.0.0/16) への伝播経路が消える"),
    ("NAT 削除", "NatDeleted", "NAT ゲートウェイの ENI が無くなる (ルートは残りブラックホールになる)"),
    ("TGW 既定経路なし", "TgwDefaultRouteMissing", "TGW の 0.0.0.0/0 → 公開 VPC の静的経路が無くなる"),
    ("SG: ALB 許可なし", "AppSgAlbRuleMissing", "アプリの SG から ALB サブネット (8080) の許可が消える"),
    ("DB の ACL 拒否", "DbNaclDeny", "DB 用サブネット a の NACL に 5432 拒否 (番号 90) を足す"),
    ("許可プレフィックス漏れ", "AllowedPrefixMissing", "DX ゲートウェイの許可プレフィックスから非公開 VPC が漏れる"),
    ("案: CVPN (サブネット)", "ClientVpnPlanned", "Client VPN を非公開 VPC のアプリ用サブネットに関連付けた案 (送信元は ENI の IP)"),
    ("案: CVPN (TGW)", "ClientVpnTgw", "Client VPN を Transit Gateway に直接アタッチした案 (送信元 IP のまま・SG 参照不可)"),
]
REMOTE = [
    ("Client VPN + OpenVPN アプリ (証明書)", "条件付き"), ("Client VPN + OpenVPN アプリ (AD 認証)", "条件付き"),
    ("Client VPN + SAML (IdP の MFA)", "不可"), ("Client VPN + デバイスポスチャ", "不可"),
    ("Client VPN を Transit Gateway に直接アタッチ", "条件付き"), ("Verified Access (Web アプリをブラウザーで)", "条件付き"),
    ("Verified Access (非 HTTP: TCP・SSH・RDP)", "不可"), ("WorkSpaces Personal (DCV) + Web Access", "可"),
    ("WorkSpaces Personal (PCoIP) + iPad アプリ", "条件付き"), ("WorkSpaces Applications (旧 AppStream 2.0)", "可"),
    ("WorkSpaces Secure Browser", "条件付き"), ("Site-to-Site VPN", "対象外"),
]
WATCH = [
    ("Direct Connect の接続", "ConnectionState が 0 (down)", "AWS Health のメンテナンス予定と、Equinix 側の回線を確かめる"),
    ("トランジット VIF の BGP", "VirtualInterfaceBgpStatus が 0", "広告している経路数が上限を超えていないか確かめる"),
    ("受け取った経路の数", "VirtualInterfaceBgpPrefixesAccepted の急変", "BGP 経路の可視化で、受け入れた経路を見る"),
    ("専用線の光レベル", "ConnectionLightLevelTx の低下", "Equinix 側の配線・光モジュールを確かめる"),
    ("EC2 (アプリ)", "StatusCheckFailed_System", "AWS 側の問題。簡易自動復旧の結果を確かめる"),
    ("EC2 の予定", "AWS Health / メールで予定イベント", "メンテナンスウィンドウの前に止めて移す"),
    ("ALB のターゲット", "ヘルスチェックの失敗", "全部異常なら fail open になる点に注意して原因を見る"),
    ("RDS", "マルチ AZ のフェイルオーバー", "DNS の向き先が変わる。アプリの DNS キャッシュを確かめる"),
    ("拒否された通信", "VPC フローログの REJECT", "SG と ACL を Reachability Analyzer で確かめる"),
    ("脅威", "GuardDuty の検出", "検出結果を Security Hub CSPM で一覧して振り分ける"),
    ("設定の逸脱", "AWS Config ルールの違反", "変更した人を CloudTrail で確かめる"),
    ("費用", "AWS Budgets の予測超え", "Cost Anomaly Detection の根本原因で内訳を見る"),
    ("公式情報", "要確認・更新履歴の新着", "差分を読んで反映し、影響する設定・手順を見直す"),
]
KEYS_COMMON = [
    ["Enter / Space / Z / クリック", "すすむ・決定"], ["← / Backspace / 右クリック", "1 コマもどる (ステージ)・前の画面へ (各画面の右クリック)"],
    ["↑ ↓", "選ぶ (メニュー・クイズ・一覧)"], ["数字キー 1〜3", "クイズの選択肢を直接選ぶ"], ["A", "自動再生 ON/OFF (ステージ)・反映 (公式情報の確認)"],
    ["Esc", "マップ・タイトルへもどる。タイトルでは終了 (全画面中は全画面を解除)"],
    ["C / U / G", "管理コンソール / 公式情報の確認 / 用語ずかん (タイトル・マップから)"],
    ["M", "音 ON/OFF (保存される)"], ["+ / -", "文字の速さ (10〜120 文字/秒、10 ずつ・保存される)"],
    ["F11", "全画面の切り替え"], ["F12", "今の画面を 3 倍に拡大して「ピクチャ\\AwsAdminQuest」へ PNG 保存"], ["F1", "操作説明の表示・非表示"],
]


def func_doc():
    chapters = []
    chapters.append(chap("はじめに", [
        sec("本書の目的", [{"p": f"本書は「{SYSTEM}」(以下、本アプリ) の画面と機能を、実際の画面イメージとともに説明する。全画面・全ステージの全コマ・クイズ・用語・管理コンソールの道具・公式情報の確認の操作を網羅する。"}]),
        sec("システムの概要", [
            {"p": "AWS 管理者として、既存基盤の運用監視と新しいサービスの構築を、384×216 ドットのアニメーションとクイズで学ぶ Windows 用のゲーム風アプリケーションである。題材は次の前提をもつ架空の会社の AWS 基盤である。"},
            {"ul": ["本社と AWS は Equinix TY2 (東京) 経由の Direct Connect で接続",
                    "公開サブネットと非公開サブネットを VPC ごと分離 (公開 VPC / 非公開 VPC)",
                    "インターネット VPN は無く、iPad からの接続が検討事項に上がっている"]},
            items([
                ["ぼうけん", f"12 ステージ・{NB} コマのアニメーション付き解説と、各ステージ末のクイズ (計 {NQ} 問)"],
                ["管理コンソール", "題材の基盤で試す 5 つの道具 (経路・アラーム・iPad 案・料金・運用表)"],
                ["公式情報の確認", f"事前調査した出典 {NSRC} ページ・事実 {NFACT} 件を AWS 公式サイトから取り直して比べ、変化を確かめて反映する"],
                ["用語ずかん", f"クリアしたステージの用語 (全 {NT} 語) を読む"],
                ["コマンドライン", "公式サイトとの比較報告書 (--verify)・事前調査の一覧 (--research)・全画面の自動撮影 (--shots)"],
            ], "機能"),
            {"note": "台詞・クイズ・管理コンソールの事実は 2026-10-12 に AWS 公式サイト (docs.aws.amazon.com・aws.amazon.com・Price List API) で確かめたものである。アドレス・機器の置き方・ポート番号・運用表の「最初の一手」など補足に無い細部は一般的な形を当てはめた「想定」で、画面にも想定と表示する。"},
        ]),
        sec("動作環境", [table(["項目", "内容"], [
            ["OS", "Windows 10 / 11 (WinForms アプリ)"], ["ランタイム", ".NET 10 (net10.0-windows)。外部 NuGet パッケージなし"],
            ["画面", "384×216 のキャンバスを窓の大きさに合わせて整数倍で拡大 (初期は 3 倍 = 1152×648)"],
            ["通信", "公式情報の確認 (U キー・--verify) のときだけ AWS 公式サイトへ HTTPS で接続。それ以外は通信しない"],
            ["音", "矩形波の効果音をその場で WAV にして鳴らす (音声ファイルは同梱しない)"],
        ], ["35mm", "145mm"])]),
        sec("起動と終了", [
            {"ul": ["デスクトップの「AWS 管理者クエスト」ショートカット、または プロジェクト直下の 起動.cmd で起動する。起動.cmd は dist\\AwsAdminQuest.exe が無ければ dotnet publish で発行してから起動する。",
                    "インストーラーは無い。初回設定も不要で、進み具合は %APPDATA%\\AwsAdminQuest\\progress.json に自動で保存される。",
                    "終了はタイトルの「おわる」、タイトルで Esc、または窓を閉じる。閉じるときに進み具合を保存する。"]},
            img("img/w00_window.png", "起動直後の窓", "起動するとタイトル画面が窓いっぱいに表示される。窓の大きさを変えるとキャンバスは整数倍で拡大され、余白は黒帯になる。", "70%"),
        ]),
        sec("用語", [items([
            ["コマ", "ステージの 1 場面。上にアニメーション、下の会話窓に台詞を出す"],
            ["想定", "題材の会社の細部のうち、公開資料の一般的な形で埋めたところ"],
            ["事実・一節 (anchor)", "公式サイトで確かめた事実と、その出典の本文にそのまま載っている英文の一節"],
            ["基準", "比較の相手にする本文。最初は埋め込みの事前調査の本文、反映後は反映した本文"],
            ["反映", "取り直した本文を新しい基準にし、取り出せた新しい値を台詞・クイズ・コンソールに使うこと"],
            ["要確認", "使っている一節が見つからない、または値が変わった出典・事実"],
        ], "用語")]),
    ]))

    screens = [
        ["SC-01", "タイトル", "TitleScene", "起動時", "メニュー 5 項目、公式情報の状態、総得点"],
        ["SC-02", "マップ", "MapScene", "タイトル「ぼうけんを はじめる」", "12 ステージの選択・地方・クリア状況"],
        ["SC-03", "ステージ", "StageScene", "マップで Enter", "アニメーションと台詞 (全 92 コマ)"],
        ["SC-04", "クイズ", "QuizScene", "ステージの最後のコマの後", "3 択 × 3 問 (選び直し可)"],
        ["SC-05", "結果", "ResultScene", "クイズ全問の後", "得点・★・図鑑に追加された用語"],
        ["SC-06", "用語ずかん", "GlossaryScene", "タイトルのメニュー・マップで G", "クリアしたステージの用語"],
        ["SC-07", "管理コンソール", "ConsoleScene", "タイトル・マップで C", "経路・アラーム・iPad 案・料金・運用表の 5 タブ"],
        ["SC-08", "公式情報の確認", "OfficialScene", "タイトル・マップで U", "出典・更新履歴・What's New・料金の 4 表示"],
        ["SC-09", "操作説明", "Ui.Help (GameForm)", "どの画面でも F1", "キー操作の一覧を重ねて表示"],
    ]
    chapters.append(chap("画面構成", [
        sec("画面一覧", [table(["ID", "画面", "クラス", "入り方", "内容"], screens, ["14mm", "26mm", "32mm", "48mm", "60mm"])]),
        sec("画面遷移", [{"diagram": TRANSITION, "cap": "画面遷移", "desc": "タイトルからマップ→ステージ→クイズ→結果→マップと進む。管理コンソール・公式情報の確認・用語ずかんはタイトルとマップからキー 1 つで開け、Esc (または右クリック) で開いた元の画面へもどる。"},
                         {"p": "各画面から Esc でもどる先: ステージ・クイズ → マップ、結果 → マップ (Enter でも)、マップ → タイトル、管理コンソール・公式情報の確認・用語ずかん → 開いた元の画面、タイトル → 終了。"}]),
        sec("共通の操作", [table(["キー・操作", "動作"], KEYS_COMMON, ["50mm", "130mm"]),
                          {"p": "画面の切り替えは暗転 (ディザ) で行い、暗転中のキー入力は受け付けない。マウスのクリック位置は 384×216 の座標に換算して各画面に渡す。"},
                          img("img/w01_help.png", "操作説明 (F1)", "どの画面でも F1 で操作説明を重ねて表示する。表示中はゲームの時間が止まり、F1・Esc・Enter・クリックで閉じる。", "70%")]),
    ]))

    chapters.append(chap("タイトル画面", [
        sec("概要", [img("img/00_title.png", "タイトル画面", "背景に AWS の API 名・メトリクス名が流れる。中央のメニューで各機能へ進み、下に公式情報の状態と総得点が出る。"),
                     items([["ぼうけんを はじめる", "マップへ"], ["管理コンソール", "管理コンソールへ (C キーでも)"], ["公式情報の確認", "公式情報の確認へ (U キーでも)"],
                            ["用語ずかん", "用語ずかんへ"], ["おわる", "アプリを終了 (Esc でも)"],
                            ["公式情報の行", "未確認なら「事前調査 2026-10-12 の 842 件 (U で最新を確認)」、確認後は最終確認日時と要確認件数 (要確認があれば橙色)"],
                            ["下の行", "F1 操作説明・音の ON/OFF・総得点"]], "表示・メニュー"),
                     {"p": "↑↓ で選んで Enter / Space / Z、またはメニューをクリックする。"}])]))

    chapters.append(chap("マップ", [
        sec("概要", [img("img/01_map.png", "マップ", "12 のステージが道でつながり、着任 (港)・運用監視 (町)・新規構築 (工事現場)・検討事項 (丘) の 4 地方に分かれる。主人公が選んだステージへ歩き、下の窓にステージの情報が出る。"),
                     items([["ステージの丸", "番号入り。地方の色、クリア済みは黄色で下に ★ (0〜3)。未解放は鍵の印"],
                            ["上の帯", "総得点・クリア数 (n/12)・キーの案内 (G:図鑑 C:コンソール U:公式)"],
                            ["下の窓", "地方名・STAGE 番号と題・目標・最高点と ★ (クリア済み)・コマ数とクイズ数"],
                            ["解放の決まり", "STAGE 1 と、各章の最初の面 (新規構築の STAGE 8・検討事項の STAGE 11) は最初から選べる。それ以外は前のステージをクリアすると選べる"]], "表示"),
                     {"p": "←→ (↑↓) でステージを移り、Enter / Space / Z で出発する。未解放のステージでは「前のステージをクリアすると進めます」と表示され出発できない。G・C・U でそれぞれの画面へ、Esc でタイトルへもどる。クリックでもステージを選べる。"}])]))

    chapters.append(chap("ステージ画面", [
        sec("画面の見かた", [img("img/s04_05_s4_missing.png", "ステージ画面 (例: STAGE 4)", "上半分にアニメーション、下の会話窓に話し手と台詞が 1 文字ずつ出る。右上は STAGE 番号と題・進み具合のバー・コマ番号、絵の右下の札は台詞の拠りどころの状態。"),
                             items([["上の帯", "STAGE 番号と題 (地方の色)・進み具合のバー・「n/N」(自動再生中は AUTO)"],
                                    ["アニメーション", "コマごとの場面 (構成図に強調と流れる通信を重ねる絵が多い)。同じ場面が続くコマでは絵の時間を引き継ぐ"],
                                    ["出典の札", "台詞が拠りどころにする事実がすべて確認済みなら緑の「公式確認 2026-10-12」、要確認・値の更新があれば橙の「! 公式の記述に変化 (件数)」"],
                                    ["会話窓", "話し手 (先輩・部長・CloudWatch) と台詞。台詞中の {key} は公式情報の今の値に置き換えて表示する"]], "表示"),
                             table(["操作", "動作"], [["Enter / Space / Z / → / クリック", "台詞を最後まで出す → 次のコマへ。最後のコマの次はクイズ"],
                                                    ["← / Backspace / 右クリック", "1 コマもどる"], ["A", "自動再生 (台詞が出きってから約 2.6 秒で次へ)"],
                                                    ["Esc", "マップへもどる"]], ["60mm", "120mm"])])]))

    chapters.append(chap("ステージの全コマ", [sec("ステージ一覧", [table(["STAGE", "題", "地方", "目標", "コマ", "問"],
                                                                     [[str(s["no"]), s["title"], PHASE[s["phase"]], s["goal"], str(len(s["beats"])), str(len(s["quiz"]))] for s in stages],
                                                                     ["13mm", "45mm", "18mm", "84mm", "10mm", "10mm"]),
                                                               {"p": f"計 {NB} コマ・{NQ} 問・{NT} 語。以下、ステージごとに全コマの画面と台詞を載せる (台詞の {{key}} は 2026-10-12 時点の値に置き換えている)。"}])]
                         + stage_sections()))

    chapters.append(chap("クイズと結果", [
        sec("クイズ画面", [img("img/90_quiz.png", "クイズ画面 (STAGE 2 の 1 問目)", "問題と 3 つの選択肢が出る。選択肢の並びは問題ごとに入れ替わる。"),
                         img("img/91_quiz_correct.png", "正解したところ", "正解の選択肢が緑の枠になり、会話窓に先輩の解説が出る。まちがえた選択肢は赤の取り消し線になり、選び直せる。"),
                         items([["問題の窓", "問題文 (2 行まで)。{key} は今の値に置き換える"], ["選択肢", "番号 1〜3 と本文。カーソルは黄色の枠"],
                                ["会話窓", "未回答: 操作の案内、まちがえた: 「ざんねん… もう一度えらんでみよう。」、正解: 「せいかい!」と解説"]], "表示"),
                         {"p": "↑↓ で選んで Enter / Space / Z、または数字キー 1〜3・クリックで答える。正解後に Enter / → で次の問題へ。Esc でマップへもどる (結果は記録しない)。"}]),
        sec("結果画面", [img("img/92_result.png", "結果画面 (STAGE 4)", "得点・★・図鑑に追加された用語を表示する。Enter / Space / Z / Esc でマップへもどる。"),
                       table(["回答", "得点"], [["1 回目で正解", "150 点 (100 点 + 一発正解の上乗せ 50 点)"], ["2 回目で正解", "50 点"], ["3 回目で正解", "0 点"]], ["60mm", "120mm"]),
                       {"p": "★ の数は「一発正解の数 × 3 ÷ 問題数」(切り捨て、0〜3)。結果を記録するとステージはクリア済みになり、最高点と最多の一発正解数は高い方を残す。"}]),
    ]))

    chapters.append(chap("用語ずかん", [sec("概要", [img("img/93_glossary.png", "用語ずかん", "左に用語の一覧、右に選んだ用語の説明が出る。上の帯に読める語数 / 全語数が出る。"),
                                                  items([["用語の一覧", "全 68 語。クリアしていないステージの用語は伏せて表示する"], ["説明", "選んだ用語の説明とステージ番号"]], "表示"),
                                                  {"p": "↑↓ で 1 語、PageUp / PageDown で複数語ずつ移動する。Esc・Backspace・G で開いた元の画面へもどる。"}])]))

    cons = [
        sec("画面の見かた", [{"p": "上に 5 つのタブ (1 経路・2 アラーム・3 iPad 案・4 料金・5 運用表) が並ぶ。数字キー 1〜5・Tab・タブのクリックで切り替え、Esc または右クリックで開いた元の画面へもどる。右上には「題材の基盤 (細部は想定)」と表示する。"}]),
        sec("1 経路", [img("img/95_console_0_経路.png", "経路タブ (既定の設定)", "左に 8 本の通信、右に選んだ通信の区間ごとのたどり方と結果、下に「設定を壊す / 案を入れる」8 個のボタンが並ぶ。左の緑は設計どおり、赤は違う。"),
                     img("img/95_console_0b_専用線断.png", "専用線断を入れた例", "「オンプレの PC → アプリ」で専用線断を入れると、TGW のルートテーブルにオンプレへの経路が無くなり、どこで止まるかが赤で表示される。"),
                     img("img/95_console_0c_iPad_TGW案.png", "Client VPN (TGW 直接アタッチ) 案を入れた例", "「iPad (社外) → アプリ」に案を入れると、Client VPN アタッチメント経由で届くかを、戻り経路を含めてたどる。"),
                     table(["ID", "通信", "ポート", "設計上", "見張りどころ"], [list(f) for f in FLOWS], ["20mm", "52mm", "12mm", "30mm", "66mm"]),
                     table(["ボタン", "フラグ", "内容"], [list(f) for f in FAULTS], ["38mm", "44mm", "98mm"]),
                     {"p": "↑↓ で通信を選び、←→ でボタンを選んで Space / Enter で切り替える (クリックでも可)。2 つの Client VPN 案は同時には入らない。区間の一覧が長いときは PageUp / PageDown でさかのぼって読む。結果の窓の枠は、判定が設計どおりなら緑、違えば赤。"}]),
        sec("2 アラーム", [img("img/95_console_1_アラーム.png", "アラームタブ", "上にデータ点 10 個 (0 = 正常・X = 超過・- = 欠け) と、各時点のアラームの状態 (OK / ALARM / INSUF) が並ぶ。中央に選んだ点の判定理由、下に N・M・欠けたデータの扱いの設定。"),
                         items([["データ点", "古い→新しいの 10 点。Space / Enter またはクリックで 0 → X → - と切り替える"], ["状態", "各点の時点で評価した結果。公式の表に無く文章から決めきれない組み合わせは「推定」"],
                                ["N (評価期間)", "1〜5"], ["M (アラームにするデータ点)", "1〜N"], ["欠けたデータの扱い", "missing / ignore / breaching / notBreaching"],
                                ["T キー", "公式ドキュメントの表の例 10 行 (N=3・M=3 が 5 行、N=3・M=2 が 5 行) を順に読み込む"]], "項目"),
                         {"p": "↑↓ で行 (データ点・N・M・扱い) を選び、←→ で値を変える。評価範囲は N+2 点 (公式の例と同じ)。"}]),
        sec("3 iPad 案", [img("img/95_console_2_iPad案.png", "iPad 案タブ", "左に 12 案と判定 (可・条件付き・不可・対象外)、右に選んだ案の理由・未確認や範囲外の点・根拠の件数・単価が出る。"),
                         img("img/95_console_2b_iPad_WorkSpaces.png", "WorkSpaces Personal (DCV) + Web Access を選んだ例", "iPad の Safari・Chrome での Web Access 対応など、公式で確かめた理由だけで判定を説明する。確かめられなかった点は「未確認・範囲外」に分ける。"),
                         table(["No", "案", "iPad"], [[str(i + 1), a, b] for i, (a, b) in enumerate(REMOTE)], ["10mm", "130mm", "40mm"]),
                         {"p": "↑↓ またはクリックで案を選ぶ。根拠の事実に要確認があれば「(うち要確認 n)」と橙色で出る。"}]),
        sec("4 料金", [img("img/95_console_3_料金.png", "料金タブ", "上に Price List API の単価 15 行 (東京・USD)、下に月額の目安 (専用 10G の 1 か月・1 TB の転送・Client VPN) が出る。"),
                     {"p": "月額の目安は 1 か月 = 744 時間で計算する。専用 10G = 10G ポート単価 × 744、1 TB の転送 = データ転送アウト単価 × 1,024 GB、Client VPN = 関連付け単価 × 744 + 接続単価 × 人数 × 8 時間 × 20 日。←→ で人数 (1〜1,000、20 人を超えると 10 人ずつ) を変える。反映した単価は橙色、事前調査のままは緑で表示する。TGW・データ処理・WorkSpaces は含まない。"},
                     table(["ID", "内容", "単位", "単価 (USD)"], [[i["id"], i["ja"], i["unit"], "%g" % i["price"]] for i in prices.values()], ["32mm", "108mm", "16mm", "24mm"])]),
        sec("5 運用表", [img("img/95_console_4_運用表.png", "運用表タブ", "見るもの・合図 (公式)・最初の一手 (想定) の 3 列で、この基盤の見張りどころ 13 項目を表示する。根拠が公式確認済みの行は緑。"),
                       table(["見るもの", "合図 (公式)", "最初の一手 (想定)"], [list(w) for w in WATCH], ["40mm", "60mm", "80mm"]),
                       {"p": "↑↓ でスクロールする (7 行ずつ表示)。"}]),
    ]
    chapters.append(chap("管理コンソール", cons))

    off = [
        sec("画面の見かた", [img("img/96_official_0_before.png", "公式情報の確認 (確認前)", "左に出典 217 ページの一覧、右に選んだ出典の情報、下の窓に状態と操作の案内が出る。確認前は事前調査の本文が基準である。"),
                             {"p": "上に 4 つの表示 (出典・更新履歴・What's New・料金) があり、Tab またはクリックで切り替える。Enter / Space (または下の窓のクリック) で公式サイトを取り直して比べる (約 10 秒・同時 6 本)。取得中は「取得中… (Esc で取りやめ)」と出て、Esc で取りやめられる。"}]),
        sec("出典の表示", [img("img/96_official_1_result.png", "確認結果 (例: 要確認の出典を選んだところ)", "出典ごとに判定の色が付き、右に判定・増減した行数・確認できた事実の数・要確認の事実と「近い行」が出る。画面は自動撮影用の例 (基準を書き換えて比べた結果) である。"),
                         img("img/96_official_2_textchanged.png", "「本文に変化」の出典を選んだところ", "本文は変わったが、使っている一節はすべて残り値も同じ出典。B キーでまとめて反映できる。"),
                         img("img/96_official_3_diff.png", "差分の表示 (D キー)", "基準の本文と取り直した本文の行単位の差分を、変わった行の前後だけ表示する。↑↓ で 3 行ずつスクロールし、Esc または D で閉じる。"),
                         table(["判定", "意味", "することの例"], [["変化なし", "本文も一節も同じ", "なし"], ["本文に変化", "本文は変わったが、使っている一節はすべて残り値も同じ", "B で一括反映 (差分は D)"],
                                                              ["要確認", "一節が見つからない、または値が変わった", "差分と近い行を読み、A で反映"], ["取得失敗", "取得できなかった", "基準はそのまま"]], ["24mm", "90mm", "66mm"]),
                         table(["キー", "動作"], [["Enter / Space", "取り直して比べる"], ["↑↓ / PageUp / PageDown", "選ぶ (1 行 / 10 行)"], ["D", "差分の表示・非表示"],
                                                ["A", "選んだ出典を反映 (取り直した本文を次の基準にし、取り出せた値を台詞等に使う)"], ["B", "「本文に変化」の出典をすべて反映"],
                                                ["X", "選んだ出典の反映を取り消し、事前調査の本文に戻す"], ["K", "更新履歴と What's New を既読にする"],
                                                ["O", "選んだ行の公式ページを既定のブラウザーで開く"], ["R", "確認結果を HTML 報告書に書き出して開く"], ["Esc / 右クリック", "取得中なら取りやめ、差分表示中なら閉じる、それ以外はもどる"]], ["48mm", "132mm"])]),
        sec("更新履歴・What's New・料金の表示", [
            img("img/96_official_4_更新履歴.png", "更新履歴の表示", "各ドキュメントの Release notes (RSS) 17 本について、既読 (初回は事前調査時点) より新しい項目の有無を表示する。"),
            img("img/96_official_5_WhatsNew.png", "What's New の表示", "AWS の新着情報 (RSS) のうち、この基盤に関係する 47 語 (Direct Connect・Transit Gateway・CloudWatch・Client VPN・WorkSpaces など) を題名に含むものを表示する。"),
            img("img/96_official_6_料金.png", "料金の表示", "Price List API の CSV 2 本 (Direct Connect・VPC 関連、東京リージョン) の単価 15 行の新旧を表示する。A で最新の単価を反映する。"),
        ]),
        sec("反映の効果", [{"ul": ["反映した本文は %APPDATA%\\AwsAdminQuest\\official\\text\\<出典ID>.txt に保存され、次の比較の基準になる。",
                                   "Pattern で取り出せた新しい値は、台詞・クイズ・管理コンソールの {key} にすぐ使われる。",
                                   "要確認の事実を拠りどころにするコマには「! 公式の記述に変化」の札が出る。タイトルの公式情報の行にも要確認件数が出る。",
                                   "X で取り消すと事前調査の本文に戻る。"]}]),
        sec("HTML 報告書", [img("img/r01_verify_report.png", "確認結果の HTML 報告書 (2026-10-25 に実際に取り直した結果)", "件数のまとめ (変化なし・本文に変化・要確認・取得失敗・更新履歴の新着) と、出典ごとの結果 (分野・出典・状態・増減行数・確認できた事実) の表。", "88%"),
                          img("img/r02_verify_report_2.png", "HTML 報告書の続き", "要確認の出典の事実ごとの状態と近い行・差分、更新履歴・What's New の新着、料金の新旧が続く。リンクは新しいタブで開く。", "88%"),
                          {"p": "R キーでは %TEMP%\\AwsAdminQuest\\official-check-yyyyMMdd-HHmmss.html に書き出して既定のブラウザーで開く。上の 2 枚は、利用者の状態を変えないよう保存先を持たない状態で 2026-10-25 に公式サイトと比べた結果 (変化なし 194・本文に変化 19・要確認 4・取得失敗 0・新着 51) である。"}]),
    ]
    chapters.append(chap("公式情報の確認", off))

    chapters.append(chap("コマンドライン機能と出力物", [
        sec("コマンドライン引数", [table(["引数", "動作", "終了コード"], [
            ["(なし)", "ゲームの窓を開く", "0"],
            ["--verify <報告書.html>", "公式サイトと比べて HTML 報告書を書き出す。反映はしないが、確認の記録 (state.json の Checks・LastCheck) は保存する。タスク スケジューラーでの定期実行用", "要確認または取得失敗があれば 1、無ければ 0"],
            ["--research <調査メモ.html>", "事前調査の一覧 (出典・事実・一節・使用箇所の数・確かめきれなかったこと) を書き出す", "0"],
            ["--shots <フォルダ>", "窓を開かず通信もせずに全画面 (113 枚) を PNG (2 倍) で書き出す", "0"],
        ], ["44mm", "100mm", "36mm"])]),
        sec("出力物", [table(["出力", "場所", "内容"], [
            ["進み具合", "%APPDATA%\\AwsAdminQuest\\progress.json", "ステージごとのクリア・最高点・一発正解数、音、文字の速さ"],
            ["反映の記録", "%APPDATA%\\AwsAdminQuest\\official\\state.json と text\\", "確認の記録・反映した値と本文・既読日・反映した単価"],
            ["確認の報告書", "R キー: %TEMP%\\AwsAdminQuest\\ / --verify: 指定の場所", "HTML。差分・近い行・新着・料金の新旧"],
            ["事前調査の一覧", "--research の指定場所 (docs\\調査メモ.html)", "HTML。全出典・全事実・確かめきれなかったこと 32 件"],
            ["画面の保存", "F12: ピクチャ\\AwsAdminQuest\\awsquest_yyyyMMdd_HHmmss.png", "今の画面を 3 倍に拡大した PNG"],
        ], ["30mm", "70mm", "80mm"]),
            img("img/r03_research_doc.png", "事前調査の一覧 (--research の出力)", "調査日・出典数・事実数のまとめと、分野ごとの出典・事実 (日本語の説明・英文の一節・値・台詞やコンソールでの使用数) の表。", "88%")]),
    ]))

    chapters.append(chap("メッセージと対処", [sec("公式情報の確認のメッセージ", [table(["メッセージ", "意味・対処"], [
        ["基準は事前調査 (2026-10-12) の本文。Enter で、いまの公式サイトと比べます。", "まだ確認していない。Enter で確認する"],
        ["取得中… (Esc で取りやめ)", "取得中。Esc で取りやめられる"],
        ["hh:mm:ss 確認: 変化なし n・本文に変化 n・要確認 n・失敗 n・新着 n", "確認の完了。要確認・失敗があると失敗音が鳴る"],
        ["取りやめました。", "Esc で取りやめた。基準は変わらない"],
        ["確認に失敗しました: (理由)", "全体の取得に失敗した。通信環境を確かめて取り直す"],
        ["「(出典)」の本文を新しい基準にしました。 一節が見つからない事実は「要確認」のまま残ります。", "A で反映した。一節が無い事実は内容を人が確かめる"],
        ["一節が全部残っている「本文に変化」n 件を反映しました (要確認は 1 件ずつ A で)。", "B で一括反映した"],
        ["反映を取り消し、事前調査の本文を基準に戻しました。", "X で取り消した"],
        ["料金表の最新の単価を反映しました。", "料金の表示で A を押した"],
        ["更新履歴と What's New を既読にしました。", "K を押した。次回からそれより新しい項目だけが新着になる"],
        ["報告書を書き出しました: (パス)", "R で書き出した。既定のブラウザーで開く"],
        ["(例) 基準の本文を書き換えて比べた結果です。実際の確認は Enter で。", "自動撮影用の例の表示 (通常の利用では出ない)"],
    ], ["95mm", "85mm"])]),
        sec("その他", [items([["前のステージをクリアすると進めます", "マップで未解放のステージを選んだ"], ["ざんねん… もう一度えらんでみよう。", "クイズでまちがえた。残りの選択肢から選び直す"],
                              ["保存に失敗したとき", "進み具合・画面の保存ができなくても遊べるように例外は握りつぶす (画面の保存は失敗音で知らせる)"]], "表示")])]))

    chapters.append(chap("クイズ一覧", quiz_appendix(), appendix=True))
    chapters.append(chap("用語一覧", term_appendix(), appendix=True))
    return {"system": SYSTEM, "doc": "機能説明書", "subtitle": "Equinix 経由の Direct Connect・公開/非公開 VPC 分離の AWS 基盤で、運用監視と新規構築をドット絵とクイズで学ぶ",
            "out": "../機能説明書.pdf", "cover": COVER, "history": HIST, "chapters": chapters}


# ================================================================== システム仕様書
def spec_doc():
    ch = []
    ch.append(chap("システム概要", [
        sec("目的", [{"p": "AWS 管理者が担当する既存基盤の運用監視と、新しいサービスの構築の要点を、架空の会社の AWS 基盤を題材に、アニメーション・クイズ・試せる道具で学べるようにする。学習内容の事実は AWS 公式サイトで確かめたものに限り、アプリの中から公式サイトを取り直して変化を確かめ、反映できるようにする。"}]),
        sec("対象業務と利用者", [items([["対象業務", "AWS 基盤 (Direct Connect・Transit Gateway・VPC・CloudWatch・CloudTrail・Config・GuardDuty・Systems Manager・費用管理・IaC・iPad からの接続方式の検討) の運用監視と構築の学習"],
                                      ["利用者", "AWS 管理者 (またはその候補者)。1 台の Windows PC で 1 人が使う"],
                                      ["題材", "本社と AWS を Equinix TY2 の Direct Connect で接続、公開 VPC と非公開 VPC に分離、VPN なし (iPad 接続を検討中) の架空の会社"]], "項目")]),
        sec("範囲", [{"h3": "対象"}, {"ul": ["12 ステージ・92 コマ・クイズ 36 問・用語 68 語", "管理コンソール 5 タブ (経路のたどり・アラーム評価・iPad 案の比較・料金の目安・運用表)",
                                             "公式情報の確認 (出典 217 ページ・更新履歴 17 本・What's New・Price List 2 本) と反映・取消・報告書",
                                             "コマンドライン (--verify・--research・--shots)、事前調査の取り込みツール (tools/Capture)"]},
                     {"h3": "対象外"}, {"ul": ["実際の AWS アカウントへの接続・操作 (API 呼び出しや認証は一切しない)", "利用者の管理・ログイン・複数人での共有", "データベース (SQL Server 等) の利用",
                                              "台詞・クイズ本文の自動書き換え (取り直した値は {key} の差し込みにだけ使う)"]}]),
        sec("前提", [{"ul": ["事実は 2026-10-12 に確かめたもの (catalog の capturedAt)。題材の会社の細部は想定である。", "公式情報の確認には docs.aws.amazon.com・aws.amazon.com・pricing.us-east-1.amazonaws.com への HTTPS 接続が要る。",
                             "docs.aws.amazon.com は .html を .md に変えた URL で公式の Markdown 版を取得できる前提で作っている。"]}]),
    ]))

    arch = flow_svg({
        "user": (20, 20, 120, 44, "利用者", "キーボード・マウス"),
        "form": (190, 20, 170, 44, "GameForm", "WinForms 窓・約 60fps"),
        "scenes": (190, 100, 170, 50, "Scenes / Engine / Art", "8 画面・PixelCanvas・Sfx"),
        "core": (420, 100, 260, 50, "AwsQuest.Core", "Content・Official・Net・Monitor・Plan"),
        "res": (420, 190, 260, 50, "埋め込みリソース", "official-catalog.json・baseline 217・unverified"),
        "files": (190, 190, 170, 50, "%APPDATA%\\AwsAdminQuest", "progress.json・official\\"),
        "aws": (420, 280, 260, 50, "AWS 公式サイト", "docs .md・RSS・What's New・Price List CSV", "#f4f6f8"),
        "out": (190, 280, 170, 50, "出力", "HTML 報告書・PNG", "#f4f6f8"),
        "capture": (20, 190, 130, 50, "tools/Capture", "控えの作り直し", "#fff8e1"),
    }, [("user", "form", ""), ("form", "scenes", ""), ("scenes", "core", ""), ("core", "res", "読む"), ("scenes", "files", "保存"),
        ("core", "aws", "HTTPS GET"), ("scenes", "out", "書き出し"), ("capture", "res", "生成")], w=700, h=350)
    ch.append(chap("システム構成", [
        sec("構成図", [{"diagram": arch, "cap": "システム構成", "desc": "WinForms の窓 (GameForm) が画面 (Scenes) を回し、UI に依存しない AwsQuest.Core が台本・公式情報の比較・ネットワークの模型・アラーム評価を受け持つ。公式サイトへは確認のときだけ HTTPS で GET する。"}]),
        sec("技術スタック", [table(["区分", "内容"], [["言語・UI", "C# / Windows Forms (.NET 10、net10.0-windows)"], ["Core", ".NET 10 (net10.0) のクラスライブラリ"],
                                                   ["外部パッケージ", "なし (System.Text.Json・HttpClient・XDocument など標準のみ)"], ["描画", "384×216 の Bitmap に 16 色パレット (PICO-8 と同じ並び) で描き、整数倍で拡大。文字は ＭＳ ゴシックをアンチエイリアスなしで描く"],
                                                   ["音", "矩形波を WAV に組み立てて SoundPlayer で鳴らす (Blip・Select・Confirm・Correct・Wrong・Clear の 6 種)"],
                                                   ["版", "AwsQuest.App: Version 1.0.0、AssemblyName AwsAdminQuest、Product「AWS 管理者クエスト ～運用監視と新規構築～」"]], ["35mm", "145mm"])]),
        sec("動作環境", [{"p": "Windows 10 / 11、.NET 10 ランタイム (dist は framework-dependent 発行)。ビルドには .NET 10 SDK が要る。データベースは使わない。"}]),
        sec("ソリューション構成", [table(["プロジェクト", "種類", "役割"], [
            ["src/AwsQuest.Core", "クラスライブラリ (net10.0)", "台本・公式情報 (カタログ・取得と比較・行差分・RSS・Price List・反映の保存・報告書)・ネットワークの模型と経路のたどり・アラーム評価・iPad 案と運用表・ドット絵の定義。事前調査の結果を埋め込む"],
            ["src/AwsQuest.App", "WinExe (net10.0-windows)", "窓・画面・描画・音・自動撮影・コマンドライン"],
            ["tests/AwsQuest.Tests", "Exe (net10.0-windows)", "自前のテストランナー (55 件 + --live)、アイコン生成"],
            ["tools/Capture", "Exe (net10.0)", "事前調査の取り込み (全出典を取り直して控えとハッシュを作る)"],
        ], ["40mm", "38mm", "102mm"]), {"p": "ソリューションファイルは AwsQuest.slnx。そのほか docs/調査メモ.html (--research の出力)、docs/screenshots (--shots の出力 113 枚)、docs/提案資料 (iPad 接続方式の提案 pptx と生成スクリプト)、起動.cmd がある。"}]),
    ]))

    funcs = [
        ["F-01", "タイトル・メニュー", "各画面への入口、公式情報の状態と総得点の表示"],
        ["F-02", "ステージ選択", "12 ステージの解放判定・選択・出発"],
        ["F-03", "ステージ再生", "コマのアニメーションと台詞の 1 文字ずつの表示、{key} の差し込み、出典の札、自動再生"],
        ["F-04", "クイズ", "3 択 × 3 問、選択肢の並べ替え、選び直し、解説"],
        ["F-05", "採点と記録", "得点・★の計算、クリアと最高点の保存"],
        ["F-06", "用語ずかん", "クリア済みステージの用語の表示"],
        ["F-07", "経路のたどり", "8 本の通信を区間ごとにたどり、6 種の故障と 2 種の Client VPN 案を入れて結果を見る"],
        ["F-08", "アラーム評価", "CloudWatch アラームの評価を公式の決まりどおりに再現 (欠けたデータの扱い 4 種)"],
        ["F-09", "iPad 案の比較", "12 案の判定・理由・未確認点・根拠の状態・単価"],
        ["F-10", "料金の目安", "Price List の単価で専用線・転送・Client VPN の月額を計算"],
        ["F-11", "運用表", "見張りどころ 13 項目"],
        ["F-12", "公式情報の確認", "出典 217・RSS 17・What's New・Price List 2 本を取り直して基準と比べる"],
        ["F-13", "反映・取消・既読", "取り直した本文と値を新しい基準にする / 事前調査に戻す / 新着を既読にする"],
        ["F-14", "差分表示", "基準と取り直した本文の行差分 (前後 2 行)"],
        ["F-15", "報告書の書き出し", "確認結果の HTML (画面の R / --verify)"],
        ["F-16", "事前調査の一覧", "--research で出典・事実・一節・使用数の HTML"],
        ["F-17", "自動撮影", "--shots で全 113 画面を PNG"],
        ["F-18", "共通操作", "全画面・画面保存・音・文字の速さ・操作説明"],
        ["F-19", "事前調査の取り込み", "tools/Capture で控え (baseline) とハッシュ・料金を作り直す"],
    ]
    proc = [
        ("F-03 ステージ再生", "Stage と開始コマ", "台詞を TextSpeed (文字/秒) で出す。Facts.Fill で {key} を値に置換。Beat の Refs と台詞中の {key} を拠りどころとし、FactBook.Flags で Verified 以外があれば札を橙にする。同じ Scene 名が続くと ArtTime を引き継ぐ。自動再生は台詞が出きって 2.6 秒後に次へ", "画面描画。最後のコマの次は QuizScene", "—"),
        ("F-04 クイズ", "Stage の Quiz", "問題ごとに選択肢の並びを乱数で入れ替える (自動撮影では種を固定)。選んだ表示位置を元の添字に戻して正誤判定。誤答は除外して選び直し可。正解までの回数を記録", "全問後に ResultScene", "誤答済み・回答済みの選択は無視"),
        ("F-05 採点と記録", "各問の回数", "1 回目 150 点・2 回目 50 点・3 回目 0 点。★ = 一発正解数×3÷問題数。Record でクリアにし、最高点と一発正解数は大きい方を残す", "progress.json", "保存の失敗は無視して続行"),
        ("F-07 経路のたどり", "通信 (Flow)・故障フラグ", "NetworkModel(faults) を作り Tracer.Trace で区間ごとに判定 (処理仕様を参照)", "区間の一覧・結果・見張りどころ", "ループ防止に手数の上限あり"),
        ("F-08 アラーム評価", "データ点 10・N・M・扱い", "AlarmEvaluator.Timeline で各点の時点の状態を求める (評価範囲 N+2 点)", "状態の並びと理由・推定の印", "1≦M≦N 以外は例外 (画面側で範囲を制限)"),
        ("F-12 公式情報の確認", "カタログ・基準 (state)", "OfficialVerifier.RunAsync が同時 6 本で取得し、出典は Compare、RSS は既読日より新しい項目、What's New は 47 語で題名を絞り込み、Price List は usageType と説明の語で単価を照合", "VerifyReport・state の Checks 更新", "個々の取得失敗は「取得失敗」として続行。取りやめはキャンセル"),
        ("F-13 反映", "SourceResult", "取り直した本文を text\\<ID>.txt に保存し、ハッシュと値 (取り出せた値・変わらなかった値) と一節が見つからない事実を Accepted に記録。取消は Accepted・Checks・本文ファイルを消す", "state.json・text\\", "本文の無い結果 (取得失敗) は反映しない"),
        ("F-15 報告書", "VerifyReport", "ReportWriter.Report で HTML (件数・出典ごとの結果・差分・近い行・更新履歴・What's New・料金)。外部リンクは target=_blank", "HTML ファイル", "—"),
        ("F-19 取り込み", "カタログ", "全出典を取得・正規化して baseline\\<ID>.txt とハッシュを書き、一節の有無・Pattern の値を検査。RSS の最新 10 件、What's New の関係 30 件、料金を取り直してカタログを書き直す", "Data\\official-catalog.json・baseline\\", "見つからない一節・取れない値・料金の変化を問題一覧として出す"),
    ]
    ch.append(chap("機能仕様", [sec("機能一覧", [table(["ID", "機能", "概要"], funcs, ["14mm", "40mm", "126mm"])]),
                                sec("機能ごとの処理概要", [table(["機能", "入力", "処理", "出力", "例外"], [list(p) for p in proc], ["26mm", "26mm", "70mm", "30mm", "28mm"])])]))

    scr = [["SC-01", "TitleScene.cs", "タイトル・メニュー"], ["SC-02", "MapScene.cs", "ステージ選択 (Nodes 12 点の座標を持つ)"], ["SC-03", "StageScene.cs", "コマの再生"],
           ["SC-04", "QuizScene.cs", "クイズ"], ["SC-05", "ResultScene.cs", "結果"], ["SC-06", "GlossaryScene.cs", "用語ずかん"], ["SC-07", "ConsoleScene.cs", "管理コンソール 5 タブ"],
           ["SC-08", "OfficialScene.cs", "公式情報の確認 4 表示と差分"], ["SC-09", "Engine/Ui.cs (Help)・GameForm.cs", "操作説明の重ね表示・窓"]]
    ch.append(chap("画面仕様", [
        sec("画面一覧", [table(["ID", "クラス / ファイル", "役割"], scr, ["16mm", "70mm", "94mm"]),
                         {"p": "全画面は Scene の派生で、Update(dt)・Draw(PixelCanvas)・Key(Keys)・Click(x, y, button)・Leave() を持つ。Game.Go で画面を切り替え、通常は 0.25 秒の暗転を挟む (自動撮影では暗転なし)。"}]),
        sec("画面遷移", [{"diagram": TRANSITION, "cap": "画面遷移", "desc": "機能説明書と同じ遷移。管理コンソール・公式情報の確認・用語ずかんは「もどり先を作る関数」を受け取り、Esc でそこへもどる。"}]),
        sec("入力の検証規則", [table(["項目", "規則"], [["文字の速さ", "10〜120 文字/秒 (10 ずつ)"], ["アラームの N", "1〜5"], ["アラームの M", "1〜N (N を下げると M も下げる)"],
                                                    ["料金の人数", "1〜1,000 (20 人までは 1 ずつ、それを超えると 10 ずつ)"], ["クイズの数字キー", "1〜3 (表示中の選択肢の数まで)"],
                                                    ["ステージの選択", "未解放は出発不可"], ["公式情報の操作", "取得中は Esc 以外を受け付けない。A・B・D・K・R は確認結果があるときだけ"]], ["40mm", "140mm"])]),
    ]))

    data = [
        sec("データベース", [{"p": "本アプリはデータベース (SQL Server 等) を使わない。永続化はすべて JSON とテキストのファイルで行い、事前調査の結果は実行ファイル (AwsQuest.Core.dll) に埋め込む。"}]),
        sec("保存先", [table(["ファイル", "場所", "書く時", "内容"], [
            ["progress.json", "%APPDATA%\\AwsAdminQuest\\", "クイズの結果・音・文字の速さの変更時、終了時", "GameProgress"],
            ["state.json", "%APPDATA%\\AwsAdminQuest\\official\\", "確認・反映・取消・既読・料金の反映時", "OfficialState (一時ファイルに書いて置き換え)"],
            ["text\\<出典ID>.txt", "%APPDATA%\\AwsAdminQuest\\official\\", "反映時 (取消で削除)", "反映した本文 (正規化済み・UTF-8)"],
            ["official-check-*.html", "%TEMP%\\AwsAdminQuest\\", "R キー", "確認の報告書"],
            ["awsquest_*.png", "ピクチャ\\AwsAdminQuest\\", "F12", "画面の保存"],
        ], ["34mm", "50mm", "50mm", "46mm"])]),
        sec("progress.json (GameProgress)", [table(["項目", "型", "説明"], [
            ["Stages", "Dictionary<int, StageRecord>", "ステージ番号 → 記録"], ["Stages[n].Cleared", "bool", "クリア済み"], ["Stages[n].BestScore", "int", "最高点"],
            ["Stages[n].BestCorrect", "int", "最多の一発正解数"], ["Muted", "bool", "音を消す"], ["TextSpeed", "int", "文字/秒 (既定 40)"]], ["50mm", "50mm", "80mm"]),
            {"p": "読めない・壊れているときは空で始める (例外は握りつぶす)。"}]),
        sec("state.json (OfficialState)", [table(["項目", "型", "説明"], [
            ["Accepted", "Dictionary<string, AcceptedSource>", "出典ID → 反映の記録"], ["Accepted[].Hash", "string", "反映した本文の SHA-256"], ["Accepted[].AcceptedAt", "DateTime", "反映日時"],
            ["Accepted[].Values", "Dictionary<string,string>", "事実 key → 反映時の値"], ["Accepted[].Missing", "List<string>", "反映した本文に一節が無かった事実"],
            ["Checks", "Dictionary<string, CheckRecord>", "出典ID → 最後の確認の結果"], ["Checks[].Status", "SourceStatus", "Same / TextChanged / FactChanged / Failed"],
            ["Checks[].CheckedAt / Hash / Error", "DateTime / string / string?", "確認日時・本文のハッシュ・エラー"], ["Checks[].Missing / Changed", "List / Dictionary", "一節が無い事実 / 値が変わった事実と新しい値"],
            ["Checks[].Added / Removed / Accepted", "int / int / bool", "増減した行数・反映済みか"], ["LastCheck", "DateTime?", "最後の確認日時"],
            ["FeedSeen", "Dictionary<string,string>", "Release notes ID → 既読日 (yyyy-MM-dd)"], ["WhatsNewSeen", "string", "What's New の既読日"],
            ["Prices", "Dictionary<string,decimal>", "料金 ID → 反映した単価"], ["PricePublication", "Dictionary<string,string>", "料金表の名前 → 公開日"]], ["52mm", "56mm", "72mm"]),
            {"p": "JSON は camelCase・列挙は文字列で書く (OfficialCatalog.Json の設定)。"}]),
        sec("official-catalog.json (埋め込み)", [
            {"p": f"事前調査の結果。capturedAt = {cat['capturedAt']}、出典 {NSRC}、事実 {NFACT}、Release notes {len(cat['feeds'])}、What's New の語 {len(cat['whatsNew']['keywords'])}、料金表 {len(cat['priceLists'])} (単価 {len(prices)})。"},
            table(["要素", "項目", "説明"], [
                ["OfficialCatalog", "capturedAt, sources[], feeds[], whatsNew, priceLists[]", "全体"],
                ["OfficialSource", "id, service, category, title, url, hash, facts[]", "出典ページ。category は Overview/DirectConnect/Network/Monitoring/Security/Build/RemoteAccess/Cost。取得 URL は docs の .html を .md に置き換えたもの"],
                ["OfficialFact", "key, ja, anchor, value?, pattern?", "事実。anchor は本文にそのままある英文、pattern は値を取り出す正規表現 (グループ 1)"],
                ["OfficialFeed", "id, title, url, baselineLatest, items[]", "Release notes の RSS と事前調査時点の最新日・最新 10 件"],
                ["FeedItem", "date, title, link", "RSS の項目の控え"],
                ["WhatsNewConfig", "url, keywords[], items[]", "What's New の RSS・絞り込みの語・関係する項目の控え (30 件まで)"],
                ["PriceListConfig", "name, url, publication, items[]", "Price List API の CSV と公開日"],
                ["PriceItem", "id, usageType, match?, ja, unit, price", "追いかける単価。同じ usageType が複数あれば PriceDescription に match を含む行"],
            ], ["30mm", "62mm", "88mm"]),
            table(["分野", "出典数"], [[k, str(v)] for k, v in [("構築 (Build)", 51), ("iPad 接続 (RemoteAccess)", 48), ("ネットワーク (Network)", 35), ("監視 (Monitoring)", 32), ("専用線 (DirectConnect)", 29), ("費用 (Cost)", 14), ("セキュリティ (Security)", 8)]], ["90mm", "90mm"]),
        ]),
        sec("その他の埋め込みデータ", [items([["baseline/<出典ID>.txt (217 個)", "事前調査で取得した本文 (正規化済み)。差分の基準。.gitattributes で -text にして改行の変換を防ぐ"],
                                         ["unverified.json", f"確かめきれなかったこと {len(unverified)} 件 (文字列の配列)。調査メモに載せ、事実としては扱わない"]], "リソース")]),
        sec("台本のデータ (コード内)", [table(["型", "項目", "説明"], [
            ["Stage", "No, Title, MapName, Phase, Goal, Beats, Quiz, Terms", "ステージ。Phase は Arrival/Operate/Build/Plan"],
            ["Beat", "Scene, Speaker, Text, Refs?", "コマ。Scene は StageArt の場面名。Text の {key} は事実・料金 (price.<ID>)・catalog.* に置換"],
            ["QuizQuestion", "Question, Choices[], Answer, Explanation, Refs?", "クイズ。Answer は Choices の添字"],
            ["Term", "Word, Description, Stage", "用語"],
            ["RemoteOption", "Name, Ipad (Verdict), Why, Keys[], Open[], PriceKey?", "iPad 案 (Yes/Conditional/No/NotApplicable)"],
            ["WatchItem", "Target, Signal, FirstStep, Keys[], Assumed", "運用表の行"],
        ], ["28mm", "70mm", "82mm"])]),
        sec("ネットワークの模型 (コード内)", [table(["要素", "内容"], [
            ["アドレス", "本社 10.0.0.0/16・公開 VPC 10.10.0.0/16・非公開 VPC 10.20.0.0/16・Client VPN の利用者 10.250.0.0/22・S3 のプレフィックス 52.219.0.0/16 (いずれも想定)"],
            ["サブネット", "公開 a/c (10.10.0.0/24・10.10.1.0/24)、TGW 用 (公開) 10.10.100.0/28、アプリ用 a/c (10.20.1.0/24・10.20.2.0/24)、DB 用 a/c (10.20.11.0/24・10.20.12.0/24)、TGW 用 (非公開) 10.20.100.0/28"],
            ["ルートテーブル", "rtb-pub (local・0/0→IGW・非公開 VPC と本社→TGW)、rtb-pub-tgw (0/0→NAT)、rtb-app (0/0→TGW・S3→ゲートウェイエンドポイント)、rtb-db (本社→TGW)、rtb-priv-tgw、TGW のルートテーブル (各 VPC と DX の伝播・0/0→公開 VPC の静的)"],
            ["セキュリティグループ", "sg-alb (443 を全体から)、sg-app (8080 を ALB サブネットと本社から)、sg-db (5432 を sg-app から)、sg-nat、sg-cvpn"],
            ["機器 (ENI)", "ALB 10.10.0.20 (公開 54.250.10.20)、NAT 10.10.0.5、アプリ EC2 10.20.1.10、RDS 10.20.11.20、Client VPN 関連付け 10.20.1.200 (案のときだけ)"],
            ["DX の許可プレフィックス", "公開 VPC と非公開 VPC (故障「許可プレフィックス漏れ」で非公開 VPC が抜ける)"],
        ], ["34mm", "146mm"])]),
    ]
    ch.append(chap("データ仕様", data))

    ch.append(chap("外部インターフェース", [
        sec("外部サイト", [table(["相手", "取得するもの", "方式"], [
            ["docs.aws.amazon.com", "出典の本文 (.html を .md に置き換えた公式 Markdown 版)・Release notes の RSS", "HTTPS GET"],
            ["aws.amazon.com", "料金・SLA・ロケーションのページ (HTML はタグを外して本文化)・What's New の RSS (about-aws/whats-new/recent/feed/)", "HTTPS GET"],
            ["pricing.us-east-1.amazonaws.com", "Price List API の CSV (AWSDirectConnect と AmazonVPC の ap-northeast-1)", "HTTPS GET (認証不要)"],
        ], ["44mm", "106mm", "30mm"]),
            {"p": "HttpClient はリダイレクト追従・自動展開あり、タイムアウト 30 秒、User-Agent「AwsAdminQuest/1.0 (learning app; checks AWS official docs)」。2xx 以外は例外として「取得失敗」にする。同時取得は 6 本まで。認証情報は扱わない。"}]),
        sec("コマンドライン引数", [table(["引数", "処理", "終了コード"], [["--shots <フォルダ>", "Shots.Run (窓なし・通信なし・2 倍)", "0"],
                                                                 ["--verify <報告書.html>", "保存済みの状態を基準に確認し Record・保存して報告書を書く (反映しない)", "要確認+失敗 > 0 なら 1"],
                                                                 ["--research <調査メモ.html>", "Usage.ResearchDoc の HTML", "0"]], ["44mm", "100mm", "36mm"]),
                                    {"p": "tests: dotnet run -- [--filter 名前] [--live] [--make-icon パス]。tools/Capture: dotnet run --project tools/Capture -- <プロジェクトの場所> [--fresh]。"}]),
    ]))

    ch.append(chap("処理仕様", [
        sec("経路のたどり (Tracer)", [{"ul": [
            "出発点 (インターネット・オンプレ・iPad・ENI) から宛先まで、サブネットのルートテーブルを最長一致で引き、local・IGW・NAT・TGW・S3 ゲートウェイエンドポイント・Client VPN を順にたどる。",
            "受信側でセキュリティグループを判定 (CIDR またはグループ参照)。ネットワーク ACL は行きの受信側だけを番号順に見る (既定は全許可、故障で拒否を足す)。",
            "インターネットからは公開 IP (ALB) だけに入れ、私設アドレスへは届かない。オンプレからは DX が上がっていて許可プレフィックスに含まれる宛先だけ。",
            "届いたら戻りの経路を経路だけで (フィルターはステートフルなので見ない) たどり、通信を始めた所に届いたときだけ成功とする (NAT 経由で外へ出るのは失敗)。",
            "判定: 届くべき (ShouldReach、iPad は案を入れたときだけ) と結果が一致すれば「設計どおり」。",
        ]}]),
        sec("アラーム評価 (AlarmEvaluator)", [{"ul": [
            "直近 N 点に欠けが無ければ、その N 点の超過数で判定 (超過 ≧ M で ALARM、未満で OK)。",
            "欠けがあっても評価範囲の実データが N 点以上あれば、新しい実データ N 点で判定 (扱いの設定は使わない)。",
            "実データが N 点に足りなければ、足りない分を扱いの設定で埋める。breaching は超過、notBreaching は正常で埋める。",
            "missing / ignore: 全部欠けなら missing は INSUFFICIENT_DATA、ignore は今の状態を保つ。実データの超過 ≧ M なら ALARM、正常点があれば OK。実データが全部超過で M に届かないとき、missing は一番古い超過点が M 点ぶん以上前なら ALARM、そうでなければ今の状態を保つ (Documented = false、画面に「推定」)。",
            "Timeline は評価範囲を N+2 点とし、範囲外は欠けとして 1 点ずつ流す。初期状態は INSUFFICIENT_DATA。",
        ]}]),
        sec("公式情報の比較 (OfficialVerifier.Compare)", [{"ul": [
            "正規化: 改行を LF、行末の空白を削除、連続する空行を 1 つに。HTML は script・style・head・noscript・svg を捨て、ブロック要素で改行し、タグを外して実体参照を戻す。",
            "ハッシュ: 正規化した本文の SHA-256 (小文字 16 進)。",
            "一節の照合: 本文と一節の両方から * ` \\ を除き、空白を 1 つにつめた形で部分一致を調べる。",
            "値の取り出し: 同じ形にした本文に Pattern を当て、グループ 1 を値とする (タイムアウト 2 秒)。",
            "近い行: 一節の 3 文字以上の英数語を半分以上含む行を、含む割合の高い順に 3 行 (300 文字で切る)。",
            "判定: ハッシュが基準と同じで全事実が OK → 変化なし。全事実が OK → 本文に変化。それ以外 → 要確認。取得できなければ取得失敗。事実が OK = 一節があり、取り出した値が基準の値 (反映値 → カタログの値) と同じ。",
            "行差分: 先頭と末尾の一致を除いてから最長共通部分列。残りの大きさの積が 2,500 万を超えるときは、まとめて削除・追加とする。表示は変わった行の前後 2 行。",
        ]}]),
        sec("事実の状態 (FactBook)", [{"ul": [
            "値: 反映した値 (Accepted.Values) があればそれ、無ければカタログの値。料金は反映した単価、無ければカタログの単価。catalog.date などはカタログそのものの値。",
            "状態: 最後の確認が反映より新しく未反映なら、その確認で一節が無い → NeedsReview、値が変わった → Updated。反映済みなら、反映時に一節が無い → NeedsReview、値がカタログと違う → Updated。それ以外 Verified。",
            "札: 台詞の拠りどころのうち Verified でないものがあれば「! 公式の記述に変化 (件数)」。",
        ]}]),
        sec("RSS と料金", [{"ul": [
            "RSS 2.0 の item を読み、pubDate で新しい順に並べる。既読日 (無ければ事前調査の最新日) の翌日以降を新着とする。",
            "What's New は 47 語のいずれかを題名に含む項目だけ (要約は見ない)。既読日が無ければ事前調査日より新しいものを新着とする。",
            "Price List の CSV は見出し行 (SKU で始まる行、先頭 12 行以内) を探し、usageType・PriceDescription・Unit・PricePerUnit・EffectiveDate・StartingRange を読む。引用符とカンマ・\"\" に対応。同じ usageType は match の語で絞り、段階料金は StartingRange が 0 の段を選ぶ。",
        ]}]),
        sec("採点と解放", [{"ul": ["得点 = Σ (1 回目 150・2 回目 50・それ以降 0)。★ = 一発正解数 × 3 ÷ 問題数 (切り捨て)。",
                                   "解放: STAGE 1 と各章の最初の面 (StageCatalog の静的コンストラクターで Build と Plan の最小番号 = 8・11 を ChapterStarts に追加) は常に可、それ以外は前のステージがクリア済みなら可。"]}]),
    ]))

    ch.append(chap("非機能要件", [sec("性能", [{"p": "約 60 fps (タイマー 15 ms) で更新・描画する。1 フレームの経過時間は 0.1 秒で頭打ちにする。公式情報の確認は同時 6 本で約 10 秒 (README の記載)。2026-10-25 の実測では 217 ページ + RSS + Price List を取得して数十秒以内に終わった。"}]),
                                  sec("セキュリティ", [{"ul": ["AWS アカウントへの接続・認証情報の保存は一切ない。外部への送信は公開ページの GET だけで、利用者のデータは送らない。",
                                                               "取得した本文はテキストとして比較・表示するだけで実行しない。正規表現の照合にはタイムアウト (2 秒) を設ける。",
                                                               "報告書の HTML は値をエスケープして書き、外部リンクは target=\"_blank\" rel=\"noopener\"。",
                                                               "保存先は利用者の %APPDATA%・%TEMP%・ピクチャ配下だけ。"]}]),
                                  sec("エラー処理とログ", [{"ul": ["進み具合・状態の読み込みに失敗したら空で始める。保存の失敗は無視して遊び続けられるようにする。",
                                                                   "公式情報の取得は出典ごとに例外を捕まえて「取得失敗」とし、他の出典の確認は続ける。全体の失敗は画面に理由を出す。",
                                                                   "ログファイルは書かない (--verify の結果は報告書と終了コードで知らせる)。"]}]),
                                  sec("可用性・保守性", [{"p": "単体の PC で完結し、通信できなくても公式情報の確認以外はすべて使える。事実を足すときは official-catalog.json に一節付きで追加し、tools/Capture で控えを作り直し、テストが全一節の存在を検査する。"}])]))

    ch.append(chap("設定", [sec("設定ファイル", [{"p": "利用者が編集する設定ファイルは無い。利用者が変えられる設定は音 (M) と文字の速さ (+/-) だけで、progress.json に保存される。接続文字列・秘密情報は無い。"}]),
                            sec("主な定数", [table(["項目", "値", "場所"], [
                                ["キャンバス", "384×216・16 色", "PixelCanvas / Palette"], ["初期の窓の大きさ", "1152×648 (3 倍)", "GameForm"], ["文字の速さの既定", "40 文字/秒", "GameProgress"],
                                ["得点", "正解 100・一発正解の上乗せ 50", "GameProgress"], ["自動再生の待ち", "2.6 秒", "StageScene"], ["同時取得", "6 本", "OfficialVerifier.Parallel"],
                                ["HTTP タイムアウト", "30 秒", "OfficialVerifier.CreateClient"], ["料金の 1 か月", "744 時間", "ConsoleScene"], ["Client VPN の想定利用", "人数 × 8 時間 × 20 日 (人数の既定 30)", "ConsoleScene"],
                                ["画面保存の倍率", "F12: 3 倍 / --shots: 2 倍", "GameForm / Shots"]], ["44mm", "70mm", "66mm"])])]))

    ch.append(chap("ビルド・配置・運用", [sec("ビルドと配置", [{"code": "dotnet build AwsQuest.slnx\ndotnet publish src\\AwsQuest.App -c Release -o dist      (起動.cmd は dist が無いときこれを実行してから起動)\ndotnet run --project tests\\AwsQuest.Tests               (テスト)\ndotnet run --project tools\\Capture -- . --fresh        (事前調査の控えを作り直す)"},
                                                          {"p": "インストーラーは無い。dist フォルダー (AwsAdminQuest.exe・AwsQuest.Core.dll ほか) を置き、デスクトップにショートカットを作って使う。"}]),
                                     sec("運用", [{"ul": ["公式情報の定期確認: タスク スケジューラーで「AwsAdminQuest.exe --verify 報告書.html」を回し、終了コード 1 なら報告書を読んでアプリの U 画面で反映する。",
                                                          "バックアップ: %APPDATA%\\AwsAdminQuest フォルダーを丸ごと複写する (進み具合と反映の記録)。消すと最初から・事前調査の基準に戻る。",
                                                          "事前調査そのものの更新: 開発者が tools/Capture で取り直し、テストを通してから発行し直す。"]}])]))

    tests = [["AlarmTests", "5", "公式の表 10 行 × 扱い 4 種の再現など"], ["NetTests", "7", "既定は全部設計どおり・壊すと止まる場所・Client VPN 2 案・戻り経路"],
             ["OfficialTextTests", "8", "本文の正規化・一節の照合・値の取り出し・行差分・RSS・Price List の読み取り"], ["VerifierTests", "4", "比較の判定 4 種と反映・取消・保存"],
             ["CatalogTests", "7", "埋め込みの 217 ページの控えのハッシュと 842 件全部の一節"], ["ContentTests", "7", "台本・クイズ・比較表の拠りどころがすべてカタログにあること"],
             ["ArtTests", "2", "全 92 コマを 6 つの時刻で描けること"], ["TextFitTests", "2", "台詞が会話窓にはみ出さないこと"], ["SceneTests", "11", "画面の遷移と操作・報告書のリンクが新しいタブ"],
             ["ShotTests", "1", "自動撮影"], ["LiveTests", "1", "--live 指定時だけ実際に公式サイトから取り直して比べる"]]
    ch.append(chap("テスト", [sec("テストの構成", [{"p": "外部パッケージを使わない自前のテストランナー (TestAttribute を付けた静的メソッドをリフレクションで集めて実行)。2026-10-25 に実行し 55 件中 55 件成功 (17.6 秒)。"},
                                                 table(["クラス", "件数", "内容"], tests, ["40mm", "16mm", "124mm"]),
                                                 {"code": "dotnet run --project tests\\AwsQuest.Tests                  全件 (通信しない)\ndotnet run --project tests\\AwsQuest.Tests -- --filter Alarm  名前で絞り込み\ndotnet run --project tests\\AwsQuest.Tests -- --live          公式サイトへ実際に取りに行くテストも行う"}])]))

    ch.append(chap("制約事項・既知の課題", [sec("制約事項", [{"ul": [
        "事実は事前調査の時点 (2026-10-12) のもの。2026-10-25 に公式サイトと比べた結果は 変化なし 194・本文に変化 19・要確認 4・取得失敗 0・更新履歴の新着 51 で、反映しない限り画面の値は事前調査のままである。",
        "取り直した値で置き換わるのは {key} の差し込みだけで、台詞の文章・iPad 案の判定理由・運用表は書き換わらない。要確認の内容は人が読んで判断する。",
        "題材の会社の細部 (アドレス・TGW で束ねる形・NAT の集約・ポート・運用表の最初の一手・部長の依頼・ログや費用の数値) は想定である。",
        "料金の目安は TGW・データ処理・WorkSpaces を含まず、Client VPN の利用時間は想定。",
        "経路のたどりは IPv4 のみで、NACL は行きの受信側だけを見る簡略化した模型である。",
        "公式サイトの構成 (.md 版の提供・RSS の場所・Price List の CSV の形) が変わると取得失敗・要確認が増える。",
        f"確かめきれなかったこと {len(unverified)} 件は事実として扱わず、調査メモにだけ載せる。",
    ]}])]))

    files = [
        ["src/AwsQuest.App/Program.cs", "起動とコマンドライン (--shots・--verify・--research)"], ["src/AwsQuest.App/GameForm.cs", "窓・タイマー・拡大描画・共通キー・全画面・画面保存"],
        ["src/AwsQuest.App/Shots.cs", "全画面の自動撮影"], ["src/AwsQuest.App/Usage.cs", "事実の使用箇所の集計と調査メモ"],
        ["src/AwsQuest.App/Engine/Game.cs", "Scene 基底と Game (進み具合・音・公式情報・画面の切り替えと暗転)"], ["src/AwsQuest.App/Engine/PixelCanvas.cs", "384×216 のキャンバスと描画・文字"],
        ["src/AwsQuest.App/Engine/Sfx.cs", "効果音"], ["src/AwsQuest.App/Engine/Ui.cs", "共通の部品 (HUD・会話窓・★・操作説明)"],
        ["src/AwsQuest.App/Art/StageArt*.cs (4)", "92 コマのアニメーション (共通・構成図・運用・構築)"],
        ["src/AwsQuest.App/Scenes/*.cs (8)", "タイトル・マップ・ステージ・クイズ・結果・用語ずかん・管理コンソール・公式情報の確認"],
        ["src/AwsQuest.Core/Content/Models.cs", "Stage・Beat・QuizQuestion・Term・Phase"], ["src/AwsQuest.Core/Content/StageCatalog.cs", "12 ステージの台本"],
        ["src/AwsQuest.Core/Game/GameProgress.cs", "進み具合・採点・解放"], ["src/AwsQuest.Core/Monitor/AlarmEvaluator.cs", "CloudWatch アラームの評価"],
        ["src/AwsQuest.Core/Net/Cidr.cs", "IPv4・CIDR"], ["src/AwsQuest.Core/Net/NetworkModel.cs", "題材の基盤の模型と故障フラグ"], ["src/AwsQuest.Core/Net/Tracer.cs", "通信のたどり"],
        ["src/AwsQuest.Core/Official/Catalog.cs", "カタログの型と埋め込みの読み込み"], ["src/AwsQuest.Core/Official/OfficialText.cs", "正規化・照合・値の取り出し・近い行"],
        ["src/AwsQuest.Core/Official/Verifier.cs", "取得と比較・結果の型"], ["src/AwsQuest.Core/Official/OfficialState.cs", "反映・取消・確認の記録の保存"],
        ["src/AwsQuest.Core/Official/FactBook.cs", "今の値と状態・{key} の差し込み"], ["src/AwsQuest.Core/Official/LineDiff.cs", "行差分"],
        ["src/AwsQuest.Core/Official/Feeds.cs", "RSS と Price List CSV の読み取り"], ["src/AwsQuest.Core/Official/ReportWriter.cs", "報告書と調査メモの HTML"],
        ["src/AwsQuest.Core/Official/Capture.cs", "事前調査の取り込み"], ["src/AwsQuest.Core/Pixel/Sprites.cs", "16 色パレットとドット絵の定義"],
        ["src/AwsQuest.Core/Plan/Plans.cs", "iPad 案 12・運用表 13"], ["src/AwsQuest.Core/Data/*", "official-catalog.json・unverified.json・baseline\\*.txt (217)"],
        ["tests/AwsQuest.Tests/*.cs", "テストランナー・Core と App のテスト・アイコン生成"], ["tools/Capture/Program.cs", "取り込みツールの入口"],
        ["docs/提案資料/build_ipad_deck.js", "iPad 接続方式の提案 pptx の生成 (pptxgenjs)"], ["起動.cmd", "発行と起動"],
    ]
    ch.append(chap("ソースファイル一覧", [sec("ファイルと役割", [{"p": "C# のソースは約 9,100 行 (本体・テスト・ツール)。"}, table(["ファイル", "役割"], files, ["80mm", "100mm"])])], appendix=True))
    return {"system": SYSTEM, "doc": "システム仕様書", "subtitle": "Equinix 経由の Direct Connect・公開/非公開 VPC 分離の AWS 基盤で、運用監視と新規構築をドット絵とクイズで学ぶ",
            "out": "../システム仕様書.pdf", "cover": COVER, "history": HIST, "chapters": ch}


write(os.path.join(SRC, "機能説明書.json"), func_doc())
write(os.path.join(SRC, "システム仕様書.json"), spec_doc())
