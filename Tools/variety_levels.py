"""Parça şekli çeşitliliği + sürpriz bölümler (geri bildirim B3).

Kural (Burak, 12.12.2026):
- 1–25. bölüm DOKUNULMAZ.
- 26+ normal bölümler: kayıtlı 3★ çözümdeki komşu, aynı renkli iki parça birleştirilip farklı iki parçaya yeniden
  kesilir (L, T, Z/S, V, P, U, artı...). Tahta, desen, hücre sayısı aynı; yalnızca parçaların biçimi değişir.
- Her 10 bölümde bir (35, 45, …, 155) "Sürpriz Desen": parçaların çoğu yeni biçimde + bir sürpriz
  (gold: altın ilmek, giant: 6 hücrelik dev parça, hole: motif biçiminde boşluklu tabla, shapes: yalnız şekil şöleni)
  ve görsel palet (yalnız çerçeve/sahne; parça renkleri ve kurallar aynı).

Güvenceler (mekanik bozulmaz):
- Her aday çözücüyle doğrulanır: çözülebilir, 3★ mümkün, kayıtlı 3★ çözüm yolu yeniden çıkarılır.
- Zorluk korunur: aynı "ortalama oyuncu" ajanıyla kazanma oranı eskisinin [-0.05, +0.12] aralığında kalmalı.
- Uymayan aday atılır; hiçbiri uymazsa bölüm olduğu gibi kalır.

Kullanım: python Tools/variety_levels.py            → Data/levels ve Unity kopyası güncellenir
          python Tools/variety_levels.py --dry      → yalnız rapor
"""
import json
import multiprocessing as mp
import os
import random
import shutil
import sys

sys.path.insert(0, os.path.dirname(__file__))
import kilim_solver  # noqa: E402
from kilim_solver import norm, rotations, solve_fast, solution_path, player_rollouts, gen_mix, COLORS  # noqa: E402

ROOT = os.path.join(os.path.dirname(__file__), '..')
DATA = os.path.join(ROOT, 'Data', 'levels')
UNITY = os.path.join(ROOT, 'Unity', 'Kilim', 'Assets', 'Kilim', 'Resources', 'levels')
FIRST = 26
MAXP = 6
PALETTES = ['bayram', 'kis', 'bahar', 'gece']
KINDS = ['shapes', 'gold', 'giant', 'hole']


def canon(cells):
    return min(rotations(norm(cells)))


BASIC = {canon([(0, 0), (0, 1)]), canon([(0, 0), (0, 1), (0, 2)]), canon([(0, 0), (0, 1), (0, 2), (0, 3)]),
         canon([(0, 0), (0, 1), (1, 0), (1, 1)]), canon([(0, 0), (0, 1), (0, 2), (1, 0), (1, 1), (1, 2)]),
         canon([(0, 0), (0, 1), (0, 2), (0, 3), (0, 4)])}


# 16.12 (Burak onayı): ilk 25'te merak için yalnız üç erken sürpriz; diğer erken bölümler yine dokunulmaz.
# 10 (hikâye) ve 20 (boss) ile çakışmasın diye 12, 17, 22.
EARLY = {12: ('shapes', 'bahar'), 17: ('gold', 'bayram'), 22: ('giant', 'kis')}


def is_surprise(lid):
    return lid in EARLY or (lid >= 35 and lid % 10 == 5)


