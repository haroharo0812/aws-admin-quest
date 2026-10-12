// iPad 接続方式の比較 (提案資料) を作る。
//   set NODE_PATH=<pptxgenjs などを入れた node_modules>
//   node build_ipad_deck.js        (REPO=リポジトリのルート、OUT=書き出し先 を環境変数で変えられる)
// 事実はすべて src/AwsQuest.Core/Data/official-catalog.json の key で参照し、
// key が無ければ止まる (= 公式文書で確かめた事実以外は書けない)。出典は key から自動で集める。
const path = require("path");
const fs = require("fs");
const pptxgen = require("pptxgenjs");
const React = require("react");
const ReactDOMServer = require("react-dom/server");
const sharp = require("sharp");
const fa = require("react-icons/fa6");

const ROOT = process.env.REPO || path.resolve(__dirname, "..", "..");
const CATALOG = JSON.parse(fs.readFileSync(path.join(ROOT, "src", "AwsQuest.Core", "Data", "official-catalog.json"), "utf8"));
const OUT = process.env.OUT || path.join(__dirname, "iPad接続方式の比較とご提案.pptx");
const APPLY_THEME = process.env.APPLY_THEME;

/* ---------------------------------------------------------------- 事実と出典 */
const FACT = {};
for (const s of CATALOG.sources) for (const f of s.facts) FACT[f.key] = { ...f, source: s };
const PRICE = {};
for (const pl of CATALOG.priceLists) for (const i of pl.items) PRICE[i.id] = { ...i, list: pl };

// カタログの外で使う料金 (Price List API の東京リージョン、2026-10-12 に取得して確かめた行)
const EXTRA_PRICE = {
  "ws-standard": {
    ja: "WorkSpaces Personal Standard (2 vCPU・4 GB・Windows ライセンス込み・ルート 80 GB・ユーザー 50 GB) 月額", price: 47, unit: "月",
    usageType: "APN1-AW-HW-1", list: { name: "WorkSpaces (東京リージョン)", url: "https://pricing.us-east-1.amazonaws.com/offers/v1.0/aws/AmazonWorkSpaces/current/ap-northeast-1/index.csv", publication: "2026-09-28" },
  },
  "wsa-medium": {
    ja: "WorkSpaces Applications stream.standard.medium (Windows マルチセッション フリート) 1 時間", price: 0.12, unit: "時間",
    usageType: "APN1-stream.standard.medium-fl", list: { name: "WorkSpaces Applications (東京リージョン)", url: "https://pricing.us-east-1.amazonaws.com/offers/v1.0/aws/AmazonAppStream/current/ap-northeast-1/index.csv", publication: "2026-10-07" },
  },
};

const used = new Map(); // 出典 URL → { title, keys }
function cite(...keys) {
  for (const k of keys) {
    if (k.startsWith("price:")) {
      const id = k.slice(6);
      const p = PRICE[id] || EXTRA_PRICE[id];
      if (!p) throw new Error("料金が見つからない: " + id);
      const u = p.list.url;
      if (!used.has(u)) used.set(u, { title: "Price List API: " + p.list.name, url: u, keys: new Set() });
      used.get(u).keys.add(p.usageType);
      continue;
    }
    const f = FACT[k];
    if (!f) throw new Error("カタログに無い事実: " + k);
    const u = f.source.url;
    if (!used.has(u)) used.set(u, { title: f.source.title, url: u, keys: new Set() });
    used.get(u).keys.add(k);
  }
  return keys;
}
const priceOf = (id) => {
  const p = PRICE[id] || EXTRA_PRICE[id];
  cite("price:" + id);
  return p.price;
};
function sourceLine(keys) {
  const titles = [...new Set(keys.map((k) => (k.startsWith("price:") ? "Price List API (東京)" : FACT[k].source.title)))];
  return "出典: " + titles.join(" / ");
}

/* ---------------------------------------------------------------- テーマ */
const THEME = {
  name: "iPad接続方式の比較",
  headFontFace: "Meiryo UI",
  bodyFontFace: "Meiryo UI",
  colors: {
    dk1: "1F2933", lt1: "FFFFFF", dk2: "16243B", lt2: "EEF2F6",
    accent1: "E8772E", accent2: "2A9D8F", accent3: "D9A21B", accent4: "C2410C", accent5: "64748B", accent6: "3D5A80",
    hlink: "2563EB", folHlink: "7C3AED",
  },
};
const HEX = THEME.colors;

const pres = new pptxgen();
pres.layout = "LAYOUT_WIDE"; // 13.333 × 7.5
pres.title = "社外の iPad から社内アプリへ 接続方式の比較とご提案";
pres.subject = "AWS 公式文書 (2026-10-12 時点) で確かめた事実にもとづく比較";
pres.theme = { headFontFace: THEME.headFontFace, bodyFontFace: THEME.bodyFontFace };
const C = pres.SchemeColor;

const W = 13.333;
const M = 0.6;

pres.defineSlideMaster({
  title: "TITLE",
  background: { color: HEX.dk2 },
  objects: [],
  slideNumber: { x: W - 1.0, y: 7.0, w: 0.5, h: 0.3, color: "AAB4C3", fontSize: 10 },
});
pres.defineSlideMaster({
  title: "CONTENT",
  background: { color: HEX.lt1 },
  margin: [0.6, 0.6, 0.6, 0.6],
  objects: [
    { placeholder: { options: { name: "title", type: "title", x: M, y: 0.35, w: W - 2 * M, h: 0.75, fontSize: 28, bold: true, color: C.text2, valign: "middle", align: "left", margin: 0 }, text: "" } },
    { text: { text: "2026-10-12 時点の AWS 公式文書で確認", options: { x: M, y: 7.02, w: 6, h: 0.3, fontSize: 10, color: HEX.accent5, margin: 0 } } },
  ],
  slideNumber: { x: W - 1.0, y: 7.0, w: 0.5, h: 0.3, color: HEX.accent5, fontSize: 10 },
});

