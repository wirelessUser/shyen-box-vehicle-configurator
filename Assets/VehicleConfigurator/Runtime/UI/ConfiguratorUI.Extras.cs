// ════════════════════════════════════════════════════════════════════════════════════════════
//  SHYEN BOX Vehicle Configurator — by AppFan Media
//  Copyright (C) 2026 AppFan Media
//
//  This program is free software: you can redistribute it and/or modify it under the terms of the
//  GNU General Public License version 3, with the additional terms and the Unity exception in
//  NOTICE.md (GPLv3 section 7). It is distributed WITHOUT ANY WARRANTY. See the GNU General Public
//  License (LICENSE) for details, or <https://www.gnu.org/licenses/>.
//
//  Additional terms: keep this notice and the in-app "Powered by SHYEN BOX · AppFan Media" credit,
//  mark modified versions, and do not use the SHYEN BOX or AppFan Media names for your own product.
//  Closed-source or attribution-free use needs a commercial licence from AppFan Media.
// ════════════════════════════════════════════════════════════════════════════════════════════

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AppFanMedia.ShyenBox.Configurator.UI
{
    /// <summary>
    /// Premium configurator features on top of the core UI:
    ///  • key-figure strip (length / width / height / options) and a monthly finance estimate under the price,
    ///  • category stepper with progress bar and "Next" flow,
    ///  • dimensions overlay drawn on the vehicle,
    ///  • "Inspire me" random build, "My garage" saved builds and A/B compare,
    ///  • a fully automatic, narrated Guided Tour that walks through every feature with no input needed.
    /// </summary>
    public partial class ConfiguratorUI
    {
        // ------------------------------------------------------------------ state

        private TextMeshProUGUI financeText;
        private RectTransform statsRow;
        private readonly List<(TextMeshProUGUI value, TextMeshProUGUI caption)> stats = new List<(TextMeshProUGUI, TextMeshProUGUI)>();
        private UIKit.ButtonRefs tourBtn, dimsBtn, inspireBtn, garageBtn, compareBtn, soundBtn;
        private Image tourPulse;

        private RectTransform stepperRow, stepperFill, stepNav;
        private TextMeshProUGUI stepperLabel;
        private UIKit.ButtonRefs prevStepBtn, nextStepBtn;

        private RectTransform dimsLayer;
        private bool showDims;
        private Bounds dimsBounds;
        private readonly List<(RectTransform line, RectTransform label, TextMeshProUGUI text)> dimLines = new List<(RectTransform, RectTransform, TextMeshProUGUI)>();

        private RectTransform garageModal, garageList;
        private bool comparing;
        private ConfigurationState compareStash;

        private RectTransform tourCard, spotlight, tourProgressFill;
        private TextMeshProUGUI tourStep, tourTitle, tourBody;
        private UIKit.ButtonRefs tourPauseBtn, tourVoiceBtn;
        private Coroutine tourRoutine;
        private bool tourPaused, tourSkip, tourVoice = true;
        private RectTransform spotTarget;
        public bool TourRunning => tourRoutine != null;

        [Serializable] private class SavedBuild { public string name; public string code; public float price; public string date; }
        [Serializable] private class SavedBuildList { public List<SavedBuild> builds = new List<SavedBuild>(); }

        // ------------------------------------------------------------------ build

        private void BuildHeaderExtras()
        {
            // Hero call-to-action: the guided tour.
            var row = UIKit.Rect("HeroActions", headerLeft);
            UIKit.HLayout(row, 10).childForceExpandWidth = false;
            UIKit.Size(row, -1, 44);
            tourBtn = UIKit.Button(row, "Start guided tour", theme, UIKit.ButtonStyle.Primary, ToggleTour, 15, 40, "TourButton");
            var glowRt = UIKit.Anchor(UIKit.Rect("Pulse", tourBtn.rect), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
            glowRt.SetAsFirstSibling();
            tourPulse = UIKit.Plain(glowRt, new Color(theme.accent.r, theme.accent.g, theme.accent.b, 0.35f));
            tourPulse.sprite = UIKit.SoftGlow;
            var ig = glowRt.gameObject.AddComponent<LayoutElement>(); ig.ignoreLayout = true;
            var hint = UIKit.Text(row, "2-minute hands-free walkthrough", theme, 13, theme.textMuted, FontStyles.Italic, TextAlignmentOptions.Left, "TourHint");
            hint.enableWordWrapping = false;

            // Key figures: big numbers, small captions (premium brochure style).
            statsRow = UIKit.Rect("KeyFigures", headerLeft);
            UIKit.HLayout(statsRow, 26, new RectOffset(0, 0, 10, 0)).childForceExpandWidth = false;
            UIKit.Size(statsRow, -1, 62);
            stats.Clear();
            foreach (var caption in new[] { "LENGTH", "WIDTH", "HEIGHT", "OPTIONS" })
            {
                var col = UIKit.Rect(caption, statsRow);
                UIKit.VLayout(col, 0);
                UIKit.Size(col, 92, 52);
                var v = UIKit.Text(col, "–", theme, 24, theme.text, FontStyles.Bold, TextAlignmentOptions.Left, "Value");
                v.enableWordWrapping = false;
                var c = UIKit.Text(col, caption, theme, 10, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.Left, "Caption");
                c.characterSpacing = 30;
                stats.Add((v, c));
                if (caption != "OPTIONS")
                {
                    var sep = UIKit.Rect("Sep", statsRow);
                    UIKit.Plain(sep, theme.divider);
                    UIKit.Size(sep, 1, 34);
                }
            }
        }

        private void BuildPriceExtras()
        {
            financeText = UIKit.Text(priceBlock, "", theme, 14, theme.accent, FontStyles.Normal, TextAlignmentOptions.Right, "Finance");
            financeText.enableWordWrapping = false;
        }

        private void BuildToolbarExtras(Transform content)
        {
            dimsBtn = Tool(content, "Dimensions", () => { showDims = !showDims; RefreshToolbar(); });
            inspireBtn = Tool(content, "Inspire me", InspireMe);
            garageBtn = Tool(content, "My garage", () => ShowGarage(true));
            compareBtn = Tool(content, "Compare", ToggleCompare);
            soundBtn = Tool(content, "Sound", () =>
            {
                var a = ConfiguratorAudio.Instance;
                if (a != null) a.SetEnabled(!a.Enabled);
                RefreshToolbar();
            });
        }

        private void BuildExtras()
        {
            // Stepper (inserted under the category hint) and Prev / Next flow (above the action buttons).
            stepperRow = UIKit.Rect("Stepper", sidePanel);
            stepperRow.SetSiblingIndex(categoryHint.transform.GetSiblingIndex() + 1);
            UIKit.Size(stepperRow, -1, 22);
            UIKit.HLayout(stepperRow, 12);
            stepperLabel = UIKit.Text(stepperRow, "", theme, 11, theme.accent, FontStyles.Bold, TextAlignmentOptions.Left, "Label");
            stepperLabel.characterSpacing = 25;
            stepperLabel.enableWordWrapping = false;
            UIKit.Size(stepperLabel, 110, 18);
            var track = UIKit.Rect("Track", stepperRow);
            UIKit.Panel(track, new Color(1, 1, 1, 0.08f), 2, false);
            UIKit.Size(track, -1, 4, 1);
            stepperFill = UIKit.Rect("Fill", track);
            stepperFill.anchorMin = Vector2.zero; stepperFill.anchorMax = new Vector2(0.2f, 1f);
            stepperFill.offsetMin = stepperFill.offsetMax = Vector2.zero;
            UIKit.Panel(stepperFill, theme.accent, 2, false);

            var actions = sidePanel.Find("Actions");
            stepNav = UIKit.Rect("StepNav", sidePanel);
            if (actions != null) stepNav.SetSiblingIndex(actions.GetSiblingIndex());
            UIKit.HLayout(stepNav, 10).childForceExpandWidth = true;
            UIKit.Size(stepNav, -1, 40);
            prevStepBtn = UIKit.Button(stepNav, "Back", theme, UIKit.ButtonStyle.Ghost, () => StepCategory(-1), 15, 40);
            UIKit.Size(prevStepBtn.rect, -1, -1, 0.6f);
            nextStepBtn = UIKit.Button(stepNav, "Next", theme, UIKit.ButtonStyle.Secondary, () => StepCategory(1), 15, 40);
            UIKit.Size(nextStepBtn.rect, -1, -1, 1.4f);

            dimsLayer = UIKit.Stretch(UIKit.Rect("Dimensions", root));
            dimsLayer.SetSiblingIndex(hotspotLayer.GetSiblingIndex() + 1);
            dimLines.Clear();
            for (int i = 0; i < 3; i++)
            {
                var line = UIKit.Anchor(UIKit.Rect("Line", dimsLayer), Vector2.zero, new Vector2(0, 0.5f), Vector2.zero, new Vector2(10, 2));
                UIKit.Plain(line, new Color(theme.accent.r, theme.accent.g, theme.accent.b, 0.9f));
                for (int e = 0; e < 2; e++)
                {
                    var cap = UIKit.Anchor(UIKit.Rect("End", line), new Vector2(e, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2, 14));
                    UIKit.Plain(cap, theme.accent);
                }
                var label = UIKit.Anchor(UIKit.Rect("Label", dimsLayer), Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 30));
                UIKit.Panel(label, theme.panelSolid, 15, false);
                var t = UIKit.Text(label, "", theme, 15, theme.text, FontStyles.Bold, TextAlignmentOptions.Center);
                UIKit.Stretch(t.rectTransform);
                dimLines.Add((line, label, t));
            }
            dimsLayer.gameObject.AddComponent<CanvasGroup>().alpha = 0f;

            BuildGarage();
            BuildTourCard();
        }

        private void BuildGarage()
        {
            garageModal = UIKit.Stretch(UIKit.Rect("Garage", root));
            var dim = UIKit.Plain(garageModal, new Color(0, 0, 0, 0.6f), true);
            var dimBtn = garageModal.gameObject.AddComponent<Button>();
            dimBtn.targetGraphic = dim; dimBtn.transition = Selectable.Transition.None;
            dimBtn.onClick.AddListener(() => ShowGarage(false));
            var card = UIKit.Anchor(UIKit.Rect("Card", garageModal), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 640));
            UIKit.Panel(card, theme.panelSolid, theme.cornerRadius * 1.5f);
            UIKit.Glass(card, theme.cornerRadius * 1.5f, 0.14f);
            card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
            UIKit.VLayout(card, 12, new RectOffset(36, 36, 32, 28));
            var title = UIKit.Text(card, "My garage", theme, 32, theme.text, FontStyles.Bold);
            UIKit.Size(title, -1, 42);
            UIKit.Text(card, "Save builds, come back to them any time, and compare them side by side.", theme, 14, theme.textMuted);
            var listRoot = UIKit.Rect("List", card);
            UIKit.Size(listRoot, -1, 200, 1, 1);
            garageList = UIKit.ScrollView(listRoot, false, out _);
            UIKit.VLayout(garageList, 8);
            var buttons = UIKit.Rect("Buttons", card);
            UIKit.HLayout(buttons, 10).childForceExpandWidth = true;
            UIKit.Size(buttons, -1, 50);
            UIKit.Size(UIKit.Button(buttons, "Close", theme, UIKit.ButtonStyle.Secondary, () => ShowGarage(false), 16, 50).rect, -1, -1, 1);
            UIKit.Size(UIKit.Button(buttons, "Save current build", theme, UIKit.ButtonStyle.Primary, SaveCurrentBuild, 16, 50).rect, -1, -1, 1.6f);
            garageModal.gameObject.AddComponent<FadeGroup>().Show(false, true);
        }

        private void BuildTourCard()
        {
            spotlight = UIKit.Rect("TourSpotlight", root);
            spotlight.anchorMin = spotlight.anchorMax = new Vector2(0.5f, 0.5f);
            var ring = spotlight.gameObject.AddComponent<Image>();
            ring.sprite = UIKit.RoundedRing;
            ring.type = Image.Type.Sliced;
            ring.color = theme.accent;
            ring.raycastTarget = false;
            var glow = UIKit.Stretch(UIKit.Rect("Glow", spotlight), -40, -40, -40, -40);
            var g = UIKit.Plain(glow, new Color(theme.accent.r, theme.accent.g, theme.accent.b, 0.22f));
            g.sprite = UIKit.SoftGlow;
            spotlight.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
            spotlight.GetComponent<CanvasGroup>().blocksRaycasts = false;

            tourCard = UIKit.Rect("TourCard", root);
            tourCard.anchorMin = tourCard.anchorMax = new Vector2(0.5f, 0f);
            tourCard.pivot = new Vector2(0.5f, 0f);
            tourCard.sizeDelta = new Vector2(760, 0);
            tourCard.anchoredPosition = new Vector2(-150, 118);
            UIKit.Panel(tourCard, theme.panelSolid, theme.cornerRadius * 1.3f);
            UIKit.Glass(tourCard, theme.cornerRadius * 1.3f, 0.16f);
            UIKit.VLayout(tourCard, 8, new RectOffset(26, 26, 20, 18));
            var fit = tourCard.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var top = UIKit.Rect("Top", tourCard);
            UIKit.HLayout(top, 10);
            UIKit.Size(top, -1, 20);
            var badge = UIKit.Rect("Badge", top);
            UIKit.Panel(badge, theme.accent, 9, false);
            UIKit.Size(badge, 96, 18);
            var bt = UIKit.Text(badge, "GUIDED TOUR", theme, 10, theme.accentText, FontStyles.Bold, TextAlignmentOptions.Center);
            UIKit.Stretch(bt.rectTransform);
            tourStep = UIKit.Text(top, "", theme, 12, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.Left, "Step");
            tourStep.characterSpacing = 20;
            UIKit.Size(tourStep, -1, 18, 1);

            tourTitle = UIKit.Text(tourCard, "", theme, 26, theme.text, FontStyles.Bold, TextAlignmentOptions.Left, "Title");
            tourBody = UIKit.Text(tourCard, "", theme, 16, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.TopLeft, "Body");

            var track = UIKit.Rect("Progress", tourCard);
            UIKit.Panel(track, new Color(1, 1, 1, 0.08f), 2, false);
            UIKit.Size(track, -1, 4);
            tourProgressFill = UIKit.Rect("Fill", track);
            tourProgressFill.anchorMin = Vector2.zero; tourProgressFill.anchorMax = new Vector2(0f, 1f);
            tourProgressFill.offsetMin = tourProgressFill.offsetMax = Vector2.zero;
            UIKit.Panel(tourProgressFill, theme.accent, 2, false);

            var buttons = UIKit.Rect("Buttons", tourCard);
            UIKit.HLayout(buttons, 8).childForceExpandWidth = false;
            UIKit.Size(buttons, -1, 36);
            tourPauseBtn = UIKit.Button(buttons, "Pause", theme, UIKit.ButtonStyle.Chip, () => { tourPaused = !tourPaused; tourPauseBtn.label.text = tourPaused ? "Resume" : "Pause"; }, 14, 34);
            UIKit.Button(buttons, "Next step", theme, UIKit.ButtonStyle.Chip, () => tourSkip = true, 14, 34);
            tourVoiceBtn = UIKit.Button(buttons, "Voice: on", theme, UIKit.ButtonStyle.Chip, () =>
            {
                tourVoice = !tourVoice;
                tourVoiceBtn.label.text = tourVoice ? "Voice: on" : "Voice: off";
                if (!tourVoice) WebBridge.StopSpeech();
            }, 14, 34);
            tourVoiceBtn.rect.gameObject.SetActive(WebBridge.CanSpeak);
            var spacer = UIKit.Rect("Spacer", buttons);
            UIKit.Size(spacer, -1, 1, 1);
            UIKit.Button(buttons, "End tour", theme, UIKit.ButtonStyle.Secondary, StopTour, 14, 34);

            tourCard.gameObject.AddComponent<FadeGroup>().Show(false, true);
        }

        private void LayoutExtras(bool portraitMode)
        {
            if (statsRow != null) statsRow.gameObject.SetActive(!portraitMode);
            if (tourCard == null) return;
            if (portraitMode)
            {
                tourCard.anchorMin = tourCard.anchorMax = new Vector2(0.5f, 1f);
                tourCard.pivot = new Vector2(0.5f, 1f);
                tourCard.anchoredPosition = new Vector2(0, -190);
                tourCard.sizeDelta = new Vector2(Mathf.Min(760, root.rect.width - 40), 0);
            }
            else
            {
                tourCard.anchorMin = tourCard.anchorMax = new Vector2(0.5f, 0f);
                tourCard.pivot = new Vector2(0.5f, 0f);
                tourCard.anchoredPosition = new Vector2(-theme.sidePanelWidth * 0.5f + 40, 112);
                tourCard.sizeDelta = new Vector2(760, 0);
            }
        }

        // ------------------------------------------------------------------ refresh / update

        private void RefreshExtras()
        {
            var rig = manager.Rig;
            if (rig != null && stats.Count == 4)
            {
                var lb = dimsBounds = VehicleRig.CalculateLocalBounds(rig.transform);
                stats[0].value.text = lb.size.z.ToString("0.00") + " m";
                stats[1].value.text = lb.size.x.ToString("0.00") + " m";
                stats[2].value.text = lb.size.y.ToString("0.00") + " m";
            }
            UpdateStepper();
            FillGarage();
        }

        private void RefreshExtrasToolbar()
        {
            if (dimsBtn == null) return;
            UIKit.SetButtonActive(dimsBtn, theme, showDims);
            UIKit.SetButtonActive(compareBtn, theme, comparing);
            compareBtn.label.text = comparing ? "Back to my build" : "Compare";
            compareBtn.rect.gameObject.SetActive(comparing || LoadBuilds().builds.Count > 0);
            if (tourBtn != null) tourBtn.label.text = TourRunning ? "End tour" : "Start guided tour";
            var audio = ConfiguratorAudio.Instance;
            soundBtn.rect.gameObject.SetActive(audio != null);
            if (audio != null) { soundBtn.label.text = audio.Enabled ? "Sound: on" : "Sound: off"; UIKit.SetButtonActive(soundBtn, theme, audio.Enabled); }
            if (stats.Count == 4 && manager.Definition != null)
            {
                int n = 0;
                foreach (var cat in manager.Definition.categories) n += manager.GetSelection(cat.id).Count;
                stats[3].value.text = n.ToString();
            }
        }

        private void UpdateExtras()
        {
            var def = manager.Definition;
            if (financeText != null && def != null)
            {
                float monthly = def.MonthlyPayment(shownPrice);
                financeText.text = monthly > 0f
                    ? $"or {def.FormatPrice(Mathf.Round(monthly))}/mo  ·  {def.financeMonths} mo  ·  {def.financeApr:0.#}% APR"
                    : "";
            }
            if (tourPulse != null)
            {
                float k = TourRunning ? 0f : Mathf.Repeat(Time.unscaledTime * 0.6f, 1f);
                var size = tourBtn.rect.rect.size;
                tourPulse.rectTransform.sizeDelta = size + Vector2.one * (20f + k * 50f);
                tourPulse.color = new Color(theme.accent.r, theme.accent.g, theme.accent.b, (1f - k) * 0.45f);
            }
            UpdateDimensions();
            UpdateSpotlight();
        }

        // ------------------------------------------------------------------ stepper

        private List<OptionCategory> VisibleCategories() =>
            manager.Definition == null ? new List<OptionCategory>() : manager.Definition.categories.Where(c => !c.options.TrueForAll(o => o.hidden)).ToList();

        private void UpdateStepper()
        {
            if (stepperLabel == null || manager.Definition == null) return;
            var cats = VisibleCategories();
            int i = cats.FindIndex(c => c.id == activeCategory);
            if (i < 0 || cats.Count == 0) return;
            stepperLabel.text = $"STEP {i + 1} OF {cats.Count}";
            stepperFill.anchorMax = new Vector2((i + 1f) / cats.Count, 1f);
            prevStepBtn.button.interactable = i > 0;
            nextStepBtn.label.text = i < cats.Count - 1 ? "Next: " + cats[i + 1].displayName : "Review & quote";
        }

        private void StepCategory(int dir)
        {
            var cats = VisibleCategories();
            int i = cats.FindIndex(c => c.id == activeCategory);
            int j = i + dir;
            if (j >= cats.Count) { ShowSummary(true); return; }
            if (j < 0) return;
            OpenCategory(cats[j].id);
        }

        // ------------------------------------------------------------------ dimensions overlay

        private void UpdateDimensions()
        {
            if (dimsLayer == null) return;
            var group = dimsLayer.GetComponent<CanvasGroup>();
            var camCtl = manager.cameraController;
            bool visible = showDims && manager.Rig != null && camCtl != null && !camCtl.IsInterior;
            group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            if (group.alpha <= 0.001f) return;
            var rig = manager.Rig.transform;
            var lb = dimsBounds;
            if (lb.size.sqrMagnitude < 0.01f) lb = dimsBounds = VehicleRig.CalculateLocalBounds(rig);
            var cam = camCtl.Camera;
            Vector3 W(float x, float y, float z) => rig.TransformPoint(new Vector3(x, y, z));
            float y0 = lb.min.y + 0.02f;
            var camLocal = rig.InverseTransformPoint(cam.transform.position);
            // Draw on the sides facing the camera, slightly offset from the body.
            float sx = camLocal.x >= lb.center.x ? lb.max.x + 0.25f : lb.min.x - 0.25f;
            float sz = camLocal.z >= lb.center.z ? lb.max.z + 0.25f : lb.min.z - 0.25f;
            float hx = camLocal.x >= lb.center.x ? lb.min.x - 0.15f : lb.max.x + 0.15f;
            var segs = new[]
            {
                (W(sx, y0, lb.min.z), W(sx, y0, lb.max.z), lb.size.z),
                (W(lb.min.x, y0, sz), W(lb.max.x, y0, sz), lb.size.x),
                (W(hx, lb.min.y, sz), W(hx, lb.max.y, sz), lb.size.y),
            };
            for (int i = 0; i < dimLines.Count; i++)
            {
                var (a, b, len) = segs[i];
                var sa = cam.WorldToScreenPoint(a); var sb = cam.WorldToScreenPoint(b);
                bool ok = sa.z > 0.1f && sb.z > 0.1f;
                dimLines[i].line.gameObject.SetActive(ok);
                dimLines[i].label.gameObject.SetActive(ok);
                if (!ok) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(dimsLayer, sa, null, out var la);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(dimsLayer, sb, null, out var lbp);
                var off = dimsLayer.rect.size * 0.5f;
                la += off; lbp += off;
                var d = lbp - la;
                dimLines[i].line.anchoredPosition = la;
                dimLines[i].line.sizeDelta = new Vector2(d.magnitude, 2);
                dimLines[i].line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                dimLines[i].label.anchoredPosition = (la + lbp) * 0.5f;
                dimLines[i].text.text = len.ToString("0.00") + " m";
            }
        }

        // ------------------------------------------------------------------ inspire me

        private void InspireMe()
        {
            var def = manager.Definition;
            if (def == null) return;
            var rnd = new System.Random();
            foreach (var cat in def.categories)
            {
                if (cat.selection != SelectionMode.Single) continue;
                var opts = cat.options.Where(o => !o.hidden).ToList();
                if (opts.Count < 2) continue;
                var pick = opts[rnd.Next(opts.Count)];
                if (!manager.IsSelected(cat.id, pick.id)) manager.Select(cat.id, pick.id);
            }
            // Spin round to show it off.
            var cam = manager.cameraController;
            if (cam != null && manager.Rig != null)
            {
                var vp = manager.Rig.viewpoints.Where(v => !v.interior).OrderBy(_ => rnd.Next()).FirstOrDefault();
                if (vp != null) { cam.GoTo(vp); HighlightView(vp.id); }
            }
            ShowToast("Here's an idea: " + def.FormatPrice(manager.TotalPrice) + ". Keep it, tweak it, or press Undo.", NoticeKind.Success);
        }

        // ------------------------------------------------------------------ garage + compare

        private string GarageKey => "SB_Garage_" + (manager.Definition != null ? manager.Definition.vehicleId : "vehicle");

        private SavedBuildList LoadBuilds()
        {
            try { return JsonUtility.FromJson<SavedBuildList>(PlayerPrefs.GetString(GarageKey, "")) ?? new SavedBuildList(); }
            catch { return new SavedBuildList(); }
        }

        private void StoreBuilds(SavedBuildList l)
        {
            PlayerPrefs.SetString(GarageKey, JsonUtility.ToJson(l));
            PlayerPrefs.Save();
        }

        private void ShowGarage(bool show)
        {
            if (show) FillGarage();
            garageModal.GetComponent<FadeGroup>().Show(show);
        }

        private void SaveCurrentBuild()
        {
            if (comparing) ToggleCompare();
            var l = LoadBuilds();
            l.builds.Insert(0, new SavedBuild
            {
                name = "Build " + (char)('A' + Mathf.Min(25, l.builds.Count)),
                code = manager.GetShareCode(),
                price = manager.TotalPrice,
                date = DateTime.Now.ToString("d MMM, HH:mm")
            });
            while (l.builds.Count > 6) l.builds.RemoveAt(l.builds.Count - 1);
            StoreBuilds(l);
            FillGarage();
            RefreshToolbar();
            ShowToast("Saved to My garage. Use Compare to switch between builds.", NoticeKind.Success);
        }

        private void FillGarage()
        {
            if (garageList == null) return;
            UIKit.Clear(garageList);
            var l = LoadBuilds();
            if (l.builds.Count == 0)
            {
                UIKit.Text(garageList, "No saved builds yet. Configure your vehicle, then press Save current build.", theme, 15, theme.textMuted);
                return;
            }
            for (int i = 0; i < l.builds.Count; i++)
            {
                var b = l.builds[i];
                int index = i;
                var row = UIKit.Rect("Build", garageList);
                UIKit.Panel(row, theme.card, theme.cornerRadius);
                UIKit.HLayout(row, 10, new RectOffset(18, 12, 10, 10));
                UIKit.Size(row, -1, 64);
                var col = UIKit.Rect("Col", row);
                UIKit.VLayout(col, 0);
                UIKit.Size(col, -1, -1, 1);
                UIKit.Text(col, b.name, theme, 18, theme.text, FontStyles.Bold);
                UIKit.Text(col, b.date, theme, 12, theme.textMuted);
                var price = UIKit.Text(row, manager.Definition != null ? manager.Definition.FormatPrice(b.price) : b.price.ToString("0"), theme, 16, theme.accent, FontStyles.Bold, TextAlignmentOptions.Right);
                price.enableWordWrapping = false;
                UIKit.Size(price, 130, 30);
                UIKit.Button(row, "Load", theme, UIKit.ButtonStyle.Secondary, () =>
                {
                    if (comparing) { comparing = false; compareStash = null; }
                    manager.ApplyShareCode(LoadBuilds().builds[index].code);
                    ShowGarage(false);
                    ShowToast(b.name + " loaded.", NoticeKind.Success);
                }, 14, 36);
                UIKit.Button(row, "Delete", theme, UIKit.ButtonStyle.Ghost, () =>
                {
                    var list = LoadBuilds();
                    if (index < list.builds.Count) list.builds.RemoveAt(index);
                    StoreBuilds(list);
                    FillGarage();
                    RefreshToolbar();
                }, 13, 36);
            }
        }

        /// <summary>A/B: flip between the current build and the most recently saved one (price difference shown).</summary>
        private void ToggleCompare()
        {
            if (comparing)
            {
                comparing = false;
                if (compareStash != null) manager.ApplyConfiguration(compareStash, false);
                compareStash = null;
                ShowToast("Back to your current build.", NoticeKind.Info);
            }
            else
            {
                var l = LoadBuilds();
                if (l.builds.Count == 0) { ShowToast("Save a build in My garage first, then compare.", NoticeKind.Warning); return; }
                float before = manager.TotalPrice;
                compareStash = manager.GetConfiguration();
                if (!manager.ApplyShareCode(l.builds[0].code)) { compareStash = null; return; }
                comparing = true;
                float diff = manager.TotalPrice - before;
                ShowToast($"Showing {l.builds[0].name}: {manager.Definition.FormatPrice(diff, true)} vs your current build.", NoticeKind.Info);
            }
            RefreshToolbar();
        }

        private void CloseExtrasModals()
        {
            if (garageModal != null) garageModal.GetComponent<FadeGroup>().Show(false);
        }

        // ================================================================== GUIDED TOUR

        private void ToggleTour()
        {
            if (TourRunning) StopTour(); else StartTour();
        }

        public void StartTour()
        {
            if (manager == null || manager.Rig == null || TourRunning) return;
            if (showcase != null && showcase.IsPlaying) showcase.Stop();
            tourPaused = false; tourSkip = false;
            tourPauseBtn.label.text = "Pause";
            tourRoutine = StartCoroutine(TourRoutine());
            tourCard.GetComponent<FadeGroup>().Show(true);
            ConfiguratorAudio.MusicOn(true);
            ConfiguratorAudio.Success();
            RefreshToolbar();
        }

        public void StopTour()
        {
            if (!TourRunning) return;
            StopCoroutine(tourRoutine);
            tourRoutine = null;
            EndTourCleanup();
        }

        private ConfigurationState tourStartConfig;
        private int tourStartEnv;
        private bool tourStartLights, tourStartHotspots, tourStartRotate, tourStartDims;

        private void EndTourCleanup()
        {
            WebBridge.StopSpeech();
            ConfiguratorAudio.MusicOn(false);
            Spot(null);
            tourCard.GetComponent<FadeGroup>().Show(false);
            if (manager != null)
            {
                if (tourStartConfig != null) manager.ApplyConfiguration(tourStartConfig, false);
                var cam = manager.cameraController;
                if (cam != null)
                {
                    if (cam.IsInterior) ToggleInterior();
                    cam.autoRotate = tourStartRotate;
                    cam.idleSecondsBeforeAutoRotate = 8f;
                }
                manager.SetAllPartsOpen(false);
                manager.SetLights(tourStartLights);
                var env = manager.environment;
                if (env != null && tourStartEnv >= 0 && env.CurrentIndex != tourStartEnv) env.Apply(tourStartEnv);
            }
            showHotspots = tourStartHotspots;
            showDims = tourStartDims;
            ShowSummary(false);
            ShowGarage(false);
            infoCard.GetComponent<FadeGroup>().Show(false);
            if (envDock != null) envDock.gameObject.SetActive(false);
            tourStartConfig = null;
            RefreshToolbar();
        }

        private float tourProgress;

        private IEnumerator TourRoutine()
        {
            var def = manager.Definition;
            var rig = manager.Rig;
            var cam = manager.cameraController;
            var env = manager.environment;
            tourStartConfig = manager.GetConfiguration();
            tourStartEnv = env != null ? env.CurrentIndex : -1;
            tourStartLights = manager.LightsOn;
            tourStartHotspots = showHotspots;
            tourStartRotate = cam != null && cam.autoRotate;
            tourStartDims = showDims;
            if (cam != null) { cam.autoRotate = false; cam.idleSecondsBeforeAutoRotate = 9999f; }
            showDims = false;
            ShowSummary(false);

            var cats = VisibleCategories();
            var exterior = rig.viewpoints.Where(v => !v.interior).ToList();
            var interior = rig.viewpoints.Where(v => v.interior).ToList();
            var hotspots = rig.Hotspots ?? new Hotspot[0];
            int total = 9 + cats.Count + (interior.Count > 0 ? 1 : 0) + (env != null && env.presets.Count > 1 ? 1 : 0) + (hotspots.Length > 0 ? 1 : 0) + (rig.AnimatedParts.Length > 0 ? 1 : 0);
            int step = 0;

            IEnumerator Say(string title, string body, RectTransform target = null)
            {
                step++;
                tourProgress = step / (float)total;
                tourStep.text = $"STEP {step} OF {total}";
                tourTitle.text = title;
                tourBody.text = body;
                tourBody.maxVisibleCharacters = 0;
                Spot(target);
                ConfiguratorAudio.Chime();
                if (tourVoice && WebBridge.CanSpeak) { WebBridge.Speak(title + ". " + body); ConfiguratorAudio.Duck((title.Length + body.Length) * 0.065f + 0.5f); }
                // Type-on effect.
                int len = body.Length;
                for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / Mathf.Clamp(len * 0.018f, 0.4f, 1.4f))
                {
                    tourBody.maxVisibleCharacters = Mathf.RoundToInt(len * t);
                    if (tourSkip) break;
                    yield return null;
                }
                tourBody.maxVisibleCharacters = 99999;
            }

            IEnumerator Hold(float seconds)
            {
                // Reading time scales with the text; Pause freezes, Next step skips.
                float t = 0f;
                while (t < seconds)
                {
                    if (tourSkip) break;
                    if (!tourPaused) t += Time.unscaledDeltaTime;
                    yield return null;
                }
                tourSkip = false;
            }

            IEnumerator Drift(float seconds, float speed = 5f)
            {
                float t = 0f;
                while (t < seconds)
                {
                    if (tourSkip) break;
                    if (!tourPaused) { t += Time.unscaledDeltaTime; cam?.Nudge(speed * Time.unscaledDeltaTime, 0f); }
                    yield return null;
                }
                tourSkip = false;
            }

            void View(Viewpoint vp) { if (vp != null && cam != null) { cam.GoTo(vp); HighlightView(vp.id); } }

            // Demo in a light colour: dark paint hides the body lines, doors and details.
            void LightPaint()
            {
                foreach (var c in cats)
                {
                    if (!IsPaintCategory(c)) continue;
                    var light = BrightestOption(c);
                    if (light != null && !manager.IsSelected(c.id, light.id)) manager.Select(c.id, light.id);
                }
            }
            LightPaint();

            // 1. Welcome
            View(rig.GetViewpoint(def.defaultViewpoint) ?? exterior.FirstOrDefault());
            yield return Say($"Welcome to the {def.displayName}",
                $"This tour shows you everything the {theme.brandName} configurator can do. Sit back: it runs by itself. You can pause, skip a step or end the tour at any time.", tourBtn.rect);
            yield return Drift(5.5f);

            // 2. Camera views
            yield return Say("Every angle, one tap away",
                "These views jump the camera to the best angles: front, side, rear and details. You can also drag to orbit, scroll or pinch to zoom, and right-drag to pan.", viewRail);
            foreach (var vp in exterior.Take(4)) { View(vp); yield return Drift(2.6f, 4f); }

            // 3. Key figures
            yield return Say("The figures that matter",
                "Length, width and height are measured from the real 3D model, and the options counter updates live as you build.", statsRow);
            yield return Hold(4.5f);

            // 4. Every option category
            for (int ci = 0; ci < cats.Count; ci++)
            {
                var cat = cats[ci];
                OpenCategory(cat.id);
                var visible = cat.options.Where(o => !o.hidden).ToList();
                string sample = string.Join(", ", visible.Take(3).Select(o => o.displayName));
                yield return Say(cat.displayName,
                    cat.selection == SelectionMode.Multiple
                        ? $"Add as many as you like, for example {sample}. Each one appears on the vehicle instantly and the price updates live."
                        : $"Pick one. Watch the vehicle change as we try a few: {sample}.",
                    sidePanel);
                int tries = cat.selection == SelectionMode.Multiple ? Mathf.Min(2, visible.Count) : Mathf.Min(3, visible.Count);
                List<ConfigOption> order;
                if (IsPaintCategory(cat))
                {
                    // Show two other light/mid colours, then finish on the brightest (white), never on black.
                    var light = BrightestOption(cat);
                    order = visible.Where(o => o != light && Luma(o.swatch) > 0.35f).OrderByDescending(o => Luma(o.swatch)).Take(2).ToList();
                    if (light != null) order.Add(light);
                }
                else
                {
                    // Prefer lighter swatches (dark options show little), keep the tour's last pick visible.
                    order = visible.Where(o => !manager.IsSelected(cat.id, o.id))
                                   .OrderByDescending(o => o.swatch.a > 0.01f ? Luma(o.swatch) : 0.5f).Take(tries).ToList();
                }
                foreach (var o in order)
                {
                    var card = cards.FirstOrDefault(c => c.option == o);
                    if (card != null) { Spot(card.rect); ShowDetail(o); }
                    manager.Select(cat.id, o.id);
                    yield return Drift(2.2f, 3f);
                }
                Spot(stepNav);
                yield return Hold(0.8f);
            }
            LightPaint();

            // 5. Price + finance
            yield return Say("Transparent pricing",
                "The total updates as you choose, with a monthly finance estimate underneath. Packages apply their discounts automatically, and conflicting options are resolved for you.", priceBlock);
            yield return Hold(5f);

            // 6. Undo / redo
            if (manager.CanUndo)
            {
                yield return Say("Change your mind freely",
                    "Undo and Redo step through every change you've made. Ctrl+Z works too. Reset brings back the standard specification.", undoBtn.rect);
                manager.Undo(); yield return Hold(1.6f);
                Spot(redoBtn.rect); manager.Redo(); yield return Hold(1.6f);
            }

            // 7. Hotspots
            if (hotspots.Length > 0)
            {
                showHotspots = true;
                yield return Say("Discover the features",
                    "These glowing markers sit on the vehicle. Tap one to fly the camera to that feature and read about it.", hotspotBtn.rect);
                foreach (var hs in hotspots.Take(3))
                {
                    OpenHotspot(hs);
                    Spot(infoCard);
                    yield return Hold(3.2f);
                }
                infoCard.GetComponent<FadeGroup>().Show(false);
            }

            // 8. Doors
            if (rig.AnimatedParts.Length > 0)
            {
                View(exterior.FirstOrDefault(v => v.id.Contains("side")) ?? exterior.FirstOrDefault());
                yield return Say("Open it up",
                    "Open every door, hatch and tailgate with one button, or click a door on the vehicle itself.", doorsBtn.rect);
                manager.SetAllPartsOpen(true);
                yield return Drift(4f, 3f);
                manager.SetAllPartsOpen(false);
                yield return Hold(1f);
            }

            // 9. Lights
            yield return Say("Lights on",
                "Switch the headlights, light bar and ambient LEDs on to see the vehicle's signature lighting.", lightsBtn.rect);
            manager.SetLights(true);
            View(exterior.FirstOrDefault(v => v.id.Contains("front")) ?? exterior.FirstOrDefault());
            yield return Drift(3.5f, 3f);
            manager.SetLights(tourStartLights);

            // 10. Interior
            if (interior.Count > 0)
            {
                yield return Say("Step inside",
                    "Walk into the cabin. The interior lights itself so every surface is clear. Drag to look around and pick a spot from the view list.", interiorBtn.rect);
                ToggleInterior();
                yield return Hold(2.5f);
                foreach (var vp in interior.Take(4)) { View(vp); yield return Drift(3f, 7f); }
                ToggleInterior();
                yield return Hold(1.8f);
            }

            // 11. Environments
            if (env != null && env.presets.Count > 1)
            {
                if (envDock == null || !envDock.gameObject.activeSelf) ToggleEnvironmentDock();
                yield return Say("See it in the real world",
                    "Move the vehicle between the studio, the garage, an open road at day, golden hour and blue hour, and night. The lighting and reflections change with each one.", envDock);
                View(exterior.FirstOrDefault(v => v.id.Contains("34")) ?? exterior.FirstOrDefault());
                for (int i = 0; i < env.presets.Count; i++)
                {
                    if (env.presets[i] == null) continue;
                    env.Apply(i);
                    RefreshToolbar();
                    yield return Drift(3.2f, 4f);
                }
                if (tourStartEnv >= 0) env.Apply(tourStartEnv);
                if (envDock != null && envDock.gameObject.activeSelf) ToggleEnvironmentDock();
                yield return Hold(1f);
            }

            // 12. Dimensions
            View(exterior.FirstOrDefault(v => v.id.Contains("34")) ?? exterior.FirstOrDefault());
            showDims = true; RefreshToolbar();
            yield return Say("Will it fit?",
                "The dimensions overlay draws the exact length, width and height on the vehicle, so you can check it against your garage or parking space.", dimsBtn.rect);
            yield return Drift(5f, 4f);
            showDims = false; RefreshToolbar();

            // 13. Inspire me
            yield return Say("Need inspiration?",
                "Inspire me creates a complete random build, a quick way to find a combination you hadn't thought of.", inspireBtn.rect);
            InspireMe();
            yield return Drift(3f, 4f);
            LightPaint(); // keep showing the van in white for the rest of the demo
            yield return Hold(1f);

            // 14. Garage + compare
            yield return Say("Save and compare",
                "My garage keeps your favourite builds on this device. Compare flips between your current build and a saved one, and shows the price difference.", garageBtn.rect);
            ShowGarage(true);
            Spot(garageModal.Find("Card") as RectTransform);
            yield return Hold(4f);
            ShowGarage(false);

            // 15. 360 + showcase + photo
            yield return Say("Present it like a pro",
                "360° spin turns the vehicle on its own, and Showcase plays a cinematic presentation. Photo saves a high-resolution image of your build.", rotateBtn.rect);
            if (cam != null) cam.autoRotate = true;
            yield return Hold(2f);
            Spot(showcaseBtn.rect); yield return Hold(2f);
            if (cam != null) cam.autoRotate = false;

            // 16. Summary + quote
            yield return Say("Your build, ready to send",
                "The summary lists every option with its price. Copy a link that opens exactly this build, save an image, or send a quote request to the dealer.", null);
            ShowSummary(true);
            Spot(summaryModal.Find("Card") as RectTransform);
            yield return Hold(6f);
            ShowSummary(false);

            // 17. Finish
            tourStartConfig = tourStartConfig ?? manager.GetConfiguration();
            View(rig.GetViewpoint(def.defaultViewpoint) ?? exterior.FirstOrDefault());
            yield return Say("Now it's your turn",
                "Your own configuration has been restored. Start with the first category on the right, and replay this tour any time.", sidePanel);
            yield return Hold(5f);

            tourRoutine = null;
            EndTourCleanup();
            OpenCategory(cats.FirstOrDefault()?.id, false);
        }

        private static float Luma(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

        private static bool IsPaintCategory(OptionCategory c) =>
            c.selection == SelectionMode.Single &&
            (c.id.Contains("paint") || c.options.Any(o => o.actions.Any(a => a.type == OptionActionType.SetPaint)));

        /// <summary>The lightest colour in a category (white / silver), by swatch brightness and name.</summary>
        private static ConfigOption BrightestOption(OptionCategory c)
        {
            return c.options.Where(o => !o.hidden)
                .OrderByDescending(o => Luma(o.swatch) + (o.displayName.ToLowerInvariant().Contains("white") ? 0.3f : 0f))
                .FirstOrDefault();
        }

        // ------------------------------------------------------------------ spotlight

        private void Spot(RectTransform target)
        {
            spotTarget = target;
        }

        private void UpdateSpotlight()
        {
            if (spotlight == null) return;
            var group = spotlight.GetComponent<CanvasGroup>();
            bool on = TourRunning && spotTarget != null && spotTarget.gameObject.activeInHierarchy;
            group.alpha = Mathf.MoveTowards(group.alpha, on ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            if (tourProgressFill != null) tourProgressFill.anchorMax = new Vector2(Mathf.MoveTowards(tourProgressFill.anchorMax.x, tourProgress, Time.unscaledDeltaTime * 0.5f), 1f);
            if (!on) return;
            var corners = new Vector3[4];
            spotTarget.GetWorldCorners(corners);
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, RectTransformUtility.WorldToScreenPoint(cam, corners[0]), cam, out var min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, RectTransformUtility.WorldToScreenPoint(cam, corners[2]), cam, out var max);
            float pulse = 6f + Mathf.Sin(Time.unscaledTime * 4f) * 3f;
            var targetPos = (min + max) * 0.5f;
            var targetSize = (max - min) + Vector2.one * (pulse * 2f);
            float k = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
            spotlight.anchoredPosition = group.alpha < 0.05f ? targetPos : Vector2.Lerp(spotlight.anchoredPosition, targetPos, k);
            spotlight.sizeDelta = group.alpha < 0.05f ? targetSize : Vector2.Lerp(spotlight.sizeDelta, targetSize, k);
            spotlight.SetAsLastSibling();
            tourCard.SetAsLastSibling();
        }
    }
}
