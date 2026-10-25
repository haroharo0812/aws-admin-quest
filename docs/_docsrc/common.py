"""2 つのドット絵ゲームの文書 JSON を組み立てる共通部品。"""
import html
import json
import os

E = html.escape


def img(path, cap, desc, width="78%"):
    return {"img": path, "cap": cap, "desc": desc, "width": width}


def items(rows, head="項目"):
    return {"items": [[a, b] for a, b in rows], "head": head}


def table(head, rows, widths=None):
    t = {"head": head, "rows": [[str(c) for c in r] for r in rows]}
    if widths:
        t["widths"] = widths
    return {"table": t}


def sec(title, blocks, brk=False):
    return {"title": title, "break": brk, "blocks": blocks}


def chap(title, sections, appendix=False):
    return {"title": title, "appendix": appendix, "sections": sections}


def flow_svg(nodes, edges, w=720, h=None, title=""):
    """nodes: {id: (x, y, w, h, label, sub)}  edges: [(from, to, label)]。落ち着いた色の箱と矢印。"""
    if h is None:
        h = max(y + hh for x, y, ww, hh, *_ in nodes.values()) + 20
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}" font-family="Yu Gothic UI, Meiryo, sans-serif">',
           '<defs><marker id="ar" markerWidth="8" markerHeight="8" refX="7" refY="4" orient="auto"><path d="M0,0 L8,4 L0,8 z" fill="#52606d"/></marker></defs>',
           f'<rect x="0" y="0" width="{w}" height="{h}" fill="#ffffff"/>']

    def center(n):
        x, y, ww, hh, *_ = nodes[n]
        return x + ww / 2, y + hh / 2

    def edge_point(n, tx, ty):
        x, y, ww, hh, *_ = nodes[n]
        cx, cy = x + ww / 2, y + hh / 2
        dx, dy = tx - cx, ty - cy
        if dx == 0 and dy == 0:
            return cx, cy
        sx = (ww / 2) / abs(dx) if dx else 1e9
        sy = (hh / 2) / abs(dy) if dy else 1e9
        s = min(sx, sy)
        return cx + dx * s, cy + dy * s

    for a, b, label in edges:
        ax, ay = center(a)
        bx, by = center(b)
        x1, y1 = edge_point(a, bx, by)
        x2, y2 = edge_point(b, ax, ay)
        out.append(f'<line x1="{x1:.0f}" y1="{y1:.0f}" x2="{x2:.0f}" y2="{y2:.0f}" stroke="#52606d" stroke-width="1.4" marker-end="url(#ar)"/>')
        if label:
            mx, my = (x1 + x2) / 2, (y1 + y2) / 2
            out.append(f'<text x="{mx:.0f}" y="{my - 3:.0f}" font-size="10" fill="#323f4b" text-anchor="middle" paint-order="stroke" stroke="#fff" stroke-width="3">{E(label)}</text>')
    for n, (x, y, ww, hh, label, sub, *rest) in nodes.items():
        fill = rest[0] if rest else "#e6edf7"
        out.append(f'<rect x="{x}" y="{y}" width="{ww}" height="{hh}" rx="6" fill="{fill}" stroke="#7b8794"/>')
        if sub:
            out.append(f'<text x="{x + ww / 2}" y="{y + hh / 2 - 3}" font-size="12" font-weight="bold" fill="#1f2933" text-anchor="middle">{E(label)}</text>')
            out.append(f'<text x="{x + ww / 2}" y="{y + hh / 2 + 12}" font-size="9.5" fill="#52606d" text-anchor="middle">{E(sub)}</text>')
        else:
            out.append(f'<text x="{x + ww / 2}" y="{y + hh / 2 + 4}" font-size="12" font-weight="bold" fill="#1f2933" text-anchor="middle">{E(label)}</text>')
    out.append("</svg>")
    return "".join(out)


def write(path, spec):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(spec, f, ensure_ascii=False, indent=1)
    print("wrote", path)
