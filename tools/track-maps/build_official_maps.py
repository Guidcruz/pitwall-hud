"""
Mapas oficiais das pistas do iRacing para o Mapa da pista (docs/04 §8): baixa o desenho de cada configuração e o
converte para o formato do app (200 pontos igualmente espaçados na volta, começando na linha de chegada, no sentido
da corrida). Roda à mão, de vez em quando; o resultado vai embutido no app.

Fontes:
  - Caminho de pasta de cada configuração: página oficial do suporte do iRacing
    ("Filepath for active iRacing tracks", support.iracing.com/support/solutions/articles/31000176962).
  - ID de cada configuração: a lista de pistas (id, nome, configuração) que espelha os dados do iRacing; salve o
    arquivo de pistas como texto (ex.: o "tracks-*.js" do racingplanner.com).
  - Desenho: members-assets.iracing.com/public/track-maps/tracks_<pasta>/<id>-<caminho>/{active,start-finish}.svg

Uso: python build_official_maps.py <página do suporte .html> <lista de pistas .js> <pasta de cache> <saída .json.gz>

Cada pista é validada: a linha central precisa ficar dentro da faixa desenhada. A que não passa fica de fora (no app,
o traçado dela continua sendo gerado na primeira volta).
"""
import gzip
import html
import json
import math
import os
import re
import sys
import time
import unicodedata
import urllib.request

POINTS = 200
BASE = "https://members-assets.iracing.com/public/track-maps/"


# ---------------------------------------------------------------- lista de pistas

def norm(text):
    text = re.sub(r"\([^)]*\)", " ", html.unescape(text))
    text = unicodedata.normalize("NFKD", text).encode("ascii", "ignore").decode().lower()
    return re.sub(r"[^a-z0-9]+", " ", text).strip()


def slug(text):
    """Igual ao TrackMap.KeyFor do app: minúsculas, só letras e números separados por hífen."""
    out = "".join(c if c.isalnum() else "-" for c in text.lower())
    return "-".join(p for p in out.split("-") if p) or "track"


def track_list(support_html, tracks_js):
    page = open(support_html, encoding="utf-8", errors="replace").read()
    rows = []
    for tr in re.findall(r"<tr[^>]*>(.*?)</tr>", page, re.S):
        cells = [html.unescape(re.sub(r"<[^>]+>", "", c)).strip() for c in re.findall(r"<td[^>]*>(.*?)</td>", tr, re.S)]
        if len(cells) >= 2 and cells[1].startswith("\\") and cells[1].count("\\") >= 2:
            rows.append((cells[0], cells[1].strip("\\").replace("\\", "/")))
    js = open(tracks_js, encoding="utf-8").read()
    by_name = {}
    for tid, name, config in re.findall(r"\{id:(\d+),name:`([^`]*)`,config:`([^`]*)`", js):
        name, config = html.unescape(name), html.unescape(config)
        by_name.setdefault(norm(f"{name} {config}"), []).append((int(tid), name, config))
    tracks = []
    for label, path in rows:
        hits = by_name.get(norm(label.replace(" - ", " ")))
        if not hits:
            continue
        for tid, name, config in hits:
            parts = path.split("/")
            url = f"{BASE}tracks_{'_'.join(parts[:-1])}/{tid}-{'-'.join(parts)}/"
            tracks.append({"id": tid, "name": name, "config": config, "path": path, "url": url})
    return tracks


# ---------------------------------------------------------------- SVG

def tokens(d):
    for m in re.finditer(r"[A-Za-z]|-?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?", d):
        yield m.group(0)