def surprise_kind(lid):
    return EARLY[lid][0] if lid in EARLY else KINDS[((lid - 35) // 10) % len(KINDS)]


def surprise_palette(lid):
    return EARLY[lid][1] if lid in EARLY else PALETTES[((lid - 35) // 10) % len(PALETTES)]


def connected(cells):
    cells = set(cells)
    if not cells:
        return False
    st = [next(iter(cells))]
    seen = {st[0]}
    while st:
        r, c = st.pop()
        for n in ((r - 1, c), (r + 1, c), (r, c - 1), (r, c + 1)):
            if n in cells and n not in seen:
                seen.add(n)
                st.append(n)
    return len(seen) == len(cells)


def adjacent(a, b):
    sb = set(map(tuple, b))
    return any((r + dr, c + dc) in sb for r, c in a for dr, dc in ((1, 0), (-1, 0), (0, 1), (0, -1)))


def splits(union, rng, max_part):
    """Birleşimi iki bağlı parçaya ayırmanın yolları (her biri 2..max_part hücre)."""
    u = sorted(union)
    n = len(u)
    first = u[0]
    rest = u[1:]
    out = []
    for mask in range(1 << len(rest)):
        a = [first] + [rest[i] for i in range(len(rest)) if mask >> i & 1]
        if not (2 <= len(a) <= max_part and 2 <= n - len(a) <= max_part):
            continue
        b = [x for x in u if x not in set(a)]
        if connected(a) and connected(b):
            out.append((a, b))
    rng.shuffle(out)
    return out


def recut(pieces, rng, n_ops, max_part, giant=False):
    """pieces: [(pos, color, cells)] — kayıtlı çözüm parçaları. Komşu aynı renkli çiftleri yeniden keser."""
    pieces = [(p, col, [tuple(x) for x in cells]) for p, col, cells in pieces]
    done = 0
    tries = 0
    while done < n_ops and tries < n_ops * 30:
        tries += 1
        i = rng.randrange(len(pieces))
        pa, ca, a = pieces[i]
        cand = [j for j, (pb, cb, b) in enumerate(pieces) if j != i and cb == ca and adjacent(a, b) and len(a) + len(b) <= 2 * max_part]
        if not cand:
            continue
        j = rng.choice(cand)
        pb, cb, b = pieces[j]
        union = a + b
        if giant and len(union) == MAXP and canon(union) not in BASIC and connected(union):
            # Dev parça: birleşim tek parça kalır (6 hücre, düzensiz)
            new = [(min(pa, pb), ca, union)]
        else:
            if len(union) > 10:
                continue
            opts = [(x, y) for x, y in splits(union, rng, max_part)
                    if {canon(x), canon(y)} != {canon(a), canon(b)} and (canon(x) not in BASIC or canon(y) not in BASIC)]
            if not opts:
                continue
            x, y = opts[0]
            new = [(min(pa, pb), ca, x), (max(pa, pb), ca, y)]
        for k in sorted((i, j), reverse=True):
            pieces.pop(k)
        pieces.extend(new)
        done += 1
    return pieces, done


def level_from(lv, pieces):
    nl = json.loads(json.dumps(lv))
    pieces = sorted(pieces, key=lambda t: (t[0], min(t[2])))
    nl['queue'] = [{'shape': [list(x) for x in norm(cells)], 'color': col} for _, col, cells in pieces]
    for k in ('solution', 'gold', 'surprise'):
        nl.pop(k, None)
    return nl


def finalize(nl, wr):
    path = solution_path(nl, perfect=True)
    if not path:
        return None
    tot = sum(len(p['shape']) for p in nl['queue'])
    nl['solution'] = [[qi, cells] for qi, cells in path]
    nl['pieces'] = len(nl['queue'])
    nl['cells'] = tot
    nl['playerWinRate'] = round(wr, 2)
    if 'metrics' in nl:
        nl['metrics']['pieces'] = len(nl['queue'])
    return nl


def rate(lv, seed=1):
    return player_rollouts(lv, 120, rng=random.Random(seed))


def hole_blocked(size, rng):
    c = size // 2
    if size % 2 == 1:
        shapes = [{(c, c), (c - 1, c), (c + 1, c), (c, c - 1), (c, c + 1)},            # artı (haç motifi)
                  {(c - 1, c), (c + 1, c), (c, c - 1), (c, c + 1)},                       # elibelinde gözü
                  {(c, c), (c - 1, c - 1), (c - 1, c + 1), (c + 1, c - 1), (c + 1, c + 1)}]  # muska (köşegen)
    else:
        shapes = [{(c - 1, c - 1), (c - 1, c), (c, c - 1), (c, c)},
                  {(c - 1, c - 1), (c, c), (c - 2, c - 2) if c >= 2 else (0, 0), (c + 1, c + 1)}]
    corners = {(0, 0), (0, size - 1), (size - 1, 0), (size - 1, size - 1)}
    return rng.choice(shapes) | (corners if rng.random() < 0.5 else set())


def regenerate_hole(lv, old_wr, rng):
    """Motif biçimli boşluklu tabla: aynı boyut, renk sayısı ve zorluk penceresinde yeni bölüm üretir."""
    size = lv['size']
    ncol = len({c for row in lv['motif'] for c in row if c})
    best = None
    for att in range(160):
        blocked = hole_blocked(size, rng)
        nl = gen_mix(size, blocked, max(3, ncol), rng, 0.35)
        if not nl or len(nl['queue']) < 6:
            continue
        nl['queue'].sort(key=lambda q: q.get('_at', 0) + rng.uniform(0, size * 1.5))
        for q in nl['queue']:
            q.pop('_at', None)
        if not solve_fast(nl, perfect=True, limit=300_000):
            continue
        wr = rate(nl)
        d = abs(wr - old_wr)
        if best is None or d < best[0]:
            best = (d, nl, wr)
        if d <= 0.05:
            break
    if best is None or best[0] > 0.12:
        return None
    _, nl, wr = best
    out = json.loads(json.dumps(lv))
    for k in ('blocked', 'motif', 'queue'):
        out[k] = nl[k]
    tot = sum(len(p['shape']) for p in nl['queue'])
    out['stars'] = {'2': int(tot * 0.6 + 0.999), '3': tot}
    for k in ('solution', 'gold', 'surprise'):
        out.pop(k, None)
    return finalize(out, wr)


def gold_cells(nl, rng, n):
    cells = [tuple(c) for _, cs in nl['solution'] for c in cs]
    rng.shuffle(cells)
    picked = []
    for c in cells:
        if all(abs(c[0] - p[0]) + abs(c[1] - p[1]) >= 3 for p in picked):
            picked.append(c)
        if len(picked) >= n:
            break
    return [list(x) for x in sorted(picked)]


def work(lv):
    lid = lv['id']
    rng = random.Random(20261212 + lid * 104729)
    old_wr = rate(lv)
    sur = is_surprise(lid)
    kind = surprise_kind(lid) if sur else None
    best = None
    if kind == 'hole':
        nl = regenerate_hole(lv, old_wr, rng)
        if nl is not None:
            best = (nl, nl['playerWinRate'], 0)
    if best is None:
        n0 = len(lv['queue'])
        ops = (2 if lid in EARLY else max(3, n0 // 2)) if sur else rng.choice([1, 2, 2, 3])
        pieces = [(qi, lv['queue'][qi]['color'], cells) for qi, cells in lv['solution']]
        for att in range(40):
            cut, done = recut(pieces, rng, ops, MAXP if (sur and (lid not in EARLY or kind == 'giant')) else 5, giant=(kind == 'giant'))
            if done == 0:
                continue
            nl = level_from(lv, cut)
            if solve_fast(nl, perfect=True, limit=400_000) is not True:
                continue
            wr = rate(nl)
            lo = old_wr if lid in EARLY else max(old_wr - 0.05, old_wr * 0.75)   # erken sürpriz: zorlaşmasın
            if not (lo <= wr <= old_wr + 0.12) or (old_wr > 0 and wr <= 0):
                continue
            new_shapes = sum(1 for q in nl['queue'] if canon(q['shape']) not in BASIC)
            if kind == 'giant' and not any(len(q['shape']) == MAXP and canon(q['shape']) not in BASIC for q in nl['queue']):
                continue
            score = new_shapes
            if best is None or score > best[2]:
                best = (nl, wr, score)
            if not sur or att >= 12:
                break
        if best is not None:
            nl = finalize(best[0], best[1])
            best = (nl, best[1], best[2]) if nl else None
    if best is None:
        return lid, lv, old_wr, None, 'değişmedi'
    nl = best[0]
    if sur:
        nl['surprise'] = {'kind': kind, 'palette': surprise_palette(lid)}
        nl['gold'] = gold_cells(nl, rng, (3 if lid in EARLY else 4) if kind == 'gold' else 2)
    return lid, nl, old_wr, best[1], kind or 'normal'


def main(dry):
    kilim_solver.TRAY = 4
    files = sorted(f for f in os.listdir(DATA) if f.startswith('region'))
    all_lv = {f: json.load(open(os.path.join(DATA, f))) for f in files}
    early = '--early' in sys.argv
    todo = [lv for f in files for lv in all_lv[f] if (lv['id'] in EARLY if early else lv['id'] >= FIRST)]
    res = {}
    with mp.Pool(max(1, os.cpu_count())) as pool:
        for lid, nl, ow, nw, tag in pool.imap_unordered(work, todo):
            res[lid] = nl
            print(f'{lid:4} {tag:9} wr {ow:.2f} → {nw if nw is None else round(nw, 2)}  parça {len(nl["queue"])}', flush=True)
    if dry:
        return
    for f in files:
        out = [res.get(lv['id'], lv) for lv in all_lv[f]]
        json.dump(out, open(os.path.join(DATA, f), 'w'), ensure_ascii=False)
        shutil.copy(os.path.join(DATA, f), os.path.join(UNITY, f))


if __name__ == '__main__':
    main('--dry' in sys.argv)
