using System.Linq;
using Kilim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// Kilim Tezgâhı: 12. bölümde açılır (Konak bitene kadar her mekân bir kilim açar), sonra hiç bitmeyen ilmek harcama alanı. Kilim aşama aşama aşağıdan yukarı dokunur;
    /// desen adı ilk aşamada, anlamı kilim bitince açılır (merak). Biten kilimler müze şeridinde, sıradaki "?" olarak görünür.
    /// </summary>
    public sealed class LoomScreen : UiScreen
    {
        private Image _fill;
        private Text _stageText, _title, _meaning;
        private Button _weave;
        private RectTransform _dots, _museum;

        public static Sprite KilimSprite(int index)
        {
            var def = Loom.Kilims[index % Loom.Kilims.Length];
            int round = (index / Loom.Kilims.Length) % 3;
            var tex = Resources.Load<Texture2D>($"art/kilims/{def.Id}_{round}");
            return tex == null ? null : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        public override void Build(RectTransform root)
        {
            var app = App;
            var p = app.Profile;
            var v = Ui.VStack(root, 18, 0).Stretch();
            var header = Ui.Header(v, "Kilim Tezgâhı", app.GoHome);
            Ui.IlmekPill(header, app);

            var body = Ui.VStack(v, 16, 28, TextAnchor.UpperCenter);
            Ui.Size(body.gameObject, -1, -1, 1, 1);

            _title = Ui.Label(body, "", 48, Theme.Primary, TextAnchor.MiddleCenter, true, 64);
            _meaning = Ui.Label(body, "", 30, Theme.Muted, TextAnchor.MiddleCenter, false, 44);

            // Tezgâh: arka plan çerçeve + boş çözgü + aşağıdan yukarı dolan kilim
            var holder = Ui.HStack(body, 0, 0, TextAnchor.MiddleCenter, 620);
            holder.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var frame = Ui.Box(holder, "Loom", Theme.Hex("6B4426"), 440, 620);
            Ui.Size(frame.gameObject, 440, 620, 0);
            Ui.Round(frame, 1.1f);
            var warp = Ui.Box(frame.transform, "Warp", Theme.Hex("EFE3CC"));
            ((RectTransform)warp.transform).Stretch(34, 34, 34, 34);
            for (int i = 0; i < 18; i++)
            {
                var th = Ui.Box(warp.transform, "Thread", Theme.Hex("D8C7A6"));
                var trt = (RectTransform)th.transform;
                float x = (i + 0.5f) / 18f;
                trt.anchorMin = new Vector2(x, 0); trt.anchorMax = new Vector2(x, 1);
                trt.sizeDelta = new Vector2(3, 0); trt.anchoredPosition = Vector2.zero;
            }
            var fillGo = Ui.Rect(warp.transform, "Kilim").Stretch();
            _fill = fillGo.gameObject.AddComponent<Image>();
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Vertical;
            _fill.fillOrigin = (int)Image.OriginVertical.Bottom;
            _fill.raycastTarget = false;
            _fill.preserveAspect = true;
            // Üst ve alt kiriş
            foreach (var y in new[] { 0f, 1f })
            {
                var beam = Ui.Box(frame.transform, "Beam", Theme.Hex("8A5530"));
                var brt = (RectTransform)beam.transform;
                brt.anchorMin = new Vector2(0, y); brt.anchorMax = new Vector2(1, y);
                brt.sizeDelta = new Vector2(30, 46); brt.anchoredPosition = Vector2.zero;
                Ui.Round(beam, 1f, Art.Pill);
            }

            _dots = Ui.HStack(body, 14, 0, TextAnchor.MiddleCenter, 40);
            _dots.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            _stageText = Ui.Label(body, "", 32, Theme.Ink, TextAnchor.MiddleCenter, true, 44);

            _weave = Ui.Button(body, "", Weave, Theme.Primary, Theme.OnAccent, 130, 44, 760);

            if (Village.Has(p, Village.Dugun)) Ui.Label(body, "Düğün meydanı sayesinde dokuma %20 ucuz", 26, Theme.Ok, TextAnchor.MiddleCenter, false, 34);

            Ui.Label(v, "Müze", 34, Theme.Ink, TextAnchor.MiddleLeft, true, 46);
            _museum = Ui.HStack(v, 14, 12, TextAnchor.MiddleLeft, 230);
            _museum.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            Ui.Spacer(v, 20);

            Refresh(false);
            app.Analytics.Track("loom_viewed", ("kilim", p.LoomIndex), ("stage", p.LoomStage));

            app.Delay(0.6f, () =>
            {
                if (app.Nav.Current != this || app.Nav.HasModal) return;
                Coach.Run(app, "loom_intro", new System.Collections.Generic.List<Coach.Step>
                {
                    new Coach.Step((RectTransform)frame.transform, "Kilim Tezgâhı", "Nine'nin tezgâhında kilim dokursun. Her aşama ilmek ister; kilim bitince ödül ve müzede yeni bir eser!"),
                    new Coach.Step(_museum, "Müze", "Bitirdiğin kilimler burada sergilenir. Sıradaki desen bitene kadar sır!"),
                }, () => { });
            });
        }

        private void Refresh(bool animate)
        {
            var app = App;
            var p = app.Profile;
            var def = Loom.Current(p);
            int stages = Loom.Stages(p.LoomIndex);
            int cost = Loom.StageCost(p);
            int round = Loom.Round(p);

            _fill.sprite = KilimSprite(p.LoomIndex);
            float target = (float)p.LoomStage / stages;
            if (animate) { float from = _fill.fillAmount; Fx.To(_fill, 0.7f, Ease.OutCubic, k => _fill.fillAmount = Mathf.Lerp(from, target, k)); }
            else _fill.fillAmount = target;

            // Desen adı ilk aşamada görünür, anlamı kilim bitince (müzede). Merak: önce bölge.
            string name = p.LoomStage > 0 ? Loc.T($"{def.Motif} kilimi") : Loc.T("Gizemli desen");
            _title.text = round > 0 ? name + " · " + Loc.T($"{round + 1}. renk") : name;
            _meaning.text = Loc.T($"{def.Region} yöresi") + " · " + (p.LoomStage > 0 ? Loc.T("Anlamı kilim bitince açılır") : Loc.T("Dokumaya başla, deseni gör"));

            Ui.Clear(_dots);
            for (int i = 0; i < stages; i++)
            {
                var d = Ui.Box(_dots, "Dot", i < p.LoomStage ? Theme.Primary : Theme.Locked, 34, 34);
                Ui.Size(d.gameObject, 34, 34, 0);
                Ui.Round(d, 1f, Art.Pill);
            }
            _stageText.text = Loc.T($"Aşama {p.LoomStage}/{stages}");

            var gate = Loom.GatedBy(p);
            bool can = gate == null && p.Wallet.Ilmek >= cost;
            Ui.ButtonLabel(_weave).text = gate != null ? Loc.T($"Sıradaki kilim: {gate.Name} bitince")
                : can ? Loc.T($"Dokumaya devam · {cost} ilmek") : Loc.T($"{cost - p.Wallet.Ilmek} ilmek daha gerekli");
            Ui.Fit(Ui.ButtonLabel(_weave), 0.6f);
            _weave.targetGraphic.color = can ? Theme.Primary : Theme.Neutral;
            Ui.ButtonLabel(_weave).color = can ? Theme.OnAccent : Theme.Ink;   // pasif düğmede beyaz yazı açık zeminde kayboluyordu
            if (can) Fx.Breathe(_weave.transform, 0.03f, 1.6f);

            Ui.Clear(_museum);
            // Etkinlik kilimleri (Nar Bereketi son ödülü) müzenin başında
            if (p.Cosmetics.Contains(NarEvent.KilimCosmetic))
            {
                var tex = Resources.Load<Texture2D>("art/kilims/nar_0");
                var cell = Ui.Box(_museum, "Nar", Theme.Hex("6B4426"), 150, 220);
                Ui.Size(cell.gameObject, 150, 220, 0);
                var img = Ui.Rect(cell.transform, "Img").Stretch(6, 6, 6, 6).gameObject.AddComponent<Image>();
                if (tex != null) img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                img.preserveAspect = true;
                var nb = cell.gameObject.AddComponent<Button>();
                nb.targetGraphic = cell;
                nb.onClick.AddListener(() => app.Nav.Confirm(Loc.T("Nar Kilimi"), Loc.T("Nar Bereketi etkinliğinden. Nar bereketi, birliği ve yeni yılın bolluğunu simgeler."), Loc.T("Güzel"), null, null, null));
            }
            int shown = Mathf.Min(p.LoomIndex, 5);
            for (int i = p.LoomIndex - shown; i < p.LoomIndex; i++)
            {
                int idx = i;
                var cell = Ui.Box(_museum, "Kilim", Theme.Hex("6B4426"), 150, 220);
                Ui.Size(cell.gameObject, 150, 220, 0);
                var img = Ui.Rect(cell.transform, "Img").Stretch(6, 6, 6, 6).gameObject.AddComponent<Image>();
                img.sprite = KilimSprite(idx);
                img.preserveAspect = true;
                var b = cell.gameObject.AddComponent<Button>();
                b.targetGraphic = cell;
                b.onClick.AddListener(() =>
                {
                    var k = Loom.Kilims[idx % Loom.Kilims.Length];
                    app.Nav.Confirm(Loc.T($"{k.Motif} kilimi"), Loc.T($"{k.Region} yöresi") + "\n" + Loc.T(k.Meaning), Loc.T("Güzel"), null, null, null);
                });
            }
            // Sıradaki desen: soru işareti (merak)
            var next = Ui.Box(_museum, "Next", Theme.Locked, 150, 220);
            Ui.Size(next.gameObject, 150, 220, 0);
            Ui.Label(next.transform, "?", 72, Theme.Muted, TextAnchor.MiddleCenter, true);
            if (p.LoomIndex == 0 && !p.Cosmetics.Contains(NarEvent.KilimCosmetic)) Ui.Label(_museum, "Müzen ilk kilimini bekliyor", 26, Theme.Muted, TextAnchor.MiddleLeft, false, 160);
        }

        /// <summary>QA (tanıtım videosu): kilimin kalan aşamalarını sırayla dokur; bitince anlam penceresi açılır.</summary>
        public void QaWeaveAll(float gap = 1.6f)
        {
            int start = App.Profile.LoomIndex;
            void Step()
            {
                if (Closed || App.Profile.LoomIndex != start) return;
                if (App.Profile.Wallet.Ilmek < Loom.StageCost(App.Profile)) App.Meta.Wallet.AddIlmek(Loom.StageCost(App.Profile) + 5);
                Weave();
                App.Delay(gap, Step);
            }
            App.Delay(2.5f, Step);
        }

        private void Weave()
        {
            var app = App;
            var p = app.Profile;
            int cost = Loom.StageCost(p);
            var gate = Loom.GatedBy(p);
            if (gate != null)
            {
                app.Analytics.Track("locked_tap", ("what", "loom_next"), ("level", p.CurrentLevel), ("kilim", p.LoomIndex));
                app.Nav.Toast(Loc.T($"Sıradaki kilim {gate.Name} bitince açılır. Önce evi onaralım!"), 2.4f);
                return;
            }
            if (p.Wallet.Ilmek < cost)
            {
                app.Nav.Toast(Loc.T($"{cost - p.Wallet.Ilmek} ilmek daha gerekli. Bölüm kazanarak ilmek topla!"));
                return;
            }
            var r = Loom.Weave(p, app.Config.RoomCompleteCoins + 50);
            if (!r.Ok) return;
            app.Save();
            Audio.Play("place");
            Haptic.Light();
            app.Analytics.Track("loom_weave", ("kilim", r.Kilim.Id), ("cost", cost), ("completed", r.Completed));
            if (!r.Completed) { Refresh(true); return; }

            // Kilim bitti: dolu gösterip kutla, sonra sıradakine geç
            float from = _fill.fillAmount;
            Fx.To(_fill, 0.6f, Ease.OutCubic, k => _fill.fillAmount = Mathf.Lerp(from, 1f, k), () => _fill.fillAmount = 1f);
            Fx.Confetti(app.Nav.Overlay, new Vector2(0, 300), 80, 1.1f);
            Audio.Play("star3");
            var boosters = string.Join(", ", r.Boosters.Select(x => Loc.T(GameScreen.BoosterName(x))));
            app.Delay(0.8f, () =>
                app.Nav.Confirm(Loc.T($"{r.Kilim.Motif} kilimi tamamlandı!"),
                    Loc.T(r.Kilim.Meaning) + "\n\n" + Loc.T($"+{Fmt.N(r.Coins)} coin") + " · " + boosters + "\n" + Loc.T("Kilimin müzeye asıldı."),
                    Loc.T("Sıradaki desen"), () => Refresh(false), null, null));
        }

        public override bool OnBack() { App.GoHome(); return true; }
    }
}