def arc(x1, y1, rx, ry, phi, fa, fs, x2, y2, n=16):
    """Arco elíptico do SVG em pontos (conversão de ponto final para centro, SVG 1.1 F.6.5)."""
    if rx == 0 or ry == 0:
        return [(x2, y2)]
    phi = math.radians(phi)
    c, s = math.cos(phi), math.sin(phi)
    dx, dy = (x1 - x2) / 2, (y1 - y2) / 2
    x1p, y1p = c * dx + s * dy, -s * dx + c * dy
    rx, ry = abs(rx), abs(ry)
    lam = x1p ** 2 / rx ** 2 + y1p ** 2 / ry ** 2
    if lam > 1:
        rx, ry = rx * math.sqrt(lam), ry * math.sqrt(lam)
    num = rx ** 2 * ry ** 2 - rx ** 2 * y1p ** 2 - ry ** 2 * x1p ** 2
    den = rx ** 2 * y1p ** 2 + ry ** 2 * x1p ** 2
    coef = math.sqrt(max(0.0, num / den)) if den else 0.0
    if fa == fs:
        coef = -coef
    cxp, cyp = coef * rx * y1p / ry, -coef * ry * x1p / rx
    cx, cy = c * cxp - s * cyp + (x1 + x2) / 2, s * cxp + c * cyp + (y1 + y2) / 2

    def ang(ux, uy, vx, vy):
        return math.atan2(ux * vy - uy * vx, ux * vx + uy * vy)
    t1 = ang(1, 0, (x1p - cxp) / rx, (y1p - cyp) / ry)
    dt = ang((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry)
    if not fs and dt > 0:
        dt -= 2 * math.pi
    elif fs and dt < 0:
        dt += 2 * math.pi
    return [(cx + rx * math.cos(t1 + dt * i / n) * c - ry * math.sin(t1 + dt * i / n) * s,
             cy + rx * math.cos(t1 + dt * i / n) * s + ry * math.sin(t1 + dt * i / n) * c) for i in range(1, n + 1)]


def bezier(p0, p1, p2, p3, n=12):
    return [((1 - t) ** 3 * p0[0] + 3 * (1 - t) ** 2 * t * p1[0] + 3 * (1 - t) * t ** 2 * p2[0] + t ** 3 * p3[0],
             (1 - t) ** 3 * p0[1] + 3 * (1 - t) ** 2 * t * p1[1] + 3 * (1 - t) * t ** 2 * p2[1] + t ** 3 * p3[1])
            for t in (k / n for k in range(1, n + 1))]


def subpaths(d):
    """Caminho do SVG (M L H V C S Q T A Z, absolutos e relativos) → lista de polilinhas."""
    toks = list(tokens(d))
    i, cmd = 0, None
    x = y = sx = sy = 0.0
    lc = None
    out, cur = [], []

    def num():
        nonlocal i
        v = float(toks[i])
        i += 1
        return v
    while i < len(toks):
        if re.match(r"[A-Za-z]", toks[i]):
            cmd = toks[i]
            i += 1
            if cmd in "Zz":
                if cur:
                    out.append(cur)
                cur, (x, y), lc = [], (sx, sy), None
                continue
        rel, up = cmd.islower(), cmd.upper()
        ox, oy = (x, y) if rel else (0.0, 0.0)
        if up == "M":
            if cur:
                out.append(cur)
            x, y = num() + ox, num() + oy
            sx, sy, cur, lc = x, y, [(x, y)], None
            cmd = "l" if rel else "L"
        elif up == "L":
            x, y = num() + ox, num() + oy
            cur.append((x, y)); lc = None
        elif up == "H":
            x = num() + (x if rel else 0.0)
            cur.append((x, y)); lc = None
        elif up == "V":
            y = num() + (y if rel else 0.0)
            cur.append((x, y)); lc = None
        elif up == "C":
            x1, y1, x2, y2, xe, ye = num() + ox, num() + oy, num() + ox, num() + oy, num() + ox, num() + oy
            cur += bezier((x, y), (x1, y1), (x2, y2), (xe, ye)); lc, (x, y) = (x2, y2), (xe, ye)
        elif up == "S":
            x1, y1 = (2 * x - lc[0], 2 * y - lc[1]) if lc else (x, y)
            x2, y2, xe, ye = num() + ox, num() + oy, num() + ox, num() + oy
            cur += bezier((x, y), (x1, y1), (x2, y2), (xe, ye)); lc, (x, y) = (x2, y2), (xe, ye)
        elif up == "Q":
            qx, qy, xe, ye = num() + ox, num() + oy, num() + ox, num() + oy
            cur += bezier((x, y), (x + 2 / 3 * (qx - x), y + 2 / 3 * (qy - y)),
                          (xe + 2 / 3 * (qx - xe), ye + 2 / 3 * (qy - ye)), (xe, ye))
            lc, (x, y) = (qx, qy), (xe, ye)
        elif up == "T":
            qx, qy = (2 * x - lc[0], 2 * y - lc[1]) if lc else (x, y)
            xe, ye = num() + ox, num() + oy
            cur += bezier((x, y), (x + 2 / 3 * (qx - x), y + 2 / 3 * (qy - y)),
                          (xe + 2 / 3 * (qx - xe), ye + 2 / 3 * (qy - ye)), (xe, ye))
            lc, (x, y) = (qx, qy), (xe, ye)
        elif up == "A":
            rx, ry, phi, fa, fs, xe, ye = num(), num(), num(), num(), num(), num() + ox, num() + oy
            cur += arc(x, y, rx, ry, phi, int(fa), int(fs), xe, ye); (x, y), lc = (xe, ye), None
        else:
            raise ValueError("comando " + cmd)
    if cur:
        out.append(cur)
    return out


NUMBER = r"-?\d*\.?\d+(?:[eE][-+]?\d+)?"


def attr(attrs, name, default=None):
    m = re.search(r'(?:^|\s)' + name + r'="([^"]*)"', attrs)
    return m.group(1) if m else default


def plain_shapes(svg_text):
    """Polilinhas de todos os <path>, <polygon>, <polyline> e <rect> do trecho."""
    result = []
    for d in re.findall(r'<path[^>]*\sd="([^"]+)"', svg_text):
        result += subpaths(d)
    for pts in re.findall(r'<poly(?:gon|line)[^>]*\spoints="([^"]+)"', svg_text):
        nums = [float(v) for v in re.findall(NUMBER, pts)]
        result.append(list(zip(nums[0::2], nums[1::2])))
    for attrs in re.findall(r"<rect([^>]*)>", svg_text):
        w, h = attr(attrs, "width"), attr(attrs, "height")
        if w and h:
            x0, y0, w, h = float(attr(attrs, "x", 0)), float(attr(attrs, "y", 0)), float(w), float(h)
            result.append([(x0, y0), (x0 + w, y0), (x0 + w, y0 + h), (x0, y0 + h)])
    return [s for s in result if len(s) >= 2]


def matrix(transform):
    """Lista de transformações do SVG (translate, rotate, scale, matrix) → matriz (a, b, c, d, e, f)."""
    m = (1.0, 0.0, 0.0, 1.0, 0.0, 0.0)

    def mul(p, q):
        return (p[0] * q[0] + p[2] * q[1], p[1] * q[0] + p[3] * q[1], p[0] * q[2] + p[2] * q[3],
                p[1] * q[2] + p[3] * q[3], p[0] * q[4] + p[2] * q[5] + p[4], p[1] * q[4] + p[3] * q[5] + p[5])
    for name, args in re.findall(r"(\w+)\s*\(([^)]*)\)", transform or ""):
        v = [float(x) for x in re.findall(NUMBER, args)]
        if name == "translate":
            q = (1, 0, 0, 1, v[0], v[1] if len(v) > 1 else 0)
        elif name == "scale":
            q = (v[0], 0, 0, v[1] if len(v) > 1 else v[0], 0, 0)
        elif name == "rotate":
            a = math.radians(v[0])
            q = (math.cos(a), math.sin(a), -math.sin(a), math.cos(a), 0, 0)
            if len(v) == 3:
                q = mul(mul((1, 0, 0, 1, v[1], v[2]), q), (1, 0, 0, 1, -v[1], -v[2]))
        elif name == "matrix" and len(v) >= 6:
            q = tuple(v[:6])
        else:
            continue
        m = mul(m, q)
    return m


def apply(m, pts):
    return [(m[0] * x + m[2] * y + m[4], m[1] * x + m[3] * y + m[5]) for x, y in pts]


def shapes(svg_text):
    """Polilinhas do arquivo, incluindo símbolos posicionados com <use> (linha de chegada e seta em alguns mapas)."""
    symbols = {}
    for attrs, body in re.findall(r"<symbol([^>]*)>(.*?)</symbol>", svg_text, re.S):
        vb = [float(v) for v in re.findall(NUMBER, attr(attrs, "viewBox", ""))]
        symbols[attr(attrs, "id")] = (vb if len(vb) == 4 else None, plain_shapes(body))
    outside = re.sub(r"<symbol.*?</symbol>", "", svg_text, flags=re.S)
    result = plain_shapes(outside)
    for use in re.findall(r"<use([^>]*)>", outside):
        ref = re.search(r'href="#([^"]+)"', use)
        if not ref or ref.group(1) not in symbols:
            continue
        vb, parts = symbols[ref.group(1)]
        sx = float(attr(use, "width", vb[2] if vb else 1)) / vb[2] if vb and vb[2] else 1
        sy = float(attr(use, "height", vb[3] if vb else 1)) / vb[3] if vb and vb[3] else 1
        x, y = float(attr(use, "x", 0)), float(attr(use, "y", 0))
        m = matrix(attr(use, "transform", ""))
        for part in parts:
            local = [((px - (vb[0] if vb else 0)) * sx + x, (py - (vb[1] if vb else 0)) * sy + y) for px, py in part]
            result.append(apply(m, local))
    return result


def turn_labels(svg_text):
    """Números das curvas ("1", "2"…) e onde estão escritos."""
    labels = {}
    for attrs, text in re.findall(r"<text([^>]*)>(.*?)</text>", svg_text, re.S):
        text = re.sub(r"<[^>]+>", "", text).strip()
        if text.isdigit():
            point = (float(attr(attrs, "x", 0)), float(attr(attrs, "y", 0)))
            labels.setdefault(int(text), apply(matrix(attr(attrs, "transform", "")), [point])[0])
    return labels


def direction_by_turns(order, labels):
    """
    Sentido da corrida pelas curvas: a partir da linha de chegada, a curva 1 vem antes da 2, que vem antes da 3…
    Verdadeiro se for o sentido de "order"; nulo sem curvas suficientes.
    """
    if len(labels) < 3:
        return None
    n = len(order)
    idx = {k: min(range(n), key=lambda i: math.dist(order[i], p)) for k, p in labels.items()}
    nums = sorted(idx)
    ahead = sum(1 for a, b in zip(nums, nums[1:]) if 0 < (idx[b] - idx[a]) % n < n / 2)
    behind = sum(1 for a, b in zip(nums, nums[1:]) if 0 < (idx[a] - idx[b]) % n < n / 2)
    if ahead == behind:
        return None
    return ahead > behind


# ---------------------------------------------------------------- geometria

def area(poly):
    return abs(sum(poly[k][0] * poly[k - 1][1] - poly[k - 1][0] * poly[k][1] for k in range(len(poly)))) / 2


def length(poly, closed=True):
    pts = poly + ([poly[0]] if closed else [])
    return sum(math.dist(pts[k], pts[k + 1]) for k in range(len(pts) - 1))


def resample(poly, n, closed=True):
    pts = poly + ([poly[0]] if closed else [])
    seg = [math.dist(pts[k], pts[k + 1]) for k in range(len(pts) - 1)]
    total = sum(seg)
    res, k, acc = [], 0, 0.0
    for j in range(n):
        target = total * j / n
        while k < len(seg) - 1 and acc + seg[k] < target:
            acc += seg[k]
            k += 1
        t = (target - acc) / seg[k] if seg[k] else 0.0
        a, b = pts[k], pts[k + 1]
        res.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return res


def inside(p, poly):
    x, y, hit = p[0], p[1], False
    for k in range(len(poly)):
        (x1, y1), (x2, y2) = poly[k - 1], poly[k]
        if (y1 > y) != (y2 > y) and x < (x2 - x1) * (y - y1) / (y2 - y1) + x1:
            hit = not hit
    return hit


def centerline(outer, inner, n=1200):
    """
    Meio da faixa: anda pelas duas bordas na mesma ordem (cada ponto de fora casa com o de dentro mais próximo numa
    janela em volta do esperado), para não pular para um trecho vizinho em grampos e chicanes.
    """
    o = resample(outer, n)
    m = n * 2
    inn = resample(inner, m)
    j0 = min(range(m), key=lambda j: math.dist(o[0], inn[j]))
    # Sentido da borda de dentro em relação à de fora.
    ahead = min(range(m), key=lambda j: math.dist(o[n // 50], inn[j]))
    step = 1 if (ahead - j0) % m < m / 2 else -1
    window = m // 12
    mid, j = [], j0
    for i in range(n):
        expect = (j0 + step * round(i * m / n)) % m
        cand = [(expect + d) % m for d in range(-window, window + 1)]
        j = min(cand, key=lambda c: math.dist(o[i], inn[c]))
        mid.append(((o[i][0] + inn[j][0]) / 2, (o[i][1] + inn[j][1]) / 2))
    return mid


def convert(active_svg, sf_svg, turns_svg=""):
    rings = sorted((s for s in shapes(active_svg) if len(s) > 10), key=area, reverse=True)
    if len(rings) < 2:
        raise ValueError("sem as duas bordas da pista")
    outer, inner = rings[0], rings[1]
    mid = centerline(outer, inner)
    # Validação: o meio tem que estar dentro da faixa (dentro da borda de fora e fora da de dentro).
    bad = sum(1 for p in mid if not inside(p, outer) or inside(p, inner))
    if bad > len(mid) * 0.01:
        raise ValueError(f"linha central fora da faixa em {bad} de {len(mid)} pontos")
    # Linha de chegada (a barrinha) e seta (a peça mais larga); alguns mapas não têm seta.
    pieces = sorted(shapes(sf_svg), key=lambda p: (max(q[0] for q in p) - min(q[0] for q in p)) * (max(q[1] for q in p) - min(q[1] for q in p)), reverse=True)
    if not pieces:
        raise ValueError("sem linha de chegada")
    arrow, line = (pieces[0], pieces[1]) if len(pieces) > 1 else (None, pieces[0])
    lc = (sum(p[0] for p in line) / len(line), sum(p[1] for p in line) / len(line))
    k0 = min(range(len(mid)), key=lambda k: math.dist(mid[k], lc))
    if math.dist(mid[k0], lc) > 60:
        raise ValueError("linha de chegada longe do traçado")
    order = mid[k0:] + mid[:k0]
    # Sentido: pelas curvas numeradas (1, 2, 3… depois da largada); a seta só se não houver números, porque cada
    # arquivo desenha a seta de um jeito (a ponta às vezes é o primeiro ponto, às vezes o último).
    forward = direction_by_turns(order, turn_labels(turns_svg))
    if forward is None:
        if arrow is None:
            raise ValueError("sem seta nem curvas numeradas")
        tip = max(arrow, key=lambda p: math.dist(p, arrow[0]))
        direction = (tip[0] - arrow[0][0], tip[1] - arrow[0][1])
        forward = (order[5][0] - order[0][0]) * direction[0] + (order[5][1] - order[0][1]) * direction[1] > 0
    if not forward:
        order = [order[0]] + order[1:][::-1]
    pts = resample(order, POINTS)
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    span = max(max(xs) - min(xs), max(ys) - min(ys))
    height = (max(ys) - min(ys)) / span
    # Formato do app: x para a direita, y para cima, normalizado pelo maior lado (fica como o mapa do iRacing).
    return [[round((p[0] - min(xs)) / span, 5), round(height - (p[1] - min(ys)) / span, 5)] for p in pts]


# ---------------------------------------------------------------- principal

def fetch(url, path):
    if os.path.exists(path):
        return open(path, encoding="utf-8").read()
    try:
        with urllib.request.urlopen(url, timeout=20) as r:
            text = r.read().decode("utf-8", errors="replace")
    except Exception:
        text = ""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, "w", encoding="utf-8").write(text)
    time.sleep(0.15)  # sem pressa: são arquivos pequenos de um servidor público
    return text


def main(support_html, tracks_js, cache, out):
    tracks = track_list(support_html, tracks_js)
    maps, failed, missing = {}, [], 0
    for t in tracks:
        if t["id"] in maps:
            continue
        leaf = t["url"].rstrip("/").split("/")[-1]
        active = fetch(t["url"] + "active.svg", os.path.join(cache, leaf, "active.svg"))
        sf = fetch(t["url"] + "start-finish.svg", os.path.join(cache, leaf, "start-finish.svg"))
        turns = fetch(t["url"] + "turns.svg", os.path.join(cache, leaf, "turns.svg"))
        if "<svg" not in active or "<svg" not in sf:
            missing += 1
            continue
        try:
            line = convert(active, sf, turns if "<svg" in turns else "")
        except Exception as ex:
            failed.append((t["name"], t["config"], str(ex)))
            continue
        maps[t["id"]] = {"id": t["id"], "key": slug(f"{t['name']} {t['config']}".strip()), "line": line}
    print(f"configurações: {len(tracks)} · mapas: {len(maps)} · sem desenho: {missing} · reprovadas: {len(failed)}")
    for f in failed:
        print("   reprovada:", f)
    data = {"schemaVersion": 1, "points": POINTS, "maps": sorted(maps.values(), key=lambda m: m["id"])}
    with gzip.open(out, "wt", encoding="utf-8") as f:
        json.dump(data, f, separators=(",", ":"))
    print("salvo:", out, os.path.getsize(out), "bytes")


if __name__ == "__main__":
    main(*sys.argv[1:5])
