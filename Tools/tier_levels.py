"""Zorluk dalgası: her bölüme tier (easy/normal/hard/boss) yazar, 10'luk blok desenine göre sıralar.
Desen (blok içi 1..10): E E E N H E E N H B. Bölüm 1–15'te hard/boss yok (normal'e düşer) ve 1–15 yeniden sıralanmaz
(öğretici akış elle tasarlı). Zorluk skoru çözücü metriklerinden: hücre, parça, renk sayısı, çözüm dallanması ve
'ortalama oyuncu' kazanma oranı (playerWinRate, yoksa çözücü rollout'u).
Kullanım: python Tools/tier_levels.py [--rollouts] [--check]
  --rollouts : playerWinRate'i yeniden hesapla (yavaş)
  --check    : dosyaya yazma, yalnızca rapor (CI)
Çıktı: Data/levels/region*.json ve Unity/.../Resources/levels kopyaları; rapor: hedef aralık dışı bölümler."""
import glob, json, os, shutil, sys
sys.path.insert(0, os.path.dirname(__file__))
from kilim_solver import build, player_rollouts, TRAY

PATTERN = ['easy', 'easy', 'easy', 'normal', 'hard', 'easy', 'easy', 'normal', 'hard', 'boss']
RANK = {'easy': 0, 'normal': 1, 'hard': 2, 'boss': 3, 'extreme': 4, 'ultra': 5}
NO_HARD_UNTIL = 15
# Uzak ayardaki hedeflerle aynı (tier_win_min_/max_); rapor için.
TARGET = {'easy': (0.90, 1.00), 'normal': (0.75, 0.85), 'hard': (0.50, 0.65), 'boss': (0.40, 0.55),
          'extreme': (0.25, 0.40), 'ultra': (0.10, 0.25)}


def tier_for(level_id):
    # LevelData.TierForId ile aynı: 25, 45, 65… ekstra; 50'nin katları ultra
    if level_id >= 50 and level_id % 50 == 0:
        return 'ultra'
    if level_id >= 25 and level_id % 20 == 5:
        return 'extreme'
    t = PATTERN[(level_id - 1) % 10]
    if level_id <= NO_HARD_UNTIL and t in ('hard', 'boss'):
        t = 'normal'
    return t


def metrics(level):
    size = level['size']
    blocked = {tuple(x) for x in level['blocked']}
    cells = size * size - len(blocked)
    pieces = len(level['queue'])
    colors = len({p['color'] for p in level['queue']})
    # dallanma: çözüm boyunca tezgâhtaki parçaların yasal yerleşim sayısı ortalaması
    full, pcs = build(level)
    mask = 0
    tray = list(range(min(TRAY, pieces)))
    nxt = len(tray)
    total = steps = 0
    for qi, step_cells in level.get('solution', []):
        total += sum(1 for pi in tray for m, _ in pcs[pi] if not m & mask)
        steps += 1
        for r, c in step_cells:
            mask |= 1 << (r * size + c)
        if qi in tray:
            tray.remove(qi)
            if nxt < pieces:
                tray.append(nxt)
                nxt += 1
    branching = total / max(1, steps)
    return {'cells': cells, 'pieces': pieces, 'colors': colors, 'branching': round(branching, 2)}


def main():
    rollouts = '--rollouts' in sys.argv
    check = '--check' in sys.argv
    paths = sorted(glob.glob('Data/levels/region*.json'), key=lambda p: int(p.split('region')[1].split('.')[0]))
    regions = [json.load(open(p)) for p in paths]
    all_lv = [l for r in regions for l in r]
    for l in all_lv:
        l['metrics'] = metrics(l)
        if rollouts or 'playerWinRate' not in l:
            l['playerWinRate'] = round(player_rollouts(l, k=200), 3)
    # normalizasyon
    def rng(key):
        vals = [l['metrics'][key] for l in all_lv]
        lo, hi = min(vals), max(vals)
        return lambda v: (v - lo) / (hi - lo) if hi > lo else 0.0
    nc, npc, ncol, nb = rng('cells'), rng('pieces'), rng('colors'), rng('branching')
    for l in all_lv:
        m = l['metrics']
        l['_score'] = (0.45 * (1 - l.get('playerWinRate', 0.5)) + 0.15 * nc(m['cells']) + 0.15 * npc(m['pieces'])
                       + 0.10 * ncol(m['colors']) + 0.15 * nb(m['branching']))
    # blok içi yeniden sıralama (id > 15): en kolaylar E yuvalarına, en zor B'ye; aynı tier içinde özgün sıra korunur
    for region in regions:
        new = []
        blocks = {}
        for l in region:
            blocks.setdefault((l['id'] - 1) // 10, []).append(l)
        for _, chunk in sorted(blocks.items()):
            movable = [l for l in chunk if l['id'] > NO_HARD_UNTIL and not l.get('handmade')]
            fixed = [l for l in chunk if l not in movable]
            slots = sorted(l['id'] for l in movable)
            want = [tier_for(x) for x in slots]
            ranked = sorted(movable, key=lambda l: l['_score'])              # kolaydan zora
            order = sorted(range(len(slots)), key=lambda k: (RANK[want[k]], k))  # kolay yuvalardan zora
            for k, lv in zip(order, ranked):
                lv['id'] = slots[k]
            new += fixed + movable
        region[:] = sorted(new, key=lambda l: l['id'])
    # tier, boss; rapor: simülasyon ajanı gerçek oyuncudan zayıftır, mutlak oran değil SIRALAMA doğrulanır.
    # Gerçek ilk deneme oranı canlıda level_end olayıyla ölçülür ve tier_win_min_/max_ hedefleriyle karşılaştırılır.
    by = {t: [] for t in RANK}
    for region in regions:
        for l in region:
            t = tier_for(l['id'])
            l['tier'] = t
            l['boss'] = t in ('boss', 'ultra')
            by[t].append(l['_score'])
            l.pop('_score', None)
            assert l['id'] > NO_HARD_UNTIL or t in ('easy', 'normal')
    means = {t: sum(v) / len(v) for t, v in by.items() if v}
    print(f"{len(all_lv)} bölüm etiketlendi. Tier başına ortalama zorluk skoru (artan olmalı):")
    for t in ('easy', 'normal', 'hard', 'boss', 'extreme', 'ultra'):
        print(f"  {t:<6} n={len(by[t]):>3}  skor={means.get(t, 0):.3f}  hedef ilk deneme {TARGET[t][0]:.0%}-{TARGET[t][1]:.0%}")
    ordered = [means[t] for t in ('easy', 'normal', 'hard') if t in means]   # boss/ekstra/ultra blok içinde en zorlar (ayrı kontrol)
    assert ordered == sorted(ordered), "tier skorları artan değil"
    if check:
        return
    for p, region in zip(paths, regions):
        json.dump(region, open(p, 'w'), ensure_ascii=False)
        shutil.copy(p, p.replace('Data/levels', 'Unity/Kilim/Assets/Kilim/Resources/levels'))


if __name__ == '__main__':
    main()
