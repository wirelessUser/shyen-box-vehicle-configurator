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

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AppFanMedia.ShyenBox.Configurator.UI
{
    /// <summary>
    /// Generates the complete SHYEN BOX configurator interface from the active <see cref="VehicleDefinition"/>:
    /// branded intro, header with live price, category tabs and option cards, camera view rail, action
    /// toolbar, feature hotspots, summary / quote screen and notifications. Adapts to portrait phones.
    /// No UI prefabs are needed: adding a category or option to the definition adds it to the UI.
    /// </summary>
    public partial class ConfiguratorUI : MonoBehaviour
    {
        public ConfiguratorTheme theme;
        public ConfiguratorManager manager;
        public ScreenshotService screenshots;
        public QualityManager quality;
        public ShowcaseDirector showcase;
        public bool showIntro = true;
        public bool showHotspots = true;

        private Canvas canvas;
        private RectTransform root, hud, sidePanel, viewRail, toolbar, headerLeft, priceBlock, hotspotLayer, toastStack;
        private TextMeshProUGUI vehicleName, vehicleTagline, priceText, priceCaption, categoryTitle, categoryHint, detailTitle, detailPrice, detailBody;
        private RectTransform tabsContent, optionsContent;
        private ScrollRect optionsScroll;
        private Image fadeOverlay;
        private RectTransform summaryModal, summaryList, infoCard;
        private TextMeshProUGUI summaryTotal, infoTitle, infoBody;
        private UIKit.ButtonRefs interiorBtn;
        private RectTransform envDock;
        private readonly List<(UIKit.ButtonRefs button, Image ring)> envCards = new List<(UIKit.ButtonRefs, Image)>();
        private readonly List<Viewpoint> viewButtonPoints = new List<Viewpoint>();
        private float envFade;
        private bool lightsBeforeInterior;
        private bool hintShown;
        private UIKit.ButtonRefs undoBtn, redoBtn, showcaseBtn, doorsBtn, lightsBtn, rotateBtn, hotspotBtn, envBtn, qualityBtn, modelBtn;
        private readonly List<UIKit.ButtonRefs> tabButtons = new List<UIKit.ButtonRefs>();
        private readonly List<UIKit.ButtonRefs> viewButtons = new List<UIKit.ButtonRefs>();
        private readonly List<OptionCard> cards = new List<OptionCard>();
        private readonly List<HotspotMarker> markers = new List<HotspotMarker>();

        private string activeCategory;
        private CanvasGroup hudGroup;
        private float hudTarget = 1f;
        private bool introRunning;
        private float shownPrice;
        private bool portrait;
        private Vector2 lastScreen;

        private class OptionCard
        {
            public string category;
            public ConfigOption option;
            public RectTransform rect;
            public Image background;
            public Image ring;
            public Image check;
        }

        private class HotspotMarker
        {
            public Hotspot hotspot;
            public RectTransform rect;
            public Image pulse;
            public CanvasGroup group;
        }

        // ================================================================== Lifecycle

        private void Awake()
        {
            ShyenBoxAttribution.Ensure();
            if (theme == null) theme = ConfiguratorTheme.CreateDefault();
            if (manager == null) manager = FindObjectOfType<ConfiguratorManager>();
            if (screenshots == null) screenshots = FindObjectOfType<ScreenshotService>();
            if (quality == null) quality = FindObjectOfType<QualityManager>();
            if (showcase == null) showcase = FindObjectOfType<ShowcaseDirector>();
            EnsureEventSystem();
            BuildCanvas();
        }

        private void OnEnable()
        {
            if (manager == null) return;
            manager.VehicleChanged += OnVehicleChanged;
            manager.ConfigurationChanged += OnConfigurationChanged;
            manager.Notice += ShowToast;
            if (manager.cameraController != null)
            {
                manager.cameraController.HotspotClicked += OpenHotspot;
                manager.cameraController.PartClicked += OnPartClicked;
                manager.cameraController.InteriorChanged += OnInteriorChanged;
            }
            if (manager.environment != null)
            {
                manager.environment.FadeChanged += OnFade;
                manager.environment.Changed += OnEnvironmentChanged;
            }
            if (screenshots != null) screenshots.Saved += OnScreenshotSaved;
            if (showcase != null) showcase.StateChanged += OnShowcase;
            if (manager.Definition != null) OnVehicleChanged();
        }

        private void OnDisable()
        {
            if (manager == null) return;
            manager.VehicleChanged -= OnVehicleChanged;
            manager.ConfigurationChanged -= OnConfigurationChanged;
            manager.Notice -= ShowToast;
            if (manager.cameraController != null)
            {
                manager.cameraController.HotspotClicked -= OpenHotspot;
                manager.cameraController.PartClicked -= OnPartClicked;
                manager.cameraController.InteriorChanged -= OnInteriorChanged;
            }
            if (manager.environment != null)
            {
                manager.environment.FadeChanged -= OnFade;
                manager.environment.Changed -= OnEnvironmentChanged;
            }
            if (screenshots != null) screenshots.Saved -= OnScreenshotSaved;
            if (showcase != null) showcase.StateChanged -= OnShowcase;
        }

        private void OnShowcase(bool playing)
        {
            // Cinematic mode: hide the interface so the vehicle fills the screen.
            if (hudGroup == null) hudGroup = hud.GetComponent<CanvasGroup>();
            if (hudGroup == null) hudGroup = hud.gameObject.AddComponent<CanvasGroup>();
            hudTarget = playing ? 0f : 1f;
            hudGroup.blocksRaycasts = !playing;
            RefreshToolbar();

        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindObjectOfType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(es);
        }

        // ================================================================== Build

        private void BuildCanvas()
        {
            var go = new GameObject("SHYEN BOX UI", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            canvas.pixelPerfect = false;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.6f;
            go.AddComponent<GraphicRaycaster>();
            root = (RectTransform)go.transform;

            // Cinematic gradients top and bottom keep text readable over any background.
            var topShade = UIKit.Rect("TopShade", root);
            topShade.anchorMin = new Vector2(0, 1); topShade.anchorMax = new Vector2(1, 1); topShade.pivot = new Vector2(0.5f, 1);
            topShade.sizeDelta = new Vector2(0, 260); topShade.anchoredPosition = Vector2.zero;
            var ts = UIKit.Plain(topShade, new Color(0, 0, 0, 0.55f)); ts.sprite = UIKit.VerticalFade;
            var bottomShade = UIKit.Rect("BottomShade", root);
            bottomShade.anchorMin = new Vector2(0, 0); bottomShade.anchorMax = new Vector2(1, 0); bottomShade.pivot = new Vector2(0.5f, 0);
            bottomShade.sizeDelta = new Vector2(0, 220); bottomShade.anchoredPosition = Vector2.zero;
            var bs = UIKit.Plain(bottomShade, new Color(0, 0, 0, 0.5f)); bs.sprite = UIKit.VerticalFade; bottomShade.localScale = new Vector3(1, -1, 1);

            hotspotLayer = UIKit.Stretch(UIKit.Rect("Hotspots", root));
            hud = UIKit.Stretch(UIKit.Rect("HUD", root));

            BuildHeader();
            BuildSidePanel();
            BuildViewRail();
            BuildToolbar();
            BuildInfoCard();
            BuildToasts();
            BuildSummary();
            BuildExtras();

            var fade = UIKit.Stretch(UIKit.Rect("Fade", root));
            fadeOverlay = UIKit.Plain(fade, new Color(0.02f, 0.02f, 0.025f, 0f));
            fadeOverlay.raycastTarget = false;

            if (showIntro) StartCoroutine(Intro());
            ApplyLayout(true);
        }

        private void BuildHeader()
        {
            headerLeft = UIKit.Anchor(UIKit.Rect("Header", hud), new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -36), new Vector2(760, 320));
            UIKit.VLayout(headerLeft, 2);

            if (theme.logo != null)
            {
                var logo = UIKit.Rect("Logo", headerLeft);
                var img = logo.gameObject.AddComponent<Image>();
                img.sprite = theme.logo;
                img.preserveAspect = true;
                img.raycastTarget = false;
                UIKit.Size(img, 220, 44);
            }
            else
            {
                var brand = UIKit.Text(headerLeft, Wordmark(), theme, 30, theme.text, FontStyles.Bold, TextAlignmentOptions.Left, "Brand");
                brand.characterSpacing = 18;
                brand.enableWordWrapping = false;
            }
            var sub = UIKit.Text(headerLeft, theme.brandSubtitle, theme, 12, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.Left, "BrandSub");
            sub.characterSpacing = 40;

            var spacer = UIKit.Rect("Spacer", headerLeft);
            UIKit.Size(spacer, -1, 18);

            vehicleName = UIKit.Text(headerLeft, "", theme, 46, theme.text, FontStyles.Bold, TextAlignmentOptions.Left, "VehicleName");
            vehicleName.enableWordWrapping = false;
            vehicleTagline = UIKit.Text(headerLeft, "", theme, 18, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.Left, "Tagline");

            modelBtn = UIKit.Button(headerLeft, "Change model", theme, UIKit.ButtonStyle.Chip, () =>
            {
                if (manager.vehicles.Count > 1) manager.LoadVehicle((manager.VehicleIndex + 1) % manager.vehicles.Count);
            }, 14, 32);
            modelBtn.rect.GetComponent<LayoutElement>().flexibleWidth = 0;
            var modelFit = modelBtn.rect.gameObject.AddComponent<ContentSizeFitter>();
            modelFit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            BuildHeaderExtras();

            // Price block, top-right (moves with the side panel).
            priceBlock = UIKit.Rect("Price", hud);
            UIKit.VLayout(priceBlock, 0, null, TextAnchor.UpperRight);
            priceCaption = UIKit.Text(priceBlock, "TOTAL PRICE", theme, 12, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.Right, "Caption");
            priceCaption.characterSpacing = 30;
            priceText = UIKit.Text(priceBlock, "", theme, 40, theme.text, FontStyles.Bold, TextAlignmentOptions.Right, "Amount");
            priceText.enableWordWrapping = false;
            BuildPriceExtras();
        }

        private string Wordmark()
        {
            // "SHYEN BOX" -> "SHYEN" in white, last word in the brand accent.
            string brand = string.IsNullOrEmpty(theme.brandName) ? "SHYEN BOX" : theme.brandName;
            int space = brand.LastIndexOf(' ');
            string hex = ColorUtility.ToHtmlStringRGB(theme.accent);
            return space > 0 ? brand.Substring(0, space) + " <color=#" + hex + ">" + brand.Substring(space + 1) + "</color>" : brand;
        }

        private void BuildSidePanel()
        {
            sidePanel = UIKit.Rect("SidePanel", hud);
            UIKit.Panel(sidePanel, theme.panel, theme.cornerRadius * 1.4f);
            UIKit.Glass(sidePanel, theme.cornerRadius * 1.4f);
            var v = UIKit.VLayout(sidePanel, 14, new RectOffset(26, 26, 26, 22));

            // Category tabs (horizontal scroll).
            var tabs = UIKit.Rect("Tabs", sidePanel);
            UIKit.Size(tabs, -1, 42);
            tabsContent = UIKit.ScrollView(tabs, true, out _);
            UIKit.HLayout(tabsContent, 8);

            categoryTitle = UIKit.Text(sidePanel, "", theme, 30, theme.text, FontStyles.Bold, TextAlignmentOptions.Left, "CategoryTitle");
            categoryHint = UIKit.Text(sidePanel, "", theme, 14, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.Left, "CategoryHint");

            var optionsRoot = UIKit.Rect("Options", sidePanel);
            UIKit.Size(optionsRoot, -1, 100, 1, 1);
            optionsContent = UIKit.ScrollView(optionsRoot, false, out optionsScroll);
            var grid = optionsContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.spacing = new Vector2(12, 12);
            grid.padding = new RectOffset(0, 0, 4, 12);
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;

            // Detail of the hovered / selected option.
            var detail = UIKit.Rect("Detail", sidePanel);
            UIKit.Panel(detail, new Color(1, 1, 1, 0.04f), theme.cornerRadius);
            UIKit.VLayout(detail, 4, new RectOffset(18, 18, 14, 14));
            var row = UIKit.Rect("Row", detail);
            UIKit.HLayout(row, 8);
            detailTitle = UIKit.Text(row, "", theme, 19, theme.text, FontStyles.Bold, TextAlignmentOptions.Left, "Title");
            UIKit.Size(detailTitle, -1, -1, 1);
            detailPrice = UIKit.Text(row, "", theme, 17, theme.accent, FontStyles.Bold, TextAlignmentOptions.Right, "Price");
            detailPrice.enableWordWrapping = false;
            detailBody = UIKit.Text(detail, "", theme, 14, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.TopLeft, "Body");
            detailBody.maxVisibleLines = 3;

            var actions = UIKit.Rect("Actions", sidePanel);
            UIKit.HLayout(actions, 10).childForceExpandWidth = true;
            UIKit.Size(actions, -1, 50);
            var sum = UIKit.Button(actions, "Summary", theme, UIKit.ButtonStyle.Secondary, () => ShowSummary(true), 17, 50);
            UIKit.Size(sum.rect, -1, -1, 1);
            var quote = UIKit.Button(actions, "Request quote", theme, UIKit.ButtonStyle.Primary, () => ShowSummary(true), 17, 50);
            UIKit.Size(quote.rect, -1, -1, 1.4f);
        }

        private void BuildViewRail()
        {
            viewRail = UIKit.Rect("ViewRail", hud);
            UIKit.Panel(viewRail, theme.panel, theme.cornerRadius * 1.2f);
            UIKit.Glass(viewRail, theme.cornerRadius * 1.2f);
            UIKit.VLayout(viewRail, 6, new RectOffset(8, 8, 10, 10), TextAnchor.MiddleCenter);
            var fit = viewRail.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private void BuildToolbar()
        {
            toolbar = UIKit.Rect("Toolbar", hud);
            UIKit.Panel(toolbar, theme.panel, 30);
            UIKit.Glass(toolbar, 30);
            var content = UIKit.ScrollView(toolbar, true, out _);
            UIKit.HLayout(content, 6, new RectOffset(10, 10, 8, 8), TextAnchor.MiddleCenter);

            showcaseBtn = Tool(content, "Showcase", () => showcase?.Toggle());
            interiorBtn = Tool(content, "Step inside", ToggleInterior);
            doorsBtn = Tool(content, "Open doors", () => manager.ToggleAllParts());
            lightsBtn = Tool(content, "Lights", () => manager.ToggleLights());
            rotateBtn = Tool(content, "360° spin", () =>
            {
                var cam = manager.cameraController;
                if (cam == null) return;
                cam.autoRotate = !cam.autoRotate;
                cam.idleSecondsBeforeAutoRotate = cam.autoRotate ? 0.5f : 8f;
                RefreshToolbar();
            });
            hotspotBtn = Tool(content, "Features", () => { showHotspots = !showHotspots; RefreshToolbar(); });
            envBtn = Tool(content, "Scene", ToggleEnvironmentDock);
            BuildToolbarExtras(content);
            Tool(content, "Photo", () => screenshots?.Capture());
            qualityBtn = Tool(content, "Quality", () => { quality?.CycleTier(); RefreshToolbar(); });
            Tool(content, "Fullscreen", () => Screen.fullScreen = !Screen.fullScreen);
            Separator(content);
            undoBtn = Tool(content, "Undo", () => manager.Undo());
            redoBtn = Tool(content, "Redo", () => manager.Redo());
            Tool(content, "Reset", () => manager.ResetToDefaults());
        }

        private UIKit.ButtonRefs Tool(Transform parent, string label, System.Action onClick)
        {
            return UIKit.Button(parent, label, theme, UIKit.ButtonStyle.Chip, onClick, 15, 40);
        }

        private void Separator(Transform parent)
        {
            var s = UIKit.Rect("Sep", parent);
            UIKit.Plain(s, theme.divider);
            UIKit.Size(s, 1, 26);
        }

        private void BuildInfoCard()
        {
            infoCard = UIKit.Rect("HotspotInfo", hud);
            UIKit.Panel(infoCard, theme.panelSolid, theme.cornerRadius);
            UIKit.Glass(infoCard, theme.cornerRadius, 0.14f);
            UIKit.VLayout(infoCard, 6, new RectOffset(22, 22, 18, 18));
            var fit = infoCard.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var accentBar = UIKit.Rect("Accent", infoCard);
            UIKit.Panel(accentBar, theme.accent, 2, false);
            UIKit.Size(accentBar, 36, 4, 0);
            infoTitle = UIKit.Text(infoCard, "", theme, 22, theme.text, FontStyles.Bold, TextAlignmentOptions.Left, "Title");
            infoBody = UIKit.Text(infoCard, "", theme, 15, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.TopLeft, "Body");
            var close = UIKit.Button(infoCard, "Close", theme, UIKit.ButtonStyle.Secondary, () => infoCard.GetComponent<FadeGroup>().Show(false), 14, 34);
            close.rect.GetComponent<LayoutElement>().flexibleWidth = 0;
            infoCard.gameObject.AddComponent<FadeGroup>().Show(false, true);
        }

        private void BuildToasts()
        {
            toastStack = UIKit.Rect("Toasts", hud);
            var v = UIKit.VLayout(toastStack, 8, null, TextAnchor.LowerLeft);
            v.childForceExpandWidth = false;
        }

        private void BuildSummary()
        {
            summaryModal = UIKit.Stretch(UIKit.Rect("Summary", root));
            var dim = UIKit.Plain(summaryModal, new Color(0, 0, 0, 0.6f), true);
            var dimBtn = summaryModal.gameObject.AddComponent<Button>();
            dimBtn.targetGraphic = dim;
            dimBtn.transition = Selectable.Transition.None;
            dimBtn.onClick.AddListener(() => ShowSummary(false));

            var card = UIKit.Anchor(UIKit.Rect("Card", summaryModal), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720, 820));
            UIKit.Panel(card, theme.panelSolid, theme.cornerRadius * 1.5f);
            card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None; // swallow clicks
            UIKit.VLayout(card, 12, new RectOffset(40, 40, 36, 32));

            var brand = UIKit.Text(card, Wordmark(), theme, 16, theme.text, FontStyles.Bold, TextAlignmentOptions.Left, "Brand");
            brand.characterSpacing = 18;
            var title = UIKit.Text(card, "Your configuration", theme, 34, theme.text, FontStyles.Bold, TextAlignmentOptions.Left, "Title");
            title.name = "SummaryTitle";

            var listRoot = UIKit.Rect("List", card);
            UIKit.Size(listRoot, -1, 200, 1, 1);
            summaryList = UIKit.ScrollView(listRoot, false, out _);
            UIKit.VLayout(summaryList, 2);

            var div = UIKit.Rect("Divider", card);
            UIKit.Plain(div, theme.divider);
            UIKit.Size(div, -1, 1);

            var totalRow = UIKit.Rect("Total", card);
            UIKit.HLayout(totalRow, 10);
            var tl = UIKit.Text(totalRow, "Total price", theme, 20, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.Left);
            UIKit.Size(tl, -1, -1, 1);
            summaryTotal = UIKit.Text(totalRow, "", theme, 34, theme.text, FontStyles.Bold, TextAlignmentOptions.Right);
            summaryTotal.enableWordWrapping = false;

            var buttons = UIKit.Rect("Buttons", card);
            UIKit.HLayout(buttons, 10).childForceExpandWidth = true;
            UIKit.Size(buttons, -1, 52);
            UIKit.Size(UIKit.Button(buttons, "Copy link", theme, UIKit.ButtonStyle.Secondary, CopyShareLink, 16, 52).rect, -1, -1, 1);
            UIKit.Size(UIKit.Button(buttons, "Save image", theme, UIKit.ButtonStyle.Secondary, () => { ShowSummary(false); screenshots?.Capture(); }, 16, 52).rect, -1, -1, 1);
            UIKit.Size(UIKit.Button(buttons, "Send request", theme, UIKit.ButtonStyle.Primary, () => { manager.RequestQuote(); ShowSummary(false); }, 16, 52).rect, -1, -1, 1.3f);

            var close = UIKit.Button(card, "Continue configuring", theme, UIKit.ButtonStyle.Ghost, () => ShowSummary(false), 15, 36);
            close.label.color = theme.textMuted;
            var credit = UIKit.Text(card, ShyenBoxAttribution.Credit, theme, 11, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.Center, "Credit");
            credit.characterSpacing = 6;

            summaryModal.gameObject.AddComponent<FadeGroup>().Show(false, true);
        }

        // ================================================================== Content

        private void OnVehicleChanged()
        {
            var def = manager.Definition;
            if (def == null) return;
            vehicleName.text = def.displayName;
            vehicleTagline.text = def.tagline;
            modelBtn.rect.gameObject.SetActive(manager.vehicles.Count > 1);
            shownPrice = manager.TotalPrice;

            UIKit.Clear(tabsContent);
            tabButtons.Clear();
            foreach (var cat in def.categories)
            {
                if (cat.options.TrueForAll(o => o.hidden)) continue;
                var id = cat.id;
                var b = UIKit.Button(tabsContent, cat.displayName, theme, UIKit.ButtonStyle.Chip, () => OpenCategory(id), 15, 38, id);
                tabButtons.Add(b);
            }

            UIKit.Clear(viewRail);
            viewButtons.Clear();
            viewButtonPoints.Clear();
            if (manager.Rig != null)
            {
                foreach (var vp in manager.Rig.viewpoints)
                {
                    var viewpoint = vp;
                    var b = UIKit.Button(viewRail, vp.displayName, theme, UIKit.ButtonStyle.Ghost, () =>
                    {
                        manager.cameraController?.GoTo(viewpoint);
                        HighlightView(viewpoint.id);
                    }, 14, 38, vp.id);
                    UIKit.Size(b.rect, 104, 38);
                    viewButtons.Add(b);
                    viewButtonPoints.Add(viewpoint);
                }
            }

            bool hasInside = manager.Rig != null && manager.Rig.viewpoints.Exists(v => v.interior);
            if (interiorBtn != null) interiorBtn.rect.gameObject.SetActive(hasInside);
            UpdateViewRailForSpace();
            BuildHotspots();
            string first = def.categories.Find(c => !c.options.TrueForAll(o => o.hidden))?.id;
            OpenCategory(first, false);
            HighlightView(def.defaultViewpoint);
            OnConfigurationChanged();
            RefreshExtras();
        }

        private void OpenCategory(string categoryId, bool moveCamera = true)
        {
            var def = manager.Definition;
            var cat = def?.GetCategory(categoryId);
            if (cat == null) return;
            activeCategory = categoryId;
            foreach (var b in tabButtons) UIKit.SetButtonActive(b, theme, b.rect.name == categoryId);

            categoryTitle.text = cat.displayName;
            categoryHint.text = (cat.section ?? "").ToUpperInvariant() + "  ·  " +
                (cat.selection == SelectionMode.Multiple ? "Choose any" : (cat.allowNone ? "Choose one or none" : "Choose one"));

            UIKit.Clear(optionsContent);
            cards.Clear();
            var grid = optionsContent.GetComponent<GridLayoutGroup>();
            float width = sidePanel.rect.width > 10 ? sidePanel.rect.width - 52f : theme.sidePanelWidth - 52f;
            float cellW = (width - grid.spacing.x) / 2f;
            grid.cellSize = new Vector2(cellW, 150);

            foreach (var opt in cat.options)
            {
                if (opt.hidden) continue;
                cards.Add(BuildCard(cat, opt));
            }
            optionsScroll.verticalNormalizedPosition = 1f;

            UpdateStepper();
            if (moveCamera && !string.IsNullOrEmpty(cat.focusViewpoint))
            {
                manager.cameraController?.GoTo(cat.focusViewpoint);
                HighlightView(cat.focusViewpoint);
            }
            RefreshCards();
        }

        private OptionCard BuildCard(OptionCategory cat, ConfigOption opt)
        {
            var rt = UIKit.Rect(opt.id, optionsContent);
            var bg = UIKit.Panel(rt, theme.card, theme.cornerRadius);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 2f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1.5f);
            btn.colors = colors;
            var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
            string catId = cat.id, optId = opt.id;
            btn.onClick.AddListener(() => manager.Select(catId, optId));
            rt.gameObject.AddComponent<HoverScale>();
            var hover = rt.gameObject.AddComponent<HoverRelay>();
            hover.Entered = () => ShowDetail(opt);
            hover.Exited = ShowSelectedDetail;

            // Visual: thumbnail, or a glossy paint swatch.
            var visual = UIKit.Anchor(UIKit.Rect("Visual", rt), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(64, 64));
            if (opt.thumbnail != null)
            {
                visual.sizeDelta = new Vector2(cardWidth(rt) - 28, 70);
                var img = visual.gameObject.AddComponent<Image>();
                img.sprite = opt.thumbnail;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            else if (opt.swatch.a > 0.01f)
            {
                var glow = UIKit.Anchor(UIKit.Rect("Glow", visual), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96, 96));
                var g = UIKit.Plain(glow, new Color(opt.swatch.r, opt.swatch.g, opt.swatch.b, 0.25f)); g.sprite = UIKit.SoftGlow;
                var sw = UIKit.Stretch(UIKit.Rect("Swatch", visual));
                var s = UIKit.Plain(sw, opt.swatch); s.sprite = UIKit.Circle;
                if (opt.swatchSecondary.a > 0.01f)
                {
                    var half = UIKit.Stretch(UIKit.Rect("Half", visual));
                    var h = UIKit.Plain(half, opt.swatchSecondary); h.sprite = UIKit.Circle;
                    h.type = Image.Type.Filled; h.fillMethod = Image.FillMethod.Horizontal; h.fillOrigin = 1; h.fillAmount = 0.5f;
                }
                var gl = UIKit.Stretch(UIKit.Rect("Gloss", visual));
                UIKit.Plain(gl, Color.white).sprite = UIKit.Gloss;
            }
            else
            {
                // Equipment without art: a monogram tile.
                var tile = UIKit.Stretch(UIKit.Rect("Tile", visual));
                UIKit.Panel(tile, new Color(1, 1, 1, 0.08f), 14, false);
                var mono = UIKit.Text(tile, Monogram(opt.displayName), theme, 24, theme.accent, FontStyles.Bold, TextAlignmentOptions.Center);
                UIKit.Stretch(mono.rectTransform);
            }

            var name = UIKit.Text(rt, opt.displayName, theme, 15, theme.text, FontStyles.Bold, TextAlignmentOptions.Center, "Name");
            UIKit.Anchor(name.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(cardWidth(rt) - 16, 40));
            name.maxVisibleLines = 2;
            name.enableAutoSizing = true; name.fontSizeMin = 11; name.fontSizeMax = 15;
            var price = UIKit.Text(rt, manager.Definition.FormatPrice(opt.price, true), theme, 13, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.Center, "Price");
            UIKit.Anchor(price.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(cardWidth(rt) - 16, 20));

            if (!string.IsNullOrEmpty(opt.badge))
            {
                var badge = UIKit.Anchor(UIKit.Rect("Badge", rt), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -10), new Vector2(0, 20));
                UIKit.Panel(badge, theme.accent, 10, false);
                var bt = UIKit.Text(badge, opt.badge.ToUpperInvariant(), theme, 10, theme.accentText, FontStyles.Bold, TextAlignmentOptions.Center);
                UIKit.Stretch(bt.rectTransform, 6, 6, 0, 0);
                badge.sizeDelta = new Vector2(bt.GetPreferredValues().x + 14, 20);
            }

            var ringRt = UIKit.Stretch(UIKit.Rect("Ring", rt));
            var ring = UIKit.Panel(ringRt, theme.accent, theme.cornerRadius, false);
            ring.sprite = UIKit.RoundedRing;

            var checkRt = UIKit.Anchor(UIKit.Rect("Check", rt), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -10), new Vector2(22, 22));
            var check = UIKit.Plain(checkRt, theme.accent); check.sprite = UIKit.Circle;
            // Check mark drawn from two bars (no dependency on font glyph coverage).
            var shortBar = UIKit.Anchor(UIKit.Rect("TickA", checkRt), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-3.5f, -1f), new Vector2(7, 2.6f));
            UIKit.Plain(shortBar, theme.accentText); shortBar.localRotation = Quaternion.Euler(0, 0, -45);
            var longBar = UIKit.Anchor(UIKit.Rect("TickB", checkRt), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(2f, 1f), new Vector2(12, 2.6f));
            UIKit.Plain(longBar, theme.accentText); longBar.localRotation = Quaternion.Euler(0, 0, 50);

            return new OptionCard { category = cat.id, option = opt, rect = rt, background = bg, ring = ring, check = check };
        }

        private float cardWidth(RectTransform card)
        {
            var grid = optionsContent.GetComponent<GridLayoutGroup>();
            return grid != null ? grid.cellSize.x : 170f;
        }

        private static string Monogram(string name)
        {
            if (string.IsNullOrEmpty(name)) return "•";
            var parts = name.Split(' ');
            string m = parts[0].Substring(0, 1);
            if (parts.Length > 1 && parts[1].Length > 0) m += parts[1].Substring(0, 1);
            return m.ToUpperInvariant();
        }

        private void RefreshCards()
        {
            foreach (var c in cards)
            {
                bool on = manager.IsSelected(c.category, c.option.id);
                c.ring.enabled = on;
                c.check.gameObject.SetActive(on);
                c.background.color = on ? new Color(theme.accent.r, theme.accent.g, theme.accent.b, 0.12f) : theme.card;
            }
            ShowSelectedDetail();
        }

        private void ShowDetail(ConfigOption opt)
        {
            if (opt == null) { detailTitle.text = detailPrice.text = detailBody.text = ""; return; }
            detailTitle.text = opt.displayName;
            detailPrice.text = manager.Definition.FormatPrice(opt.price, true);
            detailBody.text = string.IsNullOrEmpty(opt.description) ? " " : opt.description;
        }

        private void ShowSelectedDetail()
        {
            var cat = manager.Definition?.GetCategory(activeCategory);
            if (cat == null) return;
            var sel = manager.GetSelection(cat.id);
            ConfigOption opt = null;
            if (sel.Count > 0) opt = cat.options.Find(o => o.id == sel[sel.Count - 1]);
            if (opt != null) ShowDetail(opt);
            else
            {
                detailTitle.text = cat.selection == SelectionMode.Multiple ? "Nothing added yet" : "Not selected";
                detailPrice.text = "";
                detailBody.text = "Pick an option to see it on the vehicle.";
            }
        }

        private void OnConfigurationChanged()
        {
            RefreshCards();
            RefreshToolbar();
            if (summaryModal.gameObject.activeSelf) FillSummary();
        }

        private void RefreshToolbar()
        {
            if (manager == null) return;
            undoBtn.button.interactable = manager.CanUndo;
            redoBtn.button.interactable = manager.CanRedo;
            bool anyParts = manager.Rig != null && manager.Rig.AnimatedParts.Length > 0;
            doorsBtn.rect.gameObject.SetActive(anyParts);
            doorsBtn.label.text = manager.AnyPartOpen ? "Close doors" : "Open doors";
            UIKit.SetButtonActive(lightsBtn, theme, manager.LightsOn);
            var cam = manager.cameraController;
            UIKit.SetButtonActive(rotateBtn, theme, cam != null && cam.autoRotate);
            hotspotBtn.rect.gameObject.SetActive(markers.Count > 0);
            UIKit.SetButtonActive(hotspotBtn, theme, showHotspots);
            var env = manager.environment;
            envBtn.rect.gameObject.SetActive(env != null && env.presets.Count > 1);
            if (env != null && env.Current != null) envBtn.label.text = "Scene: " + env.Current.displayName;
            UIKit.SetButtonActive(envBtn, theme, envDock != null && envDock.gameObject.activeSelf);
            for (int i = 0; i < envCards.Count; i++)
                envCards[i].ring.enabled = env != null && env.CurrentIndex == i;
            showcaseBtn.rect.gameObject.SetActive(showcase != null);
            if (showcase != null) UIKit.SetButtonActive(showcaseBtn, theme, showcase.IsPlaying);
            if (quality != null) qualityBtn.label.text = "Quality: " + quality.Tier;
            else qualityBtn.rect.gameObject.SetActive(false);
            RefreshExtrasToolbar();
        }

        private void HighlightView(string id)
        {
            foreach (var b in viewButtons)
            {
                bool on = b.rect.name == id;
                b.background.color = on ? new Color(theme.accent.r, theme.accent.g, theme.accent.b, 0.18f) : new Color(1, 1, 1, 0);
                b.label.color = on ? theme.accent : theme.textMuted;
            }
        }

        // ================================================================== Hotspots

        private void BuildHotspots()
        {
            UIKit.Clear(hotspotLayer);
            markers.Clear();
            if (manager.Rig == null) return;
            foreach (var hs in manager.Rig.Hotspots)
            {
                var rt = UIKit.Anchor(UIKit.Rect("Hotspot " + hs.title, hotspotLayer), Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34));
                var group = rt.gameObject.AddComponent<CanvasGroup>();
                var pulseRt = UIKit.Anchor(UIKit.Rect("Pulse", rt), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34));
                var pulse = UIKit.Plain(pulseRt, theme.accent); pulse.sprite = UIKit.CircleRing;
                var dot = UIKit.Plain(rt, new Color(0.05f, 0.05f, 0.06f, 0.85f), true); dot.sprite = UIKit.Circle;
                var plus = UIKit.Text(rt, "+", theme, 22, theme.accent, FontStyles.Bold, TextAlignmentOptions.Center);
                UIKit.Stretch(plus.rectTransform, 0, 0, 0, 2);
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = dot;
                var hotspot = hs;
                btn.onClick.AddListener(() => OpenHotspot(hotspot));
                rt.gameObject.AddComponent<HoverScale>().hover = 1.15f;
                markers.Add(new HotspotMarker { hotspot = hs, rect = rt, pulse = pulse, group = group });
            }
        }

        private void OpenHotspot(Hotspot hs)
        {
            if (hs == null) return;
            infoTitle.text = hs.title;
            infoBody.text = hs.description;
            infoCard.GetComponent<FadeGroup>().Show(true);
            var cam = manager.cameraController;
            if (cam == null) return;
            if (!string.IsNullOrEmpty(hs.viewpointId)) cam.GoTo(hs.viewpointId);
            else cam.FocusOn(hs.transform.position, hs.focusDistance);
        }

        private void UpdateHotspots()
        {
            var cam = manager.cameraController != null ? manager.cameraController.Camera : Camera.main;
            if (cam == null) return;
            bool inside = manager.cameraController != null && manager.cameraController.IsInterior;
            float pulse = Mathf.Repeat(Time.unscaledTime * 0.8f, 1f);
            foreach (var m in markers)
            {
                bool visible = showHotspots && m.hotspot != null && m.hotspot.IsVisibleFrom(cam.transform.position, inside);
                if (visible && !string.IsNullOrEmpty(m.hotspot.requiresPartGroup) && manager.Rig != null)
                {
                    var g = manager.Rig.GetGroup(m.hotspot.requiresPartGroup);
                    if (g != null && g.objects.Count > 0 && g.objects[0] != null && !g.objects[0].activeInHierarchy) visible = false;
                }
                Vector3 sp = visible ? cam.WorldToScreenPoint(m.hotspot.transform.position) : Vector3.zero;
                if (sp.z <= 0.1f) visible = false;
                float a = Mathf.MoveTowards(m.group.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 5f);
                m.group.alpha = a;
                m.group.blocksRaycasts = a > 0.5f;
                if (!visible) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(hotspotLayer, sp, null, out var local);
                m.rect.anchoredPosition = local + hotspotLayer.rect.size * 0.5f;
                float s = 1f + pulse * 0.9f;
                m.pulse.rectTransform.localScale = new Vector3(s, s, 1);
                m.pulse.color = new Color(theme.accent.r, theme.accent.g, theme.accent.b, (1f - pulse) * 0.8f);
            }
        }

        // ================================================================== Summary, toasts, misc

        private void ShowSummary(bool show)
        {
            if (show) FillSummary();
            summaryModal.GetComponent<FadeGroup>().Show(show);
        }

        private void FillSummary()
        {
            var def = manager.Definition;
            if (def == null) return;
            UIKit.Clear(summaryList);
            SummaryRow(def.displayName + " — base vehicle", def.FormatPrice(def.basePrice), true, null);
            string lastSection = null;
            foreach (var line in manager.GetSummary())
            {
                if (line.section != lastSection)
                {
                    lastSection = line.section;
                    var head = UIKit.Text(summaryList, (line.section ?? "").ToUpperInvariant(), theme, 12, theme.accent, FontStyles.Bold, TextAlignmentOptions.BottomLeft, "Section");
                    head.characterSpacing = 30;
                    UIKit.Size(head, -1, 34);
                }
                SummaryRow(line.option, def.FormatPrice(line.price, true), false, line.category);
            }
            summaryTotal.text = def.FormatPrice(manager.TotalPrice);
        }

        private void SummaryRow(string name, string price, bool strong, string category)
        {
            var row = UIKit.Rect("Row", summaryList);
            UIKit.HLayout(row, 10, new RectOffset(0, 0, 6, 6));
            var col = UIKit.Rect("Col", row);
            UIKit.VLayout(col, 0);
            UIKit.Size(col, -1, -1, 1);
            UIKit.Text(col, name, theme, strong ? 18 : 16, theme.text, strong ? FontStyles.Bold : FontStyles.Normal);
            if (!string.IsNullOrEmpty(category)) UIKit.Text(col, category, theme, 12, theme.textMuted);
            var p = UIKit.Text(row, price, theme, 16, strong ? theme.text : theme.textMuted, FontStyles.Normal, TextAlignmentOptions.Right);
            p.enableWordWrapping = false;
        }

        private void CopyShareLink()
        {
            string url = WebBridge.GetShareUrl(manager.GetShareCode());
            WebBridge.CopyToClipboard(url);
            ShowToast("Link copied — anyone with it sees exactly this configuration.", NoticeKind.Success);
        }

        public void ShowToast(string message, NoticeKind kind)
        {
            var rt = UIKit.Rect("Toast", toastStack);
            UIKit.Panel(rt, theme.panelSolid, theme.cornerRadius);
            UIKit.HLayout(rt, 12, new RectOffset(16, 20, 12, 12));
            var dotRt = UIKit.Rect("Dot", rt);
            var dot = UIKit.Plain(dotRt, kind == NoticeKind.Success ? theme.success : kind == NoticeKind.Warning ? theme.warning : theme.accent);
            dot.sprite = UIKit.Circle;
            UIKit.Size(dotRt, 10, 10);
            var t = UIKit.Text(rt, message, theme, 15, theme.text);
            UIKit.Size(t, Mathf.Min(520, t.GetPreferredValues(message).x + 4));
            var fit = rt.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var fg = rt.gameObject.AddComponent<FadeGroup>();
            fg.GetComponent<CanvasGroup>().alpha = 0;
            fg.Show(true);
            StartCoroutine(HideToast(fg, 4f));
            while (toastStack.childCount > 4) Destroy(toastStack.GetChild(0).gameObject);
        }

        private IEnumerator HideToast(FadeGroup fg, float after)
        {
            yield return new WaitForSecondsRealtime(after);
            if (fg != null)
            {
                fg.Show(false);
                yield return new WaitForSecondsRealtime(0.5f);
                if (fg != null) Destroy(fg.gameObject);
            }
        }

        private void OnPartClicked(AnimatedPart part)
        {
            ShowToast(part.displayName + (part.IsOpen ? " opened" : " closed"), NoticeKind.Info);
            RefreshToolbar();
        }

        private void OnScreenshotSaved(string where) => ShowToast(WebBridge.IsWeb ? "Image downloaded." : "Image saved to " + where, NoticeKind.Success);

        private void OnFade(float a) => envFade = a;

        // ------------------------------------------------------------------ Environment picker

        /// <summary>A strip of scene cards above the toolbar: studio, garage, open road at day / golden hour / night…</summary>
        private void ToggleEnvironmentDock()
        {
            var env = manager.environment;
            if (env == null || env.presets.Count == 0) return;
            if (envDock == null) BuildEnvironmentDock(env);
            bool show = !envDock.gameObject.activeSelf;
            envDock.gameObject.SetActive(show);
            if (show) envDock.GetComponent<FadeGroup>()?.Show(true);
            RefreshToolbar();
        }

        private void BuildEnvironmentDock(EnvironmentManager env)
        {
            envDock = UIKit.Rect("EnvironmentDock", toolbar);
            envDock.anchorMin = envDock.anchorMax = new Vector2(0.5f, 1f);
            envDock.pivot = new Vector2(0.5f, 0f);
            envDock.anchoredPosition = new Vector2(0f, 14f);
            UIKit.Panel(envDock, theme.panel, theme.cornerRadius * 1.3f);
            UIKit.Glass(envDock, theme.cornerRadius * 1.3f);
            UIKit.HLayout(envDock, 10, new RectOffset(12, 12, 12, 12), TextAnchor.MiddleCenter);
            var fit = envDock.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            envDock.gameObject.AddComponent<CanvasGroup>();
            envDock.gameObject.AddComponent<FadeGroup>();

            envCards.Clear();
            for (int i = 0; i < env.presets.Count; i++)
            {
                var p = env.presets[i];
                if (p == null) continue;
                int index = i;
                var b = UIKit.Button(envDock, "", theme, UIKit.ButtonStyle.Ghost, () => { env.Apply(index); RefreshToolbar(); }, 14, 92, "Env_" + i);
                UIKit.Size(b.rect, 136, 92);
                b.label.gameObject.SetActive(false);

                // Sky-to-ground gradient preview of the mood.
                var sky = UIKit.Rect("Sky", b.rect);
                sky.anchorMin = new Vector2(0, 0.32f); sky.anchorMax = Vector2.one;
                sky.offsetMin = new Vector2(4, 0); sky.offsetMax = new Vector2(-4, -4);
                var skyImg = UIKit.Panel(sky, Top(p), theme.cornerRadius * 0.8f, false);
                var horizon = UIKit.Rect("Ground", sky);
                horizon.anchorMin = Vector2.zero; horizon.anchorMax = new Vector2(1, 0.45f);
                horizon.offsetMin = horizon.offsetMax = Vector2.zero;
                var hImg = horizon.gameObject.AddComponent<Image>();
                hImg.sprite = UIKit.VerticalFade;
                hImg.color = Bottom(p);
                hImg.raycastTarget = false;
                hImg.transform.localScale = new Vector3(1, -1, 1); // solid at the bottom, fading up
                var sun = UIKit.Rect("Sun", sky);
                sun.anchorMin = sun.anchorMax = new Vector2(0.72f, 0.62f);
                sun.sizeDelta = new Vector2(34, 34);
                var sunImg = sun.gameObject.AddComponent<Image>();
                sunImg.sprite = UIKit.SoftGlow;
                sunImg.color = new Color(p.sunColor.r, p.sunColor.g, p.sunColor.b, Mathf.Clamp01(p.sunIntensity * 0.45f));
                sunImg.raycastTarget = false;

                var name = UIKit.Text(b.rect, p.displayName, theme, 13, theme.text, FontStyles.Bold, TextAlignmentOptions.Center, "Name");
                name.rectTransform.anchorMin = Vector2.zero; name.rectTransform.anchorMax = new Vector2(1, 0.32f);
                name.rectTransform.offsetMin = name.rectTransform.offsetMax = Vector2.zero;

                var ringRt = UIKit.Rect("Active", b.rect);
                UIKit.Stretch(ringRt);
                var ring = ringRt.gameObject.AddComponent<Image>();
                ring.sprite = UIKit.RoundedRing;
                ring.type = Image.Type.Sliced;
                ring.pixelsPerUnitMultiplier = 24f / theme.cornerRadius;
                ring.color = theme.accent;
                ring.raycastTarget = false;
                envCards.Add((b, ring));
            }
            envDock.gameObject.SetActive(false);
        }

        private static Color Top(EnvironmentPreset p)
        {
            var c = p.skybox != null ? Color.Lerp(p.ambientSky, p.fogColor, 0.35f) : Color.Lerp(p.cameraBackground, p.ambientSky, 0.35f);
            c.a = 1f;
            return c;
        }

        private static Color Bottom(EnvironmentPreset p)
        {
            var c = Color.Lerp(p.ambientGround, p.ambientEquator, 0.4f);
            c.a = 1f;
            return c;
        }

        // ------------------------------------------------------------------ Interior mode

        private void ToggleInterior()
        {
            var cam = manager.cameraController;
            if (cam == null || manager.Rig == null) return;
            if (cam.IsInterior)
            {
                var outside = manager.Rig.GetViewpoint(manager.Definition != null ? manager.Definition.defaultViewpoint : null) ?? manager.Rig.viewpoints.Find(v => !v.interior);
                if (outside != null) { cam.GoTo(outside); HighlightView(outside.id); }
            }
            else
            {
                var inside = manager.Rig.viewpoints.Find(v => v.interior);
                if (inside != null) { cam.GoTo(inside); HighlightView(inside.id); }
            }
        }

        private void OnInteriorChanged(bool inside)
        {
            if (inside)
            {
                lightsBeforeInterior = manager.LightsOn;
                if (!manager.LightsOn) manager.SetLights(true); // cabin light + ambient strips on when you step in
                if (!hintShown) { hintShown = true; ShowToast("Drag to look around · scroll to zoom · pick a view on the left", NoticeKind.Info); }
            }
            else if (!lightsBeforeInterior && manager.LightsOn) manager.SetLights(false);
            if (interiorBtn != null) interiorBtn.label.text = inside ? "Step outside" : "Step inside";
            if (interiorBtn != null) UIKit.SetButtonActive(interiorBtn, theme, inside);
            UpdateViewRailForSpace();
            RefreshToolbar();
        }

        /// <summary>The view rail lists exterior shots outside and interior shots inside (plus the way back).</summary>
        private void UpdateViewRailForSpace()
        {
            bool inside = manager.cameraController != null && manager.cameraController.IsInterior;
            for (int i = 0; i < viewButtons.Count && i < viewButtonPoints.Count; i++)
                viewButtons[i].rect.gameObject.SetActive(viewButtonPoints[i].interior == inside);
        }

        private void OnEnvironmentChanged(EnvironmentPreset p) => RefreshToolbar();

        private IEnumerator Intro()
        {
            var intro = UIKit.Stretch(UIKit.Rect("Intro", root));
            UIKit.Plain(intro, new Color(0.03f, 0.03f, 0.035f, 1f), true);
            var group = intro.gameObject.AddComponent<CanvasGroup>();

            var glowRt = UIKit.Anchor(UIKit.Rect("Glow", intro), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1400, 600));
            var glow = UIKit.Plain(glowRt, new Color(theme.accent.r, theme.accent.g, theme.accent.b, 0.12f)); glow.sprite = UIKit.SoftGlow;

            var title = UIKit.Text(intro, Wordmark(), theme, 110, theme.text, FontStyles.Bold, TextAlignmentOptions.Center, "Title");
            UIKit.Anchor(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(1600, 160));
            title.enableWordWrapping = false;
            var line = UIKit.Anchor(UIKit.Rect("Line", intro), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -55), new Vector2(0, 3));
            UIKit.Plain(line, theme.accent);
            var sub = UIKit.Text(intro, theme.brandSubtitle, theme, 18, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.Center, "Sub");
            UIKit.Anchor(sub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(1200, 40));
            var by = UIKit.Text(intro, ShyenBoxAttribution.Credit, theme, 13, theme.textMuted, FontStyles.Normal, TextAlignmentOptions.Center, "Credit");
            UIKit.Anchor(by.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(1200, 30));
            by.characterSpacing = 12;

            introRunning = true;
            if (hudGroup == null) hudGroup = hud.gameObject.AddComponent<CanvasGroup>();
            hudGroup.alpha = 0f;

            for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / 1.1f);
                float e = 1f - Mathf.Pow(1f - k, 3f);
                title.characterSpacing = Mathf.Lerp(60f, 22f, e);
                title.alpha = e;
                line.sizeDelta = new Vector2(Mathf.Lerp(0, 420, e), 3);
                sub.alpha = Mathf.Clamp01((t - 0.5f) / 0.6f);
                sub.characterSpacing = 60;
                yield return null;
            }
            for (float t = 0; t < 0.8f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.8f;
                group.alpha = 1f - k;
                hudGroup.alpha = k;
                intro.localScale = Vector3.one * (1f + k * 0.04f);
                yield return null;
            }
            hudGroup.alpha = 1f;
            introRunning = false;
            Destroy(intro.gameObject);
        }

        // ================================================================== Layout

        private void Update()
        {
            if (manager == null) return;
            var size = new Vector2(Screen.width, Screen.height);
            if (size != lastScreen) ApplyLayout(false);

            // Animated price count-up.
            float target = manager.TotalPrice;
            if (!Mathf.Approximately(shownPrice, target))
            {
                shownPrice = Mathf.Lerp(shownPrice, target, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
                if (Mathf.Abs(shownPrice - target) < 1f) shownPrice = target;
            }
            if (manager.Definition != null) priceText.text = manager.Definition.FormatPrice(shownPrice);

            UpdateHotspots();
            UpdateExtras();
            float camFade = manager.cameraController != null ? manager.cameraController.CrossFade : 0f;
            fadeOverlay.color = new Color(fadeOverlay.color.r, fadeOverlay.color.g, fadeOverlay.color.b, Mathf.Max(envFade, camFade));
            if (Input.GetKeyDown(KeyCode.I) && !ctrlHeld()) ToggleInterior();
            if (hudGroup != null && !introRunning) hudGroup.alpha = Mathf.MoveTowards(hudGroup.alpha, hudTarget, Time.unscaledDeltaTime * 3f);

            // Desktop shortcuts.
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand);
            if (ctrl && Input.GetKeyDown(KeyCode.Z)) { if (Input.GetKey(KeyCode.LeftShift)) manager.Redo(); else manager.Undo(); }
            if (ctrl && Input.GetKeyDown(KeyCode.Y)) manager.Redo();
            if (Input.GetKeyDown(KeyCode.Escape)) { ShowSummary(false); infoCard.GetComponent<FadeGroup>().Show(false); CloseExtrasModals(); StopTour(); }
            if (doorsBtn != null && manager.Rig != null && Time.frameCount % 15 == 0) doorsBtn.label.text = manager.AnyPartOpen ? "Close doors" : "Open doors";
        }

        private static bool ctrlHeld() => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);

        private void ApplyLayout(bool force)
        {
            lastScreen = new Vector2(Screen.width, Screen.height);
            bool p = Screen.height > Screen.width * 1.05f;
            if (!force && p == portrait && sidePanel.rect.width > 10) { RelayoutCards(); return; }
            portrait = p;
            float w = theme.sidePanelWidth;

            if (!portrait)
            {
                // Landscape: options on the right, views on the left, toolbar bottom centre.
                sidePanel.anchorMin = new Vector2(1, 0); sidePanel.anchorMax = new Vector2(1, 1); sidePanel.pivot = new Vector2(1, 0.5f);
                sidePanel.offsetMin = new Vector2(-w - 32, 32); sidePanel.offsetMax = new Vector2(-32, -32);
                UIKit.Anchor(priceBlock, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-w - 72, -40), new Vector2(420, 80));
                UIKit.Anchor(viewRail, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(32, -20), new Vector2(120, 0));
                viewRail.gameObject.SetActive(true);
                toolbar.anchorMin = new Vector2(0, 0); toolbar.anchorMax = new Vector2(1, 0); toolbar.pivot = new Vector2(0.5f, 0);
                toolbar.offsetMin = new Vector2(180, 32); toolbar.offsetMax = new Vector2(-w - 72, 88);
                UIKit.Anchor(toastStack, new Vector2(0, 0), new Vector2(0, 0), new Vector2(180, 108), new Vector2(560, 300));
                UIKit.Anchor(infoCard, new Vector2(0, 0), new Vector2(0, 0), new Vector2(180, 108), new Vector2(460, 0));
                headerLeft.localScale = Vector3.one;
                LayoutExtras(false);
            }
            else
            {
                // Portrait phone: options sheet at the bottom, compact header.
                sidePanel.anchorMin = new Vector2(0, 0); sidePanel.anchorMax = new Vector2(1, 0.46f); sidePanel.pivot = new Vector2(0.5f, 0);
                sidePanel.offsetMin = new Vector2(16, 16); sidePanel.offsetMax = new Vector2(-16, 0);
                UIKit.Anchor(priceBlock, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -36), new Vector2(420, 80));
                viewRail.gameObject.SetActive(false);
                toolbar.anchorMin = new Vector2(0, 0.46f); toolbar.anchorMax = new Vector2(1, 0.46f); toolbar.pivot = new Vector2(0.5f, 0);
                toolbar.offsetMin = new Vector2(16, 12); toolbar.offsetMax = new Vector2(-16, 68);
                UIKit.Anchor(toastStack, new Vector2(0, 0.46f), new Vector2(0, 0), new Vector2(20, 84), new Vector2(560, 300));
                UIKit.Anchor(infoCard, new Vector2(0, 0.46f), new Vector2(0, 0), new Vector2(20, 84), new Vector2(520, 0));
                headerLeft.localScale = Vector3.one * 0.85f;
                LayoutExtras(true);
            }
            Canvas.ForceUpdateCanvases();
            if (activeCategory != null && manager != null && manager.Definition != null) OpenCategory(activeCategory, false);
        }

        private void RelayoutCards()
        {
            if (activeCategory != null && manager != null && manager.Definition != null) OpenCategory(activeCategory, false);
        }
    }

    /// <summary>Forwards pointer enter/exit to callbacks (used for option detail previews).</summary>
    public class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public System.Action Entered;
        public System.Action Exited;
        public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => Exited?.Invoke();
    }
}
