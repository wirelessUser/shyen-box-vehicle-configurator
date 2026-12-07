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
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>Renders a clean, super-sampled picture of the vehicle (no UI) and saves / downloads it.</summary>
    public class ScreenshotService : MonoBehaviour
    {
        public Camera captureCamera;
        [Range(1, 4)] public int superSample = 2;
        public int maxDimension = 3840;
        public string filePrefix = "SHYEN-BOX";

        public event Action<string> Saved;
        public bool IsCapturing { get; private set; }

        public void Capture()
        {
            if (!IsCapturing) StartCoroutine(CaptureRoutine());
        }

        private IEnumerator CaptureRoutine()
        {
            IsCapturing = true;
            yield return new WaitForEndOfFrame();
            var cam = captureCamera != null ? captureCamera : Camera.main;
            if (cam == null) { IsCapturing = false; yield break; }

            float scale = Mathf.Min(superSample, maxDimension / (float)Mathf.Max(Screen.width, Screen.height));
            scale = Mathf.Max(1f, scale);
            int w = Mathf.RoundToInt(Screen.width * scale);
            int h = Mathf.RoundToInt(Screen.height * scale);

            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 1);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply(false);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
            }

            var mgr = ConfiguratorManager.Instance;
            string vehicle = mgr != null && mgr.Definition != null ? Slug.Make(mgr.Definition.displayName) : "vehicle";
            string file = $"{filePrefix}-{vehicle}-{DateTime.Now:yyyyMMdd-HHmmss}.jpg";
            byte[] bytes = tex.EncodeToJPG(92);
            Destroy(tex);
            string where = WebBridge.SaveFile(bytes, file, "image/jpeg");
            Debug.Log($"[Configurator] Screenshot {w}x{h} saved to {where}");
            Saved?.Invoke(where);
            IsCapturing = false;
        }
    }
}
