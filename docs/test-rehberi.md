# Kilim – Test rehberi (v0.5)

UAT listesi: https://claude.ai/artifact/Y4ZR74bJBTsPMHKu2u8dUR

## 1. Kurulum (ilk sefer, ~10 dk)
1. Unity Hub → **Add project from disk** → `Unity/Kilim` klasörü. Sürüm: Unity 6 LTS (6000.0.x).
2. **Edit › Project Settings › Player › Other Settings › Active Input Handling = Both** (UI olay sistemi eski giriş modülünü kullanıyor).
3. Herhangi bir sahneyi aç (varsayılan `SampleScene` yeterli) → **Play**. Oyun kendini kurar; sahneye bir şey eklemek gerekmez.
4. Game penceresinde çözünürlüğü dikey seç (ör. 1080×1920 veya iPhone 15).

Kaydı sıfırlamak için: Ayarlar › Verilerimi sil, ya da `Application.persistentDataPath/kilim_save.json` dosyasını sil.

## 2a. v0.5 — oyuncu geri bildirimi turu
| Alan | Değişiklik | Nasıl test edilir |
|---|---|---|
| Kayıp (H1, H2) | "Tezgâh doldu" kartı: önce elindeki güçlendiriciyle **kurtar** (internetsiz çalışır), sonra devam paketi, en altta her zaman **Yeniden başla / Ana menü**. Parçalar bitip boşluk kalırsa Tek İlmek'le tamamlanır. | Uçak modunda bir bölümü kilitle; kart açılmalı, Tek İlmek ile devam edebilmelisin. |
| Değiştir (H3) | Değiştir modunda yuvalar parlar, buton "Vazgeç" olur; değişen parça zıplayarak gelir. | Değiştir'e bas, parçaya dokun, kuyruğun sonuna gitmeli. |
| İçerik (H4) | 4 mekân × 20 görev: Nine'nin Evi → Bağ Evi → Yayla Evi → Kasaba Konağı. Her alanın eski/yeni görseli; görev yaptıkça renklenir. | Ev ekranında alan sekmeleri, görev sonrası renk geçişi ve konfeti. |
| Arayüz (H5) | Yıldız eşikleri çubuğun altında; kilitli güçlendiricide kilit + "Bölüm 6'da". Yeni font (Kilim Sans), kabartmalı butonlar, basma hissi, titreşim. | Bölüm 4 başlığı ile işaretler çakışmamalı. |
| Animasyon | Ekran geçişleri, tahta açılış dalgası, yerleşimde hücre zıplaması, eşleşmede altın parlama + "+N", ardışık tam eşleşmede övgü, yıldız eşiği kutlaması, kazanınca dokuma dalgası + konfeti, yıldızlar uçarak gelir, coin sayar. | |
| Tekrar oyna | Kazandın ekranında **Sonraki bölüm / Tekrar oyna / Ana menü**; **Harita**'dan her bitmiş bölüm tekrar oynanır (coin yarı, ilmek yalnızca yeni yıldız). | |
| Zorluk | 1–8 tam ipucu, 9–24 yalnızca şekil, 25+ boş tahta + desen kartı (sağ üst, dokununca büyür). Ayarlar › **Kolay mod** ipucunu hep açar. | Bölüm 9'da "Usta dokumacı" kartı çıkmalı. |
| Tanıtım | İlk açılışta 4 sayfalık hikâye (Ayarlar'dan yeniden izlenir); yaş seçimi kaydırmasız (on yıl → yıl). | Uygulamayı silip yeniden kur. |

## 2. Bu sürümde ne var
| Alan | Durum |
|---|---|
| Açılış → yaş kapısı → KVKK rızası → öğretici (Bölüm 1) | ✅ |
| Oyun: tahta, 4'lü tezgâh, sürükle-bırak, hayalet, mıknatıs, döndürme, desen çubuğu (2★/3★ işaretli), kalan parça | ✅ |
| Kazandın (yıldız, coin, kumbara, bayrak, sezon), coin ×2 | ✅ |
| Tezgâh doldu → devam merdiveni (900/1.900/2.900, reklamla 1 kez, paket fiyatı), Pes et, 3. kayıpta Geri Al hediyesi | ✅ |
| Güçlendiriciler (6/9/12'de açılır, 3 hediye, stok yoksa coin) | ✅ |
| Ana ekran, Ev restorasyonu (20 görev, stil seçimi), Mağaza, Kumbara, Sezon kartı, Günün Deseni (zen + takvim + sandık), Tezgâh Yarışı, Ayarlar | ✅ |
| Reklam kuralları (bölüm 12+, 2 bölüm/90 sn, kayıptan/ilk oturumdan/satın almadan 72 sa sonra yok, genç 3 bölüm) | ✅ |
| Gerçek reklam / IAP / UMP / ATT | ⚙️ Adaptörler hazır, define ile açılır (bkz. §4) |
| Sunucu: makbuz doğrulama, yarış eşleşmesi, sunucu saati, veri silme, bulut kayıt | ❌ Backend yok; yerel/simüle |
| Ses efektleri (13) + müzik döngüsü (48 sn) — koddan sentez, telifsiz | ✅ |
| Kilim görsel stili: desenli arka plan, kenar bandı, yuvarlak karolar, motif şekilleri, coin/ilmek/yıldız ikonları, Nine yer tutucu portresi, uygulama ikonu | ✅ (final illüstrasyon değil) |
| Türkçe + İngilizce (Ayarlar › Dil; ilk açılışta cihaz diline göre) | ✅ |
| Final illüstrasyonlar (Nine, ev sahneleri, parça dokuları), diğer 6 dil, animasyon cilası | ❌ İllüstratör / çeviri |

## 3. Ses, görsel ve dil
- Varlıklar `Tools/gen_assets.py` ile üretilir (`python Tools/gen_assets.py`); çıktı `Assets/Kilim/Resources/{audio,art}`. Final çizimler gelince **aynı dosya adlarıyla** değiştirmek yeterli, kod değişmez.
- Uygulama ikonu: `Assets/Kilim/Art/icon_1024.png` → Player Settings › Icon.
- Yeni metin eklerken İngilizcesini `Loc.cs › En.Table`'a ekle; eksik çeviri editörde Console'a `[Loc] Çeviri yok` uyarısı olarak düşer.

## 4. Test ipuçları
- **Reklam ve satın alma** editörde test penceresi açar: "Sonuna kadar izle / Erken kapat", "Satın al / Bekleyen ödeme / İptal". UAT ADS-12, IAP-03, IAP-11 bu pencerelerle test edilir.
- **Tam ekran reklam** ilk oturumda hiç çıkmaz (UAT ADS-04). Görmek için oyunu kapatıp yeniden aç, bölüm 12'yi geç.
- **Yarış** yalnızca Cuma 10:00 – Pazar 22:00 (yerel) açık. Rakipler sunucu gelene kadar yerel olarak üretilir.
- **Bölüm sayısı:** 20 bölüm var. 20'yi bitirince "Yeni desenler yakında" kartı görünür (UAT LVL-05).
- **Saat hilesi testleri** (DAILY-06, OFFER-02): `TrustedClock` sunucu zamanıyla senkronlanınca çalışır; backend gelene kadar cihaz saati kullanılır.

## 5. Gerçek SDK'ları açma
1. Paketleri kur: `com.unity.purchasing` (4.12+), Google Mobile Ads Unity Plugin (9.x), iOS için `com.unity.ads.ios-support`.
2. Player Settings › Scripting Define Symbols: `KILIM_UNITY_IAP;KILIM_ADMOB`.
3. `Integrations.cs` içindeki AdMob test birim ID'lerini kendi ID'lerinle değiştir; App Store / Play Console'da `Config.cs › Skus` ürünlerini aynı ID'lerle aç.
4. Üretimde makbuzu sunucuda doğrula, sonra `Meta.ApplyPurchase` çağır.

## 6. Otomatik testler
```bash
dotnet run --project Core.Tests                               # 56 test, UAT ID'leriyle
dotnet build Tools/UnityTypecheck/Kilim.UnityTypecheck.csproj  # Unity katmanı tip kontrolü
python Tools/validate_levels.py Data/levels/region1.json       # bölümler çözülebilir + 3★ mümkün
```

## 7. PR1 · Ödüllü reklam noktaları

### Yeni uzak ayarlar (Actions › Set config)
| Anahtar | Varsayılan | Açıklama |
|---|---|---|
| `rewarded_daily_cap` | 20 | Günlük toplam ödüllü reklam |
| `rewarded_gap_s` | 30 | İki ödüllü reklam arası bekleme (sn) |
| `rv_cap_<yer>` | daily_gift 1, lives 5, weekly_chest 1, diğerleri 0 (=sınırsız) | Yer başı günlük sınır |
| `rv_on_<yer>` | 1 | Yeri aç/kapa (0 = düğme hiç çıkmaz) |
| `rv_skip_next_inter` | 1 | Ödüllü izlenince sıradaki zorunlu reklam kapısı atlanır |
| `rv_hide_unloaded` | 1 | Reklam yüklenmediyse düğme gizlenir |
| `rv_hint_per_level` | 1 | Bölüm başına reklamla ücretsiz ipucu |
| `daily_gift_coins` | 50 | Günlük hediye (reklamla ×2) |
| `weekly_chest_on` / `weekly_chest_coins` | 1 / 300 | Haftalık sandık (reklamla ×2) |

Yerler: `daily_gift`, `win_double`, `hint`, `lives`, `weekly_chest`, `time_extend`, `continue`.
Değişmeyen kurallar: 1–5 zorunlu reklam yok, sonra 3 bölümde bir; kayıptan sonra asla; devam merdiveni 900/1.900/2.900 (ilki reklamla); ödüllü sonrası 180 sn zorunlu reklam yok (`inter_after_rewarded_s`) — "sıradaki atlanır" kuralıyla birlikte çalışır.

### Test adımları
1. Günlük › günlük hediye: "Reklam izle · ● 100" bir kez çıkar; izledikten sonra yarına kadar çıkmaz.
2. Günlük › haftalık sandık: haftada bir; reklamla ×2. `weekly_chest_on=0` → bölüm görünmez.
3. Bölüm içi İpucu: ilk dokunuşta "Reklam izle · ücretsiz / ● 100 ile al" seçimi; reklamlı ipucu bölüm başına 1.
4. Kazandın › coin ×2, Canlar › +1 can, Süre doldu › +15 sn: reklam yüklü değilse düğme hiç görünmez.
5. Ödüllü reklam izle → bölümü kazan → reklam kapısı (6, 9, 12…) gelse de zorunlu reklam çıkmaz; bir sonraki kapı normal.
6. NoAds satın alınmış hesapta ödüllü düğmeler görünmeye devam eder.
7. Analitikte `rv_offer_shown`, `rv_started`, `rv_completed`, `rv_failed` olayları `{placement, level}` ile gelir.

Birim testler: RV-01 (yer sınırı, bekleme, aç/kapa, gün dönümü, NoAds), RV-02 (sıradaki kapıyı atlama, kayıptan sonra asla, bayrak), RV-03 (haftalık sandık, uzak ayar).

## 8. PR2 · Zorluk dalgası

Her bölümde `tier`: easy / normal / hard / boss. 10'luk blok deseni: **E E E N H E E N H B**; 1–15'te hard/boss yok (normal).
`Tools/tier_levels.py` çözücü metrikleriyle (hücre, parça, renk, çözüm dallanması, simüle oyuncu kazanma oranı) skor üretir,
16+ bölümleri blok içinde yeniden sıralar ve etiketler. 1–15 (öğretici akış) yerinde kalır. CI: `python Tools/tier_levels.py --check`.
Simülasyon ajanı gerçek oyuncudan zayıf olduğundan betik mutlak oranı değil **sıralamayı** doğrular (easy < normal < hard < boss).
Gerçek ilk deneme oranı `level_end` olayıyla ölçülür; sapma `tier_timer_mult_*` ile canlıda ayarlanır.

| Anahtar | Varsayılan | Açıklama |
|---|---|---|
| `tier_on` | 1 | Tier sistemi (rozet, bonus, teklif, süre çarpanı) |
| `tier_coin_bonus_hard` / `_boss` | 50 / 50 | Kazanınca ek coin (%) |
| `tier_badge_on` | 1 | "Zor Bölüm / Zorlu Bölüm" rozeti |
| `tier_booster_offer_on` | 1 | Bölüm öncesi güçlendirici teklifi |
| `tier_timer_mult_<tier>` | 1.0 | Tier başına süre çarpanı |
| `tier_win_min_<tier>` / `tier_win_max_<tier>` | E .90–1, N .75–.85, H .50–.65, B .40–.55 | Hedef ilk deneme kazanma oranı |
| `churn_offer_on` / `churn_fail_threshold` | 1 / 3 | Aynı bölümde N kayıp → ücretsiz ipucu / kolay mod önerisi |

Olaylar: `level_start {level, tier, attempt, region}`, `level_end {level, tier, attempt, result(win/fail/timeout/restart/quit), boosters_used, continues}`, `churn_offer`, `churn_accept`, `booster_preoffer_bought`.

### Test adımları
1. Haritada zor bölümlerde kırmızı "Zor", her 10'uncuda koyu "Zorlu" etiketi; 1–15'te yok.
2. Zor bölüme dokun: "ZOR BÖLÜM · +%50 coin" penceresi, Geri Al/Yama +1 teklifi (coin yetmezse paketler), Başla/Vazgeç.
3. Zor bölümü kazan: coin %50 fazla.
4. Aynı bölümü 3 kez kaybet (süre/yeniden başlat/ana menü): 4. girişte "Bölüm N zorladı mı?" → ücretsiz ipucu (ipucu düğmesi coin düşmeden çalışır) ya da kolay mod.
5. `tier_on=0` → rozet, bonus, teklif kapanır.

Birim testler: TIER-01 (desen, 1–15 kuralı, boss bayrağı, varyant tier'ı korur), TIER-02 (bonus, uzak ayar, churn eşiği ve tek seferlik).

## 9. PR3 · Haftalık içerik + sonsuz mod

- **Üretici** (`Core/Runtime/Endless.cs › LevelGenerator`): simetrik kilim desenleri (elmas/kare/çapraz halkalar), renk bölgeleri 2–5 hücrelik parçalara bölünür; parçaların yerleri kayıtlı çözümdür. Dalga deseni (E E E N H E E N H B) bölüm no'dan; tier boyut/renk/parça büyüklüğünü belirler. Deterministik: aynı bölüm no → aynı bölüm.
- **Paket aracı:** `dotnet run --project Core.Tests -- pack <sürüm>` → `Backend/worker/public/levels/pack/<v>.json` + `manifest.json` (version, firstId, count, sha256, url). Bölümler 161 + 50·(v−1)'den başlar. CI ayrıca Python çözücüyle doğrular.
- **Sunucu:** `GET /levels/manifest` (cache 5 dk), `GET /levels/pack/{v}` (cache 1 yıl, immutable); Worker statik dosya (`[assets]`), kimlik gerekmez.
- **İstemci:** açılışta önbellekteki paketler sha256 ile yeniden doğrulanır (bozuksa silinir); manifestte yeni sürüm → indir, doğrula, `persistentDataPath/packs` altına yaz. Ağ yok / hash hatalı → gömülü bölümlerle devam, hata gösterilmez.
- **Sonsuz mod:** paketler bitince bölüm cihazda üretilir (seed = bölüm no; doğrulanamazsa sonraki seed; toplam 2 sn sınırı).

| Anahtar | Varsayılan | Açıklama |
|---|---|---|
| `packs_on` | 1 | Paket indirme |
| `endless_on` | 1 | Sonsuz mod (kapalıysa son bölümden sonra "Yeni desenler yakında") |
| `endless_budget_ms` | 2000 | Sonsuz bölüm üretim süresi sınırı |
| `new_levels_badge_on` | 1 | Haritada / ana ekranda "Yeni bölümler" rozeti |

Olaylar: `pack_downloaded {version, first, count}`, `pack_failed {version, reason: network|hash}`, `endless_level_generated {level, ms}`.

### Test adımları
1. Uçak modunda aç: 160 gömülü bölüm oynanır, hata yok.
2. İnternetle aç: haritada "Yeni bölümler!" rozeti; bölüm 161–210 haritada; rozet bir kez görünür.
3. `packs_on=0` → indirme yok. `endless_on=0` → 210'dan sonra "Yeni desenler yakında".
4. 210'u geçince (ya da test için `CurrentLevel=211`) bölüm anında üretilir; aynı bölüm tekrar açılınca aynı desen.
5. Sunucudaki paket dosyası değiştirilirse (hash uyuşmaz) istemci indirmeyi reddeder, `pack_failed reason=hash`.

Birim testler: PACK-01 (100 sonsuz bölüm üretilir, çözülür, dalga, deterministik), PACK-02 (hash doğrulama, bozuk/eksik paket reddi, manifest okuma).

## 10. PR4 · Meta derinliği (ev dekorasyonu)

- Her oda 4 dekor noktası (görev) × **3 varyant** (stil çizimi olan görevlerde çizim; olmayanlarda Klasik / Doğal / Renkli tonları).
- Görevi yaparken seçilen varyant **ilmekle** gelir; diğer ikisi **coinle** (fiyat = `decor_coin_base` + `decor_coin_step` × oda sırası; 3. varyant bir adım pahalı). Sahip olunan varyantlar arasında geçiş ücretsiz. Paralı (IAP) varyant yok; coin paketleri üzerinden bağlanır.
- Oda bitince: açılış animasyonu + önce/sonra + **coin + sandık** (rastgele güçlendirici, bir kez).
- **Nine'nin Albümü** (Ev ekranı › Albüm): evdeki tüm varyantlar; kayıp olanlar silüet. Tamamlanınca rozet 🏅 + `album_reward_coins`.
- Sahnede eşyalara dokununca zıplama + ışıltı; eşyalar derinliğe göre hafif süzülür (paralaks).
- **Kayıt taşıma (v0 → v1):** açılışta yapılmış her görevin seçili stili sahiplenilir; diğer stiller coinli olur (30.11 kararı). Sahiplikler bulut birleştirmede korunur (birleşim).

| Anahtar | Varsayılan | Açıklama |
|---|---|---|
| `decor_on` | 1 | Coinle varyant satın alma |
| `decor_coin_base` / `decor_coin_step` | 250 / 50 | Varyant fiyatı |
| `room_complete_coins` / `room_chest_on` | 150 / 1 | Oda ödülü |
| `album_on` / `album_reward_coins` | 1 / 1000 | Albüm ve ödülü |

Olaylar: `decor_viewed {room, house}`, `decor_purchased {room, slot, variant, cost}`, `room_completed {room, house, coins}`, `album_progress {house, owned, total}`.

### Test adımları
1. Eski kayıtla aç: yapılmış odalar ve seçili stiller aynen durur; diğer stiller "● fiyat" gösterir.
2. Yapılmış bir eşyada coinli varyanta dokun: önce sahnede önizleme, sonra onay; coin yetmezse paketler; aldıktan sonra geçiş ücretsiz.
3. Bir odayı bitir: önce/sonra ekranı ve "Ödül: ● 150 coin + güçlendirici".
4. Albüm: sahip olunmayanlar silüet; tüm varyantlar alınınca rozet + 1000 coin (bir kez).
5. `decor_on=0` → yalnızca sahip olunan varyantlar seçilir.

Birim testler: DECOR-01 (ilmekle ilk varyant, coinle diğerleri, ücretsiz geçiş, fiyat artışı, oda ödülü tek sefer, bayrak), DECOR-02 (kayıt taşıma, ToJson/FromJson, bulut birleştirme).

### Oda görselleri sunucudan (kurulum boyutu)
- İlk ev (Nine'nin Evi) uygulamada; diğer 3 evin 15 odası (~9,8 MB) `Backend/worker/public/rooms/<anahtar>/` altında (`Tools/split_rooms.py`, her odada `index.json` = dosya → sha256).
- Ev ekranı açılınca eksik odalar indirilir, sha256 doğrulanır, cihazda saklanır; ev yarılanınca sıradaki ev önceden indirilir. İnmezse 2D çizim gösterilir, oyun durmaz.
- Olaylar: `room_assets_downloaded {room}`, `room_assets_failed {room, reason}`.
- Test: uçak modunda 2. eve geç → 2D çizim; internet açılınca "Oda görselleri hazırlanıyor…" ve ekran 2.5D'ye döner.