/* ---------------------------------------------------------------- 部品 */
async function icon(Comp, color, size = 256) {
  const svg = ReactDOMServer.renderToStaticMarkup(React.createElement(Comp, { color: "#" + color, size: String(size) }));
  const buf = await sharp(Buffer.from(svg)).png().toBuffer();
  return "image/png;base64," + buf.toString("base64");
}

function addSource(slide, keys) {
  slide.addText(sourceLine(keys), {
    x: M, y: 6.42, w: W - 2 * M, h: 0.56, fontSize: 10, color: C.accent5, margin: 0, isTextBox: true, valign: "bottom", objectName: "出典",
  });
  slide.addNotes(
    "出典 (2026-10-12 確認):\n" +
      keys
        .filter((k) => !k.startsWith("price:"))
        .map((k) => `・${FACT[k].ja}\n  ${FACT[k].source.url}\n  一節: "${FACT[k].anchor}"`)
        .join("\n"),
  );
}

function card(slide, x, y, w, h, fill = C.background2, name = "カード") {
  slide.addShape(pres.shapes.ROUNDED_RECTANGLE, { x, y, w, h, fill: { color: fill }, line: { type: "none" }, rectRadius: 0.12, objectName: name });
}

async function iconCircle(slide, Comp, x, y, d, bg, fg = HEX.lt1) {
  slide.addShape(pres.shapes.OVAL, { x, y, w: d, h: d, fill: { color: bg }, line: { type: "none" }, objectName: "アイコンの円" });
  const pad = d * 0.24;
  slide.addImage({ data: await icon(Comp, fg), x: x + pad, y: y + pad, w: d - 2 * pad, h: d - 2 * pad, altText: "アイコン" });
}

function bullets(slide, items, opts) {
  slide.addText(
    items.map((t, i) => ({ text: t, options: { bullet: true, breakLine: i < items.length - 1 } })),
    { fontSize: 14, color: C.text1, paraSpaceAfter: 6, valign: "top", margin: 0, isTextBox: true, ...opts },
  );
}

