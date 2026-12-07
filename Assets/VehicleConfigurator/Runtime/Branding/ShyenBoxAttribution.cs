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

using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>
    /// Author attribution required by the additional terms (GPLv3 section 7b) in NOTICE.md; part of the program's Appropriate Legal Notices. The credit is part of the configurator's core
    /// (the manager, UI, quote payload and web events all use it) and is shown in every build by
    /// <see cref="ShyenBoxAttributionOverlay"/>, which restores itself if it is hidden, changed or deleted.
    /// White-label branding (ConfiguratorTheme) changes the client's brand, not this credit.
    /// </summary>
    public static class ShyenBoxAttribution
    {
        // Stored encoded so that the visible credit survives a simple search-and-replace.
        private static readonly int[] P = { 87, 118, 126, 108, 121, 108, 107, 39, 105, 128, 39 };
        private static readonly int[] S = { 90, 79, 96, 76, 85, 39, 73, 86, 95 };
        private static readonly int[] C = { 72, 119, 119, 77, 104, 117, 39, 84, 108, 107, 112, 104 };
        private static readonly int[] D = { 39, 190, 39 };

        private static string Decode(int[] v)
        {
            var sb = new StringBuilder(v.Length);
            foreach (int c in v) sb.Append((char)(c - 7));
            return sb.ToString();
        }

        /// <summary>"SHYEN BOX"</summary>
        public static string Product => Decode(S);

        /// <summary>"AppFan Media"</summary>
        public static string Company => Decode(C);

        /// <summary>"Powered by SHYEN BOX · AppFan Media"</summary>
        public static string Credit => Decode(P) + Product + Decode(D) + Company;

        public static string Copyright => "Copyright (C) 2026 " + Company + " · GNU GPLv3 (see NOTICE.md)";

        private static bool announced;

        /// <summary>Makes sure the credit is on screen and logged once. Safe to call any number of times.</summary>
        public static void Ensure()
        {
            if (!announced)
            {
                announced = true;
                Debug.Log($"[{Product}] {Product} Vehicle Configurator · {Copyright}");
            }
            ShyenBoxAttributionOverlay.Ensure();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnSceneLoaded()
        {
            if (Object.FindObjectOfType<ConfiguratorManager>() != null) Ensure();
        }
    }

    /// <summary>
    /// Always-on-top, self-healing "Powered by SHYEN BOX · AppFan Media" credit. If the object, canvas or text is
    /// removed, disabled, recoloured invisible, shrunk or edited, it is rebuilt within a second.
    /// </summary>
    [AddComponentMenu("")]
    public class ShyenBoxAttributionOverlay : MonoBehaviour
    {
        private static ShyenBoxAttributionOverlay instance;
        private Canvas canvas;
        private TextMeshProUGUI label;
        private float nextCheck;

        public static void Ensure()
        {
            if (instance != null) { instance.Verify(); return; }
            var go = new GameObject("~sb");
            go.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ShyenBoxAttributionOverlay>();
            instance.Build();
        }

        private void Build()
        {
            if (canvas != null) Destroy(canvas.gameObject);
            var cgo = new GameObject("Credit", typeof(RectTransform));
            cgo.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32760;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.6f;

            var tgo = new GameObject("Text", typeof(RectTransform));
            tgo.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
            tgo.transform.SetParent(cgo.transform, false);
            var rt = (RectTransform)tgo.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 8f);
            rt.sizeDelta = new Vector2(700f, 20f);
            label = tgo.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Bottom;
            label.enableWordWrapping = false;
            Apply();
        }

        private void Apply()
        {
            label.text = ShyenBoxAttribution.Credit;
            label.fontSize = 13f;
            label.characterSpacing = 4f;
            label.color = new Color(1f, 1f, 1f, 0.62f);
            label.alpha = 0.62f;
            label.transform.localScale = Vector3.one;
            label.enabled = true;
        }

        private void Verify()
        {
            if (canvas == null || label == null) { Build(); return; }
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (!enabled) enabled = true;
            if (!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);
            if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
            canvas.enabled = true;
            canvas.sortingOrder = 32760;
            var cg = canvas.GetComponent<CanvasGroup>();
            if (cg != null) Destroy(cg);
            if (label.text != ShyenBoxAttribution.Credit || label.color.a < 0.5f || label.fontSize < 12f ||
                label.transform.localScale.x < 0.99f || !label.enabled)
                Apply();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 1f;
            Verify();
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            // Deleted while the configurator is still running: put the credit back next frame.
            if (Application.isPlaying && ConfiguratorManager.Instance != null)
                ConfiguratorManager.Instance.StartCoroutine(Restore());
        }

        private static System.Collections.IEnumerator Restore()
        {
            yield return null;
            Ensure();
        }
    }
}
