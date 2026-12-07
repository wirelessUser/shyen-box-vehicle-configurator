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
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AppFanMedia.ShyenBox.Configurator
{
    public enum QualityTier { Low, Medium, High, Ultra }

    /// <summary>
    /// Picks a quality tier for the device (mobile browsers start lower), keeps the frame rate smooth with
    /// adaptive resolution, and drops to a low frame rate while nothing on screen is changing to save battery.
    /// It works on a runtime copy of the URP asset so the project asset is never modified.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class QualityManager : MonoBehaviour
    {
        public QualityTier desktopTier = QualityTier.High;
        public QualityTier mobileTier = QualityTier.Medium;

        [Header("Adaptive resolution")]
        public bool adaptiveResolution = true;
        public float targetFps = 50f;
        [Range(0.5f, 1f)] public float minRenderScale = 0.65f;

        [Header("Idle rendering")]
        [Tooltip("Render every Nth frame while the camera and vehicle are still. 1 = off.")]
        [Range(1, 6)] public int idleFrameInterval = 3;
        public float idleDelay = 2.5f;

        public QualityTier Tier { get; private set; }
        public event Action<QualityTier> TierChanged;

        private UniversalRenderPipelineAsset runtimeAsset;
        private RenderPipelineAsset originalAsset;
        private UniversalAdditionalCameraData cameraData;
        private float tierScale = 1f;
        private float adaptiveScale = 1f;
        private float sampleTime;
        private int sampleFrames;
        private float stillSince;

        private void Awake()
        {
            Application.targetFrameRate = WebBridge.IsWeb ? -1 : 60;
            originalAsset = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.renderPipelineAsset;
            if (originalAsset is UniversalRenderPipelineAsset urp)
            {
                runtimeAsset = Instantiate(urp);
                runtimeAsset.name = urp.name + " (Runtime)";
                QualitySettings.renderPipeline = runtimeAsset;
            }
            else
            {
                Debug.LogWarning("[Configurator] URP is not the active render pipeline. Run Tools > Vehicle Configurator > 1. Setup AAA Rendering.");
            }

            var cam = Camera.main;
            if (cam != null) cameraData = cam.GetUniversalAdditionalCameraData();

            SetTier(WebBridge.IsMobileBrowser || Application.isMobilePlatform ? mobileTier : desktopTier);
        }

        private void OnDestroy()
        {
            OnDemandRendering.renderFrameInterval = 1;
            if (runtimeAsset != null)
            {
                QualitySettings.renderPipeline = originalAsset;
                Destroy(runtimeAsset);
            }
        }

        public void SetTier(QualityTier tier)
        {
            Tier = tier;
            adaptiveScale = 1f;
            if (runtimeAsset != null)
            {
                switch (tier)
                {
                    case QualityTier.Low:
                        tierScale = 0.75f; runtimeAsset.msaaSampleCount = 1; runtimeAsset.shadowDistance = 12f; break;
                    case QualityTier.Medium:
                        tierScale = 0.9f; runtimeAsset.msaaSampleCount = 2; runtimeAsset.shadowDistance = 18f; break;
                    case QualityTier.High:
                        tierScale = 1f; runtimeAsset.msaaSampleCount = 4; runtimeAsset.shadowDistance = 25f; break;
                    case QualityTier.Ultra:
                        tierScale = Mathf.Min(1.5f, Screen.height < 1200 ? 1.35f : 1f); runtimeAsset.msaaSampleCount = 4; runtimeAsset.shadowDistance = 30f; break;
                }
                runtimeAsset.renderScale = tierScale;
                SetFeature<ScriptableRendererFeature>("ScreenSpaceAmbientOcclusion", tier >= QualityTier.High);
            }
            if (cameraData != null)
            {
                cameraData.renderPostProcessing = true;
                cameraData.antialiasing = tier == QualityTier.Low ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                cameraData.antialiasingQuality = tier >= QualityTier.High ? AntialiasingQuality.High : AntialiasingQuality.Medium;
                cameraData.renderShadows = true;
            }
            QualitySettings.anisotropicFiltering = tier >= QualityTier.High ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
            TierChanged?.Invoke(tier);
        }

        public void CycleTier() => SetTier((QualityTier)(((int)Tier + 1) % 4));

        private void SetFeature<T>(string typeName, bool active) where T : ScriptableRendererFeature
        {
            // Renderer features are shared with the renderer data asset, so toggling them is runtime-only
            // via SetActive (does not dirty the asset in builds).
            var data = GetRendererData();
            if (data == null) return;
            foreach (var f in data.rendererFeatures)
                if (f != null && f.GetType().Name == typeName) f.SetActive(active);
        }

        private ScriptableRendererData GetRendererData()
        {
            if (runtimeAsset == null) return null;
            // rendererDataList is not public in URP 12; read it through the serialized field.
            var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var list = field?.GetValue(runtimeAsset) as ScriptableRendererData[];
            return list != null && list.Length > 0 ? list[0] : null;
        }

        private void Update()
        {
            AdaptResolution();
            IdleRendering();
        }

        private void AdaptResolution()
        {
            if (!adaptiveResolution || runtimeAsset == null) return;
            sampleTime += Time.unscaledDeltaTime;
            sampleFrames++;
            if (sampleTime < 1.5f) return;
            float fps = sampleFrames / sampleTime;
            sampleTime = 0f;
            sampleFrames = 0;
            if (OnDemandRendering.renderFrameInterval > 1) return; // idle frames are not representative

            if (fps < targetFps * 0.85f) adaptiveScale = Mathf.Max(minRenderScale / tierScale, adaptiveScale - 0.08f);
            else if (fps > targetFps * 1.15f) adaptiveScale = Mathf.Min(1f, adaptiveScale + 0.04f);
            runtimeAsset.renderScale = Mathf.Clamp(tierScale * adaptiveScale, 0.5f, 2f);
        }

        private void IdleRendering()
        {
            var mgr = ConfiguratorManager.Instance;
            var cam = mgr != null ? mgr.cameraController : null;
            bool busy = Input.anyKey || Input.touchCount > 0 || Mathf.Abs(Input.mouseScrollDelta.y) > 0 ||
                        Input.GetAxisRaw("Mouse X") != 0 || Input.GetAxisRaw("Mouse Y") != 0 ||
                        (cam != null && cam.IsMoving) || (mgr != null && mgr.IsTransitioning) || PartsMoving(mgr);
            if (busy) stillSince = Time.unscaledTime;
            OnDemandRendering.renderFrameInterval = Time.unscaledTime - stillSince > idleDelay ? idleFrameInterval : 1;
        }

        private static bool PartsMoving(ConfiguratorManager mgr)
        {
            if (mgr == null || mgr.Rig == null) return false;
            foreach (var p in mgr.Rig.AnimatedParts) if (p.IsMoving) return true;
            return false;
        }
    }
}
