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

using System.Runtime.InteropServices;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>
    /// Connects the configurator to the hosting web page (WebGL) — share links in the URL, file downloads,
    /// clipboard and events the page can listen to:
    /// <code>window.addEventListener('shyenbox', e => console.log(e.detail.type, e.detail.payload));</code>
    /// The page can also drive the configurator:
    /// <code>unityInstance.SendMessage('ConfiguratorBridge', 'Select', 'paint:paint-amber');</code>
    /// On other platforms every call degrades gracefully.
    /// </summary>
    public class WebBridge : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void SB_DownloadFile(byte[] data, int length, string fileName, string mime);
        [DllImport("__Internal")] private static extern string SB_GetUrlHash();
        [DllImport("__Internal")] private static extern void SB_SetUrlHash(string hash);
        [DllImport("__Internal")] private static extern string SB_GetPageUrl();
        [DllImport("__Internal")] private static extern void SB_CopyToClipboard(string text);
        [DllImport("__Internal")] private static extern void SB_PostEvent(string type, string json);
        [DllImport("__Internal")] private static extern void SB_SignalReady();
        [DllImport("__Internal")] private static extern int SB_IsMobile();
        [DllImport("__Internal")] private static extern void SB_Speak(string text);
        [DllImport("__Internal")] private static extern void SB_StopSpeech();
#endif

        public const string ObjectName = "ConfiguratorBridge";

        private void Awake()
        {
            gameObject.name = ObjectName;
        }

        private void Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            SB_SignalReady();
#endif
        }

        public static bool IsWeb
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>Speaks text with the browser's voice (web builds only; silent elsewhere).</summary>
        public static void Speak(string text)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            SB_Speak(text);
#endif
        }

        public static void StopSpeech()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            SB_StopSpeech();
#endif
        }

        public static bool CanSpeak => IsWeb;

        public static bool IsMobileBrowser
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return SB_IsMobile() != 0;
#else
                return Application.isMobilePlatform;
#endif
            }
        }

        public static string GetUrlHash()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return SB_GetUrlHash() ?? string.Empty;
#else
            return string.Empty;
#endif
        }

        public static void SetUrlHash(string hash)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            SB_SetUrlHash(hash);
#endif
        }

        public static string GetShareUrl(string shareCode)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            string url = SB_GetPageUrl() ?? string.Empty;
            int hash = url.IndexOf('#');
            if (hash >= 0) url = url.Substring(0, hash);
            return url + "#cfg=" + shareCode;
#else
            return "#cfg=" + shareCode;
#endif
        }

        public static void CopyToClipboard(string text)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            SB_CopyToClipboard(text);
#else
            GUIUtility.systemCopyBuffer = text;
#endif
        }

        public static void PostEvent(string type, string json)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            SB_PostEvent(type, string.IsNullOrEmpty(json) ? "null" : json);
#endif
        }

        /// <summary>Saves a file: browser download on WebGL, persistent data folder elsewhere. Returns the location.</summary>
        public static string SaveFile(byte[] data, string fileName, string mime)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            SB_DownloadFile(data, data.Length, fileName, mime);
            return "Downloads";
#else
            string folder = System.IO.Path.Combine(Application.persistentDataPath, "SHYEN BOX");
            System.IO.Directory.CreateDirectory(folder);
            string path = System.IO.Path.Combine(folder, fileName);
            System.IO.File.WriteAllBytes(path, data);
            return path;
#endif
        }

        // ---------------------------------------------------------------- Called from the web page

        /// <summary>"categoryId:optionId"</summary>
        public void Select(string categoryAndOption)
        {
            var m = ConfiguratorManager.Instance;
            if (m == null || string.IsNullOrEmpty(categoryAndOption)) return;
            int colon = categoryAndOption.IndexOf(':');
            if (colon <= 0) return;
            m.Select(categoryAndOption.Substring(0, colon), categoryAndOption.Substring(colon + 1));
        }

        public void ApplyShareCode(string code) => ConfiguratorManager.Instance?.ApplyShareCode(code);

        public void ApplyConfigurationJson(string json) => ConfiguratorManager.Instance?.ApplyConfiguration(ConfigurationState.FromJson(json));

        public void LoadVehicle(string indexOrId)
        {
            var m = ConfiguratorManager.Instance;
            if (m == null) return;
            if (int.TryParse(indexOrId, out int i)) { m.LoadVehicle(i); return; }
            int idx = m.vehicles.FindIndex(v => v.definition != null && v.definition.vehicleId == indexOrId);
            if (idx >= 0) m.LoadVehicle(idx);
        }

        public void SetEnvironment(string nameOrIndex)
        {
            var env = ConfiguratorManager.Instance != null ? ConfiguratorManager.Instance.environment : null;
            if (env == null) return;
            if (int.TryParse(nameOrIndex, out int i)) env.Apply(i);
            else env.Apply(env.presets.FindIndex(p => p != null && p.displayName == nameOrIndex));
        }

        public void RequestConfiguration()
        {
            var m = ConfiguratorManager.Instance;
            if (m != null) PostEvent("configuration", m.BuildQuoteJson());
        }
    }
}
