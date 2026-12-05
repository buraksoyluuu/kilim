"""21–60. bölümleri hedef zorluk pencerelerine göre yeniden üretir (eleştiri: 21'den sonra eğri sert, 'kolay' etiketli
bölümlerde ajan %3 kazanıyordu). Her yuva, tier'ına (tier_levels.tier_for) göre bir ajan-kazanma penceresine üretilir:
  kolay ≥ 0.24 · normal 0.16–0.26 · zor 0.08–0.16 · patron 0.05–0.10 · aşırı 0.02–0.05 · ultra 0.01–0.04
İnsan ilk deneme ≈ ajan × 2,5 + 0,30 (Spec 3 kalibrasyonu) → kolay ≥ %90, normal ~%75, zor ~%55, patron ~%45.
Kullanım: python Tools/rebalance_levels.py 21 60   (sonra recolor_levels.py, tier_levels.py, validate_levels.py)"""
import json, multiprocessing as mp, os, random, sys, time
sys.path.insert(0, os.path.dirname(__file__))
import kilim_solver
from kilim_solver import gen_mix, gen_rect, player_rollouts, solve_fast, solution_path
from gen_regions import silhouettes
from tier_levels import tier_for

WINDOW = {'easy': (0.24, 0.60), 'normal': (0.16, 0.26), 'hard': (0.08, 0.16), 'boss': (0.05, 0.10),
          'extreme': (0.02, 0.05), 'ultra': (0.01, 0.04)}
# tier → (tahta boyutu seçenekleri, renk sayısı, kuyruk karışıklığı): kolay bölümler küçük tahta, sıralı kuyruk
SHAPE = {'easy': ((6,), 3, 0.3), 'normal': ((6,), 4, 0.8), 'hard': ((6, 7), 4, 1.6), 'boss': ((7,), 4, 2.2),
         'extreme': ((7,), 4, 2.6), 'ultra': ((7,), 4, 2.8)}


def make(level_id, k=120, max_att=400):
    tier = tier_for(level_id)
    lo, hi = WINDOW[tier]
    sizes, ncol, jit = SHAPE[tier]
    region = (level_id - 1) // 20 + 1
    if region >= 4:   # ileri bölgeler: tahta büyür (çeşitlilik), pencere aynı kalır
        sizes = {'easy': (6, 7), 'normal': (7,), 'hard': (7,), 'boss': (7, 8), 'extreme': (7, 8), 'ultra': (8,)}[tier]
        ncol = 4 if tier == 'easy' else 5
    rng = random.Random(20261205 + level_id * 7919)
    best, best_d = None, 9.0
    for att in range(max_att):
        size = rng.choice(sizes)
        if region == 3 and tier == 'easy':
            size = 6
        blocked = rng.choice(silhouettes(size))
        lv = gen_rect(size, blocked, ncol, rng) if att % 3 == 0 else gen_mix(size, blocked, ncol, rng, 0.45)
        if not lv or len(lv['queue']) < 5:
            continue
        lv['queue'].sort(key=lambda q: q.get('_at', 0) + rng.uniform(0, size * jit))
        if not solve_fast(lv, perfect=True, limit=300_000):
            continue
        wr = player_rollouts(lv, 40, rng=random.Random(att))
        if lo - 0.08 <= wr <= hi + 0.08:
            wr = player_rollouts(lv, k, rng=random.Random(att + 1))   # pencereye yakınsa daha hassas ölç
        d = 0.0 if lo <= wr <= hi else min(abs(wr - lo), abs(wr - hi))
        if d < best_d and wr > 0:
            best, best_d = (lv, wr), d
        if d == 0.0:
            break
    if best is None:
        return None
    lv, wr = best
    path = solution_path(lv, perfect=True)
    if not path:
        return None
    for q in lv['queue']:
        q.pop('_at', None)
    tot = sum(len(p['shape']) for p in lv['queue'])
    lv.update(id=level_id, region=region, pieces=len(lv['queue']), cells=tot, playerWinRate=round(wr, 2),
              perfectPossible=True, stars={'2': int(tot * 0.6 + 0.999), '3': tot}, boss=tier in ('boss', 'ultra'),
              tutorial=False, solution=[[qi, cells] for qi, cells in path])
    return lv


def work(level_id):
    t0 = time.time()
    return level_id, make(level_id), time.time() - t0


def main(a, b):
    out = {}
    with mp.Pool(max(1, os.cpu_count())) as pool:
        for level_id, lv, sec in pool.imap_unordered(work, range(a, b + 1)):
            if lv is None:
                print(f'FAIL {level_id}', flush=True); continue
            out[level_id] = lv
            lo, hi = WINDOW[tier_for(level_id)]
            ok = 'ok ' if lo <= lv['playerWinRate'] <= hi else 'YAKIN'
            print(f'{level_id:4} {tier_for(level_id):<7} size {lv["size"]} pcs {lv["pieces"]:2} wr {lv["playerWinRate"]:.2f} {ok} {sec:5.1f}s', flush=True)
    for region in sorted({(i - 1) // 20 + 1 for i in out}):
        path = os.path.join('Data', 'levels', f'region{region}.json')
        cur = {l['id']: l for l in json.load(open(path))}
        for i, lv in out.items():
            if (i - 1) // 20 + 1 == region:
                cur[i] = lv
        json.dump([cur[k] for k in sorted(cur)], open(path, 'w'), ensure_ascii=False)
    print('yazıldı:', len(out))


if __name__ == '__main__':
    kilim_solver.TRAY = 4
    main(int(sys.argv[1]), int(sys.argv[2]))