/* ---------------------------------------------------------------- スライド */
async function build() {
  /* 1 表紙 */
  pres.addSection({ title: "はじめに" });
  {
    const s = pres.addSlide({ masterName: "TITLE", sectionTitle: "はじめに" });
    await iconCircle(s, fa.FaTabletScreenButton, M, 0.9, 1.1, HEX.accent1);
    s.addText("社外の iPad から社内アプリへ", { x: M, y: 2.25, w: 11.5, h: 0.8, fontSize: 40, bold: true, color: HEX.lt1, margin: 0, isTextBox: true });
    s.addText("接続方式の比較とご提案", { x: M, y: 3.05, w: 11.5, h: 0.8, fontSize: 40, bold: true, color: HEX.accent1, margin: 0, isTextBox: true });
    s.addText(
      [
        { text: "前提: Equinix 経由の Direct Connect で AWS に接続 / 公開・非公開のサブネットを VPC ごと分離 / VPN は無い", options: { breakLine: true } },
        { text: "本資料の事実は、2026-10-12 時点の AWS 公式文書と Price List API で確かめたものに限っています" },
      ],
      { x: M, y: 4.3, w: 12, h: 0.9, fontSize: 15, color: "C8D2E0", margin: 0, isTextBox: true, paraSpaceAfter: 6 },
    );
    s.addText("2026-10-12", { x: M, y: 6.6, w: 3, h: 0.4, fontSize: 14, color: "AAB4C3", margin: 0, isTextBox: true });
    s.addNotes("前提の 3 点はご依頼時の補足にもとづく。比較に使った事実は、各スライドの下の出典と最後の出典一覧のとおり。");
  }

  /* 2 結論 */
  {
    const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "はじめに" });
    s.addText("結論: 12 案を比べ、iPad で使えると公式に書かれた 3 案に絞りました", { placeholder: "title" });
    const keys = cite("cvpn.openvpn.ios", "cvpn.ios.import", "ws.web.ipad-browsers", "wsa.req.ipad", "cvpn.saml.awsclient", "cvpn.awsclient.os");
    const cols = [
      { tag: "A", name: "Client VPN", sub: "証明書で認証 + OpenVPN アプリ", Comp: fa.FaShieldHalved, use: "iPad から社内のネットワークへ VPN でつなぎ、アプリをそのまま使う", fit: "社内アプリを iPad のブラウザー・アプリで直接使いたい" },
      { tag: "B", name: "WorkSpaces Personal", sub: "DCV + Web Access (Safari・Chrome)", Comp: fa.FaDesktop, use: "AWS 上の仮想デスクトップを、iPad のブラウザーで使う", fit: "デスクトップごと使いたい・iPad に VPN を入れたくない" },
      { tag: "C", name: "WorkSpaces Applications", sub: "旧 AppStream 2.0 (Safari・Chrome)", Comp: fa.FaWindowRestore, use: "決めたアプリの画面だけを、iPad のブラウザーへ送る", fit: "使わせるアプリを絞りたい" },
    ];
    for (let i = 0; i < 3; i++) {
      const x = M + i * 4.1, y = 1.35, w = 3.85, h = 4.15;
      card(s, x, y, w, h);
      await iconCircle(s, cols[i].Comp, x + 0.3, y + 0.3, 0.8, HEX.accent1);
      s.addText(cols[i].tag, { x: x + w - 0.8, y: y + 0.3, w: 0.5, h: 0.5, fontSize: 24, bold: true, color: C.accent1, align: "right", margin: 0, isTextBox: true });
      s.addText(cols[i].name, { x: x + 0.3, y: y + 1.25, w: w - 0.6, h: 0.45, fontSize: 16, bold: true, color: C.text2, margin: 0, isTextBox: true });
      s.addText(cols[i].sub, { x: x + 0.3, y: y + 1.7, w: w - 0.6, h: 0.4, fontSize: 12, color: C.accent5, margin: 0, isTextBox: true });
      s.addText(cols[i].use, { x: x + 0.3, y: y + 2.2, w: w - 0.6, h: 0.85, fontSize: 14, color: C.text1, margin: 0, isTextBox: true, valign: "top" });
      s.addText([{ text: "向く場面  ", options: { bold: true, color: C.accent2 } }, { text: cols[i].fit }], { x: x + 0.3, y: y + 3.1, w: w - 0.6, h: 0.85, fontSize: 13, color: C.text1, margin: 0, isTextBox: true, valign: "top" });
    }
    s.addText(
      [
        { text: "分かれ目: ", options: { bold: true, color: C.accent4 } },
        { text: "シングルサインオン (SAML) が必須なら A は使えません。SAML は AWS 提供のクライアントが必須で、その対応 OS は Windows・macOS・Ubuntu だけです。" },
      ],
      { x: M, y: 5.62, w: W - 2 * M, h: 0.7, fontSize: 15, color: C.text1, margin: 0, isTextBox: true, valign: "top" },
    );
    addSource(s, keys);
  }

  /* 3 現状 */
  pres.addSection({ title: "現状と絞り込み" });
  {
    const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "現状と絞り込み" });
    s.addText("現状: 社外の iPad から非公開 VPC のアプリへ入る入口がありません", { placeholder: "title" });
    const keys = cite("dx.loc.ty2", "vpc.subnet.private");
    card(s, M, 2.6, 2.1, 1.5, C.background2, "本社");
    await iconCircle(s, fa.FaBuilding, M + 0.7, 2.75, 0.7, HEX.accent6);
    s.addText("本社", { x: M, y: 3.5, w: 2.1, h: 0.4, fontSize: 15, bold: true, align: "center", color: C.text2, margin: 0, isTextBox: true });
    card(s, 3.3, 2.6, 2.3, 1.5, C.background2, "Equinix");
    await iconCircle(s, fa.FaServer, 4.1, 2.75, 0.7, HEX.accent6);
    s.addText("Equinix TY2 (東京)", { x: 3.3, y: 3.5, w: 2.3, h: 0.4, fontSize: 14, bold: true, align: "center", color: C.text2, margin: 0, isTextBox: true });
    s.addShape(pres.shapes.LINE, { x: 2.7, y: 3.35, w: 0.6, h: 0, line: { color: HEX.accent1, width: 4 }, objectName: "本社〜Equinix" });
    s.addShape(pres.shapes.LINE, { x: 5.6, y: 3.35, w: 1.1, h: 0, line: { color: HEX.accent1, width: 4 }, objectName: "Direct Connect" });
    s.addText("Direct Connect", { x: 5.6, y: 2.75, w: 1.05, h: 0.55, fontSize: 11, align: "center", valign: "bottom", color: C.accent1, bold: true, margin: 0, isTextBox: true });
    s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x: 6.7, y: 1.4, w: 6.0, h: 3.9, fill: { color: "F7F9FC" }, line: { color: HEX.accent5, width: 1, dashType: "dash" }, rectRadius: 0.12, objectName: "AWS 東京リージョン" });
    s.addText("AWS 東京リージョン", { x: 6.9, y: 1.5, w: 4, h: 0.35, fontSize: 13, bold: true, color: C.accent5, margin: 0, isTextBox: true });
    card(s, 7.0, 2.0, 5.4, 1.3, "E3F2EF", "公開 VPC");
    s.addText([{ text: "公開 VPC", options: { bold: true, breakLine: true } }, { text: "インターネットに面する部品", options: { fontSize: 12 } }], { x: 7.2, y: 2.1, w: 5, h: 1.1, fontSize: 15, color: C.text2, margin: 0, isTextBox: true, valign: "middle" });
    card(s, 7.0, 3.6, 5.4, 1.4, "E6ECF5", "非公開 VPC");
    s.addText([{ text: "非公開 VPC", options: { bold: true, breakLine: true } }, { text: "社内アプリ・DB (インターネットゲートウェイへの直接の経路なし)", options: { fontSize: 12 } }], { x: 7.2, y: 3.7, w: 5, h: 1.2, fontSize: 15, color: C.text2, margin: 0, isTextBox: true, valign: "middle" });
    await iconCircle(s, fa.FaTabletScreenButton, 2.0, 5.15, 0.85, HEX.accent4);
    s.addText([{ text: "社外の iPad", options: { bold: true, breakLine: true } }, { text: "VPN が無いので社内に入れない" }], { x: 3.05, y: 5.1, w: 3.0, h: 0.95, fontSize: 14, color: C.accent4, margin: 0, isTextBox: true, valign: "middle" });
    s.addShape(pres.shapes.LINE, { x: 6.2, y: 4.85, w: 0.75, h: 0.7, flipV: true, line: { color: HEX.accent4, width: 2, dashType: "dash", endArrowType: "triangle" }, objectName: "入れない" });
    addSource(s, keys);
  }

  /* 4 絞り込み */
  {
    const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "現状と絞り込み" });
    s.addText("比べた 12 案のうち、9 案は公式文書の記載から外しました", { placeholder: "title" });
    const keys = cite("cvpn.saml.awsclient", "cvpn.awsclient.posture-only", "va.cc.mac", "va.cc.win", "ws.eos.pcoip-new", "ws.pools.new", "wsb.maint.close", "s2s.what.def", "faq.cvpn.mix", "va.gs.browser");
    const stats = [
      ["12", "比べた案", C.text2],
      ["3", "候補 (iPad で使えると公式に記載)", C.accent2],
      ["9", "除外 (使えない・新規受付終了・iPad の記載なし)", C.accent4],
    ];
    for (let i = 0; i < 3; i++) {
      const x = M + i * 4.1;
      card(s, x, 1.45, 3.85, 2.0);
      s.addText(stats[i][0], { x: x + 0.3, y: 1.55, w: 3.3, h: 1.1, fontSize: 60, bold: true, color: stats[i][2], margin: 0, isTextBox: true });
      s.addText(stats[i][1], { x: x + 0.3, y: 2.65, w: 3.3, h: 0.65, fontSize: 14, color: C.text1, margin: 0, isTextBox: true, valign: "top" });
    }
    bullets(s, [
      "SAML・デバイスポスチャを使う Client VPN: AWS 提供クライアントが必須で、iOS 版が無い",
      "Verified Access の TCP・SSH・RDP: Connectivity Client は Mac 版と Windows 版だけ",
      "PCoIP の WorkSpaces・WorkSpaces Pools・Secure Browser: 新規の受け付けを終了 (終了予定)",
      "Site-to-Site VPN: ネットワーク同士をつなぐもので、端末 1 台ずつの接続手段ではない",
      "AD 認証の Client VPN・Verified Access の Web アプリ: iPad で使えることを公式文書で確かめられなかった",
    ], { x: M, y: 3.7, w: W - 2 * M, h: 2.55 });
    addSource(s, keys);
  }

  /* 5 除外した案の一覧 */
  {
    const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "現状と絞り込み" });
    s.addText("除外した 9 案と、その根拠", { placeholder: "title" });
    const keys = cite("cvpn.saml.awsclient", "cvpn.openvpn.no-saml", "cvpn.awsclient.posture-only", "cvpn.posture.jamf-mac", "va.cc.mac", "va.cc.win",
      "ws.eos.pcoip-new", "ws.eos.pcoip-after", "ws.pools.new", "ws.pools.eos", "wsb.maint.close", "wsb.maint.alt", "s2s.what.def", "s2s.what.cgw", "faq.cvpn.mix", "va.gs.browser");
    const head = { bold: true, color: HEX.lt1, fill: { color: HEX.dk2 } };
    const rows = [
      [{ text: "案", options: head }, { text: "除外した根拠 (公式文書の記載)", options: head }],
      ["Client VPN + SAML (シングルサインオン)", "SAML は AWS 提供クライアント (1.2.0 以降) が必須。OpenVPN 系クライアントでは接続できない。AWS 提供クライアントは Windows・macOS・Ubuntu のみ"],
      ["Client VPN + デバイスポスチャ", "AWS 提供クライアント 6.2.0 以降が必須。Jamf の対応 OS は macOS のみ"],
      ["Client VPN + Active Directory 認証", "標準の OpenVPN クライアントは「その認証方式に対応していれば」使えるとの記載のみで、iOS での動作は確かめられなかった"],
      ["Verified Access (Web アプリ)", "ブラウザーにドメイン名を入れて使う手順はあるが、iPad・Safari での利用の記載は見当たらなかった"],
      ["Verified Access (TCP・SSH・RDP)", "Connectivity Client は Mac 版 1.0.4 と Windows x64 版 1.0.6 のみ"],
      ["WorkSpaces Personal (PCoIP) + iPad アプリ", "2026-07-31 から新規顧客を受け付けない。2027-10-31 以降は作成も接続もできない"],
      ["WorkSpaces Pools", "2026-07-31 から新規顧客を受け付けない。2027-12-31 にサポート終了"],
      ["WorkSpaces Secure Browser", "2026-10-29 から新規顧客に閉じられる。代替に WorkSpaces Applications が推奨されている"],
      ["Site-to-Site VPN", "VPC と自社のネットワークの間の接続。相手はカスタマーゲートウェイ (機器またはソフトウェア)"],
    ];
    s.addTable(rows, {
      x: M, y: 1.3, w: W - 2 * M, colW: [3.6, W - 2 * M - 3.6], fontSize: 12, color: HEX.dk1, valign: "middle",
      border: { type: "solid", pt: 0.5, color: "CBD5E1" }, rowH: 0.48, margin: [0.04, 0.1, 0.04, 0.1],
      fill: { color: HEX.lt1 },
    });
    addSource(s, keys);
  }

  /* 6 A の詳細 */
  pres.addSection({ title: "3 つの候補" });
  {
    const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "3 つの候補" });
    s.addText("候補 A  Client VPN: iPad は OpenVPN アプリでつなぐ", { placeholder: "title" });
    const keys = cite("cvpn.what.openvpn", "cvpn.openvpn.ios", "cvpn.ios.import", "cvpn.ios.openvpn-doc", "cvpn.mutual.revoke", "cvpn.auth.server-cert",
      "cvpn.what.ports", "cvpn.bp.50mbps", "cvpn.split.default", "cvpn.create.session-default", "cvpn.log.cwl", "cvpn.rules.default-deny", "cvpn.bp.cidr-fixed");
    const steps = [
      [fa.FaFileShield, "設定ファイルを配る", "管理者から受け取った設定ファイルを、iPad の OpenVPN アプリに取り込む"],
      [fa.FaIdCard, "1 人ずつの証明書", "利用者ごとに証明書を作れば、辞めた人の分だけ失効できる"],
      [fa.FaPlug, "つなぐ", "ポートは TCP/UDP の 443 か 1194 (既定 443)"],
    ];
    for (let i = 0; i < 3; i++) {
      const y = 1.45 + i * 1.3;
      await iconCircle(s, steps[i][0], M, y, 0.85, HEX.accent1);
      s.addText(steps[i][1], { x: M + 1.1, y, w: 5.0, h: 0.4, fontSize: 17, bold: true, color: C.text2, margin: 0, isTextBox: true });
      s.addText(steps[i][2], { x: M + 1.1, y: y + 0.42, w: 5.0, h: 0.7, fontSize: 14, color: C.text1, margin: 0, isTextBox: true, valign: "top" });
    }
    card(s, 7.0, 1.4, 5.7, 4.95);
    s.addText("運用で押さえる仕様", { x: 7.3, y: 1.55, w: 5.2, h: 0.4, fontSize: 16, bold: true, color: C.text2, margin: 0, isTextBox: true });
    bullets(s, [
      "アプリは OpenVPN 側の製品。使い方は OpenVPN Connect のガイドを見るよう案内されている",
      "どの認証方式でも、サーバー証明書を ACM に用意する",
      "宛先は認可ルールで明示的に許可する (既定は拒否)",
      "既定では端末のすべての通信がトンネルを通る",
      "1 接続のベースライン帯域は最大 50 Mbps",
      "セッションの最大時間は既定 24 時間",
      "接続ログは CloudWatch Logs へ出せる",
      "利用者の範囲 (クライアント CIDR) は後で変えられない",
    ], { x: 7.3, y: 2.05, w: 5.2, h: 4.2, fontSize: 13, paraSpaceAfter: 4 });
    s.addText("iPad では SAML とデバイスポスチャは使えない (前のスライド)", { x: M, y: 5.5, w: 6.0, h: 0.6, fontSize: 13, color: C.accent4, margin: 0, isTextBox: true });
    addSource(s, keys);
  }

  /* 7 A の置き方 */
  {
    const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "3 つの候補" });
    s.addText("候補 A の置き方は 2 通り。既存の Transit Gateway の有無で選びます", { placeholder: "title" });
    const keys = cite("cvpn.bp.same-vpc", "cvpn.routes.auto-vpc", "cvpn.what.snat", "cvpn.routes.manual", "cvpn.routes.authz",
      "cvpn.tgw.native", "cvpn.tgw.no-snat", "cvpn.tgw.return-route", "cvpn.tgw.no-sg", "cvpn.tgw.no-propagation", "cvpn.tgw.no-mix");
    const cols = [
      {
        title: "サブネットに関連付ける", Comp: fa.FaNetworkWired, color: HEX.accent6,
        items: [
          "関連付けるサブネットはすべて同じ VPC",
          "その VPC へのルートは自動で入る",
          "送信元は Client VPN の ENI の IP に変換される",
          "別の VPC・オンプレへは、ルートと認可ルールを手で足す",
        ],
        fit: "非公開 VPC のアプリだけに入れればよいとき",
      },
      {
        title: "Transit Gateway に直接アタッチ", Comp: fa.FaShareNodes, color: HEX.accent1,
        items: [
          "複数の VPC やオンプレのネットワークへつなげる",
          "送信元 IP はそのまま (変換しない)",
          "つながる VPC 側にクライアント範囲への戻りルートが要る",
          "SG による認可は使えず、ルートも手で定義する",
        ],
        fit: "すでに Transit Gateway で VPC と専用線を束ねているとき",
      },
    ];
    for (let i = 0; i < 2; i++) {
      const x = M + i * 6.15, w = 5.9;
      card(s, x, 1.4, w, 4.35);
      await iconCircle(s, cols[i].Comp, x + 0.3, 1.6, 0.8, cols[i].color);
      s.addText(cols[i].title, { x: x + 1.3, y: 1.7, w: w - 1.5, h: 0.6, fontSize: 19, bold: true, color: C.text2, margin: 0, isTextBox: true });
      bullets(s, cols[i].items, { x: x + 0.35, y: 2.65, w: w - 0.7, h: 2.3, fontSize: 14 });
      s.addText([{ text: "向く場面  ", options: { bold: true, color: C.accent2 } }, { text: cols[i].fit }], { x: x + 0.35, y: 4.95, w: w - 0.7, h: 0.7, fontSize: 13, color: C.text1, margin: 0, isTextBox: true, valign: "top" });
    }
    s.addText("1 つのエンドポイントで 2 つの置き方は混ぜられません", { x: M, y: 5.88, w: W - 2 * M, h: 0.4, fontSize: 13, color: C.accent5, margin: 0, isTextBox: true });
    addSource(s, keys);
  }

  /* 8 B の詳細 */
  {
    const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "3 つの候補" });
    s.addText("候補 B  WorkSpaces Personal (DCV): iPad のブラウザーで使う", { placeholder: "title" });
    const keys = cite("ws.clients.ipad-pcoip", "ws.web.ipad-browsers", "ws.web.ipad-safari", "ws.web.pwa", "ws.web.no-fullscreen", "ws.web.safari-webcam",
      "ws.web.no-auth-proxy", "ws.net.no-vpc-vpn", "ws.net.dcv-rtt", "ws.eos.pcoip-new");
    await iconCircle(s, fa.FaDesktop, M, 1.45, 1.0, HEX.accent1);
    s.addText("できること", { x: M + 1.25, y: 1.5, w: 4.6, h: 0.45, fontSize: 18, bold: true, color: C.text2, margin: 0, isTextBox: true });
    bullets(s, [
      "DCV の WorkSpaces へは、iPad から Web Access を使う",
      "Chrome と Safari の最新 3 版に対応、タッチ入力に対応",
      "ホーム画面に置ける PWA としても使える",
    ], { x: M + 1.25, y: 2.05, w: 4.7, h: 2.0, fontSize: 14 });
    card(s, 6.9, 1.4, 5.8, 2.6, "FBEDE4", "制約");
    s.addText("iPad での制約", { x: 7.2, y: 1.55, w: 5.2, h: 0.4, fontSize: 16, bold: true, color: C.accent4, margin: 0, isTextBox: true });
    bullets(s, [
      "Safari では全画面表示にならない",
      "Safari ではウェブカメラが使えない",
      "認証付きプロキシには対応していない",
    ], { x: 7.2, y: 2.05, w: 5.2, h: 1.8, fontSize: 14 });
    card(s, M, 4.3, W - 2 * M, 2.05);
    s.addText("ネットワークの考え方", { x: M + 0.3, y: 4.42, w: 6, h: 0.4, fontSize: 16, bold: true, color: C.text2, margin: 0, isTextBox: true });
    bullets(s, [
      "VPC につないだ VPN 経由では WorkSpaces に入れず、インターネット経由で接続する (iPad に VPN は要らない)",
      "往復の遅延 (RTT) は 250 ms 未満が最良で、250〜400 ms では性能が落ちる",
      "iPad アプリは PCoIP 専用で、PCoIP は 2026-07-31 から新規受付終了。新しく始めるなら DCV + Web Access",
    ], { x: M + 0.3, y: 4.9, w: W - 2 * M - 0.6, h: 1.4, fontSize: 14, paraSpaceAfter: 4 });
    addSource(s, keys);
  }

  /* 9 C の詳細 */
  {
    const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "3 つの候補" });
    s.addText("候補 C  WorkSpaces Applications: 決めたアプリの画面だけを送る", { placeholder: "title" });
    const keys = cite("wsa.what.name", "wsa.req.ipad", "wsa.req.no-plugin", "wsa.req.resolution", "wsa.what.html5", "wsb.maint.alt");
    const facts = [
      [fa.FaTabletScreenButton, "iPad の Chrome・Safari", "iPad (iOS 11 以降) の Chrome または Safari で、ストリーミングに接続できる"],
      [fa.FaPuzzlePiece, "追加のソフトは不要", "ブラウザーの拡張やプラグインは要らない"],
      [fa.FaExpand, "画面の大きさ", "画面解像度 1024×768 未満の端末には対応しない"],
      [fa.FaArrowsRotate, "旧 AppStream 2.0", "ガイドの題名は「What Is Amazon WorkSpaces Applications?」(URL は appstream2 のまま)"],
    ];
    for (let i = 0; i < 4; i++) {
      const x = M + (i % 2) * 6.15, y = 1.45 + Math.floor(i / 2) * 2.15, w = 5.9;
      card(s, x, y, w, 1.9);
      await iconCircle(s, facts[i][0], x + 0.3, y + 0.3, 0.8, HEX.accent1);
      s.addText(facts[i][1], { x: x + 1.3, y: y + 0.3, w: w - 1.5, h: 0.45, fontSize: 17, bold: true, color: C.text2, margin: 0, isTextBox: true });
      s.addText(facts[i][2], { x: x + 1.3, y: y + 0.8, w: w - 1.5, h: 0.9, fontSize: 14, color: C.text1, margin: 0, isTextBox: true, valign: "top" });
    }
    s.addText("Secure Browser の新規受付終了にあたって、AWS は代替として WorkSpaces Applications を推奨しています", { x: M, y: 5.85, w: W - 2 * M, h: 0.5, fontSize: 14, color: C.accent5, margin: 0, isTextBox: true });
    addSource(s, keys);
  }

  /* 10 比較表 */
  pres.addSection({ title: "比較と判断" });
  {
    const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "比較と判断" });
    s.addText("3 案の比較", { placeholder: "title" });
    const keys = cite("cvpn.ios.import", "ws.web.ipad-browsers", "wsa.req.ipad", "cvpn.saml.awsclient", "cvpn.awsclient.posture-only",
      "ws.web.no-fullscreen", "ws.web.safari-webcam", "wsa.req.resolution", "cvpn.price.model", "ws.net.no-vpc-vpn", "cvpn.tgw.native", "cvpn.bp.same-vpc");
    const assoc = priceOf("cvpn-assoc"), conn = priceOf("cvpn-conn"), ws = priceOf("ws-standard"), wsa = priceOf("wsa-medium");
    const h = (t) => ({ text: t, options: { bold: true, color: HEX.lt1, fill: { color: HEX.dk2 } } });
    const lab = (t) => ({ text: t, options: { bold: true, fill: { color: HEX.lt2 } } });
    const rows = [
      [h("観点"), h("A  Client VPN"), h("B  WorkSpaces Personal (DCV)"), h("C  WorkSpaces Applications")],
      [lab("iPad で使うもの"), "OpenVPN アプリに設定ファイルを取り込む", "Safari・Chrome (最新 3 版)", "Chrome・Safari (iOS 11 以降)"],
      [lab("iPad で使えないもの"), "SAML・デバイスポスチャ", "全画面表示・ウェブカメラ (Safari)", "1024×768 未満の画面"],
      [lab("社内ネットワークとの関係"), "VPC のサブネットか Transit Gateway につなぐ", "インターネット経由で接続 (VPC につないだ VPN 経由は不可)", "iPad のブラウザーへ画面を送る"],
      [lab("料金の単位 (東京)"), `関連付け ${assoc} USD/時 + 接続 ${conn} USD/時`, `Standard 2 vCPU・4 GB (Windows 込み) ${ws} USD/月`, `例: stream.standard.medium ${wsa} USD/時 (Windows マルチセッション)`],
    ];
    s.addTable(rows, {
      x: M, y: 1.35, w: W - 2 * M, colW: [2.5, 3.3, 3.3, W - 2 * M - 9.1], fontSize: 13, color: HEX.dk1, valign: "middle",
      border: { type: "solid", pt: 0.5, color: "CBD5E1" }, rowH: [0.5, 0.85, 0.85, 1.0, 1.0], margin: [0.05, 0.12, 0.05, 0.12], fill: { color: HEX.lt1 },
    });
    s.addText("料金は Price List API (東京リージョン) の単価。A は接続の費用だけで、B は仮想デスクトップ本体を含みます", { x: M, y: 5.7, w: W - 2 * M, h: 0.35, fontSize: 12, color: C.accent5, margin: 0, isTextBox: true });
    addSource(s, [...keys, "price:cvpn-assoc"]);
  }

  /* 11 費用の目安 */
  {
    const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "比較と判断" });
    s.addText("月額の目安: A は接続の費用、B は 1 人 1 台の仮想デスクトップ", { placeholder: "title" });
    const assoc = priceOf("cvpn-assoc"), conn = priceOf("cvpn-conn"), ws = priceOf("ws-standard");
    const keys = cite("cvpn.price.model");
    const users = [10, 30, 50];
    const hours = 744, use = 8 * 20;
    const a = users.map((n) => Math.round((assoc * hours + conn * use * n) * 10) / 10);
    const b = users.map((n) => ws * n);
    s.addChart(pres.charts.BAR, [
      { name: "A  Client VPN (関連付け 1 つ・1 人 月 160 時間)", labels: users.map((n) => n + " 人"), values: a },
      { name: "B  WorkSpaces Standard (1 人 1 台・月額)", labels: users.map((n) => n + " 人"), values: b },
    ], {
      x: M, y: 1.35, w: 7.6, h: 5.0, barDir: "col", barGapWidthPct: 60,
      chartColors: [HEX.accent1, HEX.accent6], showValue: true, dataLabelPosition: "outEnd", dataLabelFormatCode: "#,##0", dataLabelFontSize: 12,
      dataLabelFontFace: "+mn-lt", catAxisLabelFontFace: "+mn-lt", valAxisLabelFontFace: "+mn-lt", legendFontFace: "+mn-lt", titleFontFace: "+mn-lt",
      catAxisLabelColor: HEX.accent5, valAxisLabelColor: HEX.accent5, catAxisLabelFontSize: 13, valAxisLabelFontSize: 11,
      valGridLine: { color: "E2E8F0", size: 0.5 }, catGridLine: { style: "none" }, valAxisLabelFormatCode: "#,##0",
      showLegend: true, legendPos: "b", legendFontSize: 12, showTitle: true, title: "月額 (USD)", titleFontSize: 14, titleColor: HEX.dk2,
    });
    card(s, 8.6, 1.35, 4.1, 5.0);
    s.addText("計算の前提", { x: 8.9, y: 1.5, w: 3.6, h: 0.4, fontSize: 16, bold: true, color: C.text2, margin: 0, isTextBox: true });
    bullets(s, [
      `A: 関連付け ${assoc} USD × ${hours} 時間 + 接続 ${conn} USD × 1 人 160 時間 (1 日 8 時間 × 20 日、想定)`,
      `B: Standard バンドル (Windows ライセンス込み) ${ws} USD/月 × 人数`,
      "A には社内アプリ側のサーバー費用を含まない",
      "C はフリートの台数と利用者料金の組み方で決まるため、要件が決まってから積算する",
    ], { x: 8.9, y: 2.0, w: 3.6, h: 4.2, fontSize: 13, paraSpaceAfter: 6 });
    addSource(s, [...keys, "price:cvpn-assoc", "price:ws-standard"]);
  }

  /* 12 判断の分かれ目 */
  {
    const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "比較と判断" });
    s.addText("判断の分かれ目: 認証の方式と、使わせ方", { placeholder: "title" });
    const keys = cite("cvpn.saml.awsclient", "cvpn.awsclient.os", "cvpn.awsclient.posture-only", "ws.net.no-vpc-vpn", "wsa.req.ipad");
    const q = (x, y, w, h, text, fill, color = HEX.lt1) => {
      s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x, y, w, h, fill: { color: fill }, line: { type: "none" }, rectRadius: 0.1, objectName: "判断" });
      s.addText(text, { x: x + 0.15, y, w: w - 0.3, h, fontSize: 14, bold: true, color, align: "center", valign: "middle", margin: 0, isTextBox: true });
    };
    const arrow = (x, y, w, h) => s.addShape(pres.shapes.LINE, { x, y, w, h, line: { color: HEX.accent5, width: 1.5, endArrowType: "triangle" }, objectName: "矢印" });
    q(M, 1.5, 3.6, 1.2, "シングルサインオン (SAML) や端末の状態確認が必須？", HEX.dk2);
    arrow(M + 3.6, 2.1, 0.9, 0);
    s.addText("はい", { x: M + 3.7, y: 1.65, w: 0.8, h: 0.35, fontSize: 12, color: C.accent5, margin: 0, isTextBox: true });
    q(M + 4.5, 1.5, 3.9, 1.2, "A (Client VPN) は iPad では使えない → B か C", HEX.accent4);
    arrow(M + 1.8, 2.7, 0, 0.8);
    s.addText("いいえ", { x: M + 1.95, y: 2.9, w: 0.9, h: 0.35, fontSize: 12, color: C.accent5, margin: 0, isTextBox: true });
    q(M, 3.5, 3.6, 1.2, "社内アプリを iPad で直接使う？ 画面を送れば足りる？", HEX.dk2);
    arrow(M + 3.6, 4.1, 0.9, 0);
    s.addText("直接", { x: M + 3.7, y: 3.65, w: 0.8, h: 0.35, fontSize: 12, color: C.accent5, margin: 0, isTextBox: true });
    q(M + 4.5, 3.5, 3.9, 1.2, "A (Client VPN・証明書)", HEX.accent1);
    arrow(M + 1.8, 4.7, 0, 0.7);
    s.addText("画面", { x: M + 1.95, y: 4.85, w: 0.9, h: 0.35, fontSize: 12, color: C.accent5, margin: 0, isTextBox: true });
    q(M, 5.4, 3.6, 0.95, "B か C", HEX.accent6);
    arrow(M + 3.6, 5.875, 0.9, 0);
    q(M + 4.5, 5.4, 3.9, 0.95, "デスクトップ → B / アプリだけ → C", HEX.accent6);
    card(s, M + 8.8, 1.5, W - 2 * M - 8.8, 4.85);
    s.addText("補足", { x: M + 9.05, y: 1.65, w: 3, h: 0.4, fontSize: 16, bold: true, color: C.text2, margin: 0, isTextBox: true });
    bullets(s, [
      "SAML は AWS 提供クライアントが必須で、対応 OS は Windows・macOS・Ubuntu",
      "デバイスポスチャも AWS 提供クライアント 6.2.0 以降が必須",
      "B・C は iPad に VPN を入れず、ブラウザーで使う",
    ], { x: M + 9.05, y: 2.15, w: W - 2 * M - 9.3, h: 4.0, fontSize: 13 });
    addSource(s, keys);
  }

  /* 13 次の一歩 */
  pres.addSection({ title: "次の一歩と出典" });
  {
    const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "次の一歩と出典" });
    s.addText("次の一歩", { placeholder: "title" });
    const steps = [
      [fa.FaListCheck, "1. 決めていただくこと", "iPad で使うアプリ (Web か、それ以外か)、認証の方式 (SSO が必須か)、利用する人数と時間"],
      [fa.FaFlask, "2. 試験環境で確かめる", "選んだ案を小さく作り、実際の iPad から社内アプリにつながること、操作感と遅延を確かめる"],
      [fa.FaCalculator, "3. 費用を積算する", "人数と利用時間が決まったら、Price List API の単価で月額を出し直す"],
      [fa.FaRotate, "4. 公式情報を確かめ直す", "この分野は新規受付の終了などの告知が多い。決定前に AWS 管理者クエストの「公式情報の確認」で取り直す"],
    ];
    for (let i = 0; i < 4; i++) {
      const y = 1.4 + i * 1.28;
      card(s, M, y, W - 2 * M, 1.12);
      await iconCircle(s, steps[i][0], M + 0.2, y + 0.16, 0.8, HEX.accent1);
      s.addText(steps[i][1], { x: M + 1.25, y: y + 0.12, w: 3.6, h: 0.88, fontSize: 17, bold: true, color: C.text2, margin: 0, isTextBox: true, valign: "middle" });
      s.addText(steps[i][2], { x: M + 4.9, y: y + 0.12, w: W - 2 * M - 5.1, h: 0.88, fontSize: 14, color: C.text1, margin: 0, isTextBox: true, valign: "middle" });
    }
    s.addNotes("4 の確認は、アプリのタイトル画面で U キー、またはコマンド AwsAdminQuest.exe --verify report.html。");
  }

  /* 14〜 出典一覧 */
  {
    const list = [...used.values()].sort((a, b) => a.title.localeCompare(b.title, "ja"));
    const per = 13;
    for (let p = 0; p * per < list.length; p++) {
      const s = pres.addSlide({ masterName: "CONTENT", sectionTitle: "次の一歩と出典" });
      s.addText(`出典一覧 (${p + 1}/${Math.ceil(list.length / per)})`, { placeholder: "title" });
      const head = { bold: true, color: HEX.lt1, fill: { color: HEX.dk2 } };
      const rows = [[{ text: "資料", options: head }, { text: "URL (2026-10-12 確認)", options: head }]];
      for (const e of list.slice(p * per, p * per + per)) {
        rows.push([e.title, { text: e.url, options: { hyperlink: { url: e.url }, color: HEX.hlink } }]);
      }
      s.addTable(rows, {
        x: M, y: 1.3, w: W - 2 * M, colW: [4.3, W - 2 * M - 4.3], fontSize: 10, color: HEX.dk1, valign: "middle",
        border: { type: "solid", pt: 0.5, color: "CBD5E1" }, rowH: 0.36, margin: [0.03, 0.08, 0.03, 0.08], fill: { color: HEX.lt1 },
      });
    }
  }

  await pres.writeFile({ fileName: OUT });
  if (APPLY_THEME) await require(APPLY_THEME).applyTheme(OUT, THEME);
  console.log(`書き出し: ${OUT}  出典 ${used.size} 件・事実 ${[...used.values()].reduce((n, e) => n + e.keys.size, 0)} 件`);
}

build().catch((e) => {
  console.error(e);
  process.exit(1);
});
