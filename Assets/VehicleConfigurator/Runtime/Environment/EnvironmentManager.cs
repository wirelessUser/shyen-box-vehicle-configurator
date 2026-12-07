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
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>
    /// Switches between lighting environments with a soft fade, re-captures reflections so paint, chrome
    /// and glass always mirror the current surroundings, and drives exposure / bloom per environment.
    /// </summary>
    public class EnvironmentManager : MonoBehaviour
    {
        public List<EnvironmentPreset> presets = new List<EnvironmentPreset>();
        public int startPreset;

        [Header("Scene references")]
        public Light keyLight;
        public Light fillLight;
        public Camera targetCamera;
        public Volume volume;
        [Tooltip("Real-time reflection probe around the vehicle. Re-rendered once after each environment change.")]
        public ReflectionProbe reflectionProbe;
        [Tooltip("Parent of objects listed in presets' activeObjectNames (backdrops, floors, props).")]
        public Transform environmentObjects;

        [Header("Transition")]
        public float fadeTime = 0.35f;

        public EnvironmentPreset Current { get; private set; }
        public int CurrentIndex { get; private set; } = -1;

        /// <summary>UI fade hook: value 0..1 of black overlay.</summary>
        public event Action<float> FadeChanged;
        public event Action<EnvironmentPreset> Changed;

        private Coroutine running;
        private ColorAdjustments colorAdjustments;
        private Bloom bloom;
        private WhiteBalance whiteBalance;
        private Vignette vignetteFx;
        private float baseTemperature;
        private float baseShadowDistance = -1f;
        private float baseExposure, baseSaturation, baseContrast;
        private float exposureBoost;

        /// <summary>Extra exposure on top of the current preset (used by <see cref="InteriorLighting"/> while inside the vehicle).</summary>
        public void SetExposureBoost(float stops)
        {
            exposureBoost = stops;
            if (colorAdjustments != null)
                colorAdjustments.postExposure.Override(baseExposure + (Current != null ? Current.exposure : 0f) + exposureBoost);
        }

        private void Start()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (volume != null && volume.profile != null)
            {
                // volume.profile clones the asset, so runtime edits never touch the saved profile.
                volume.profile.TryGet(out colorAdjustments);
                volume.profile.TryGet(out bloom);
                volume.profile.TryGet(out whiteBalance);
                volume.profile.TryGet(out vignetteFx);
                if (whiteBalance != null) baseTemperature = whiteBalance.temperature.value;
                if (colorAdjustments != null)
                {
                    baseExposure = colorAdjustments.postExposure.value;
                    baseSaturation = colorAdjustments.saturation.value;
                    baseContrast = colorAdjustments.contrast.value;
                }
            }
            if (presets.Count > 0) ApplyImmediate(Mathf.Clamp(startPreset, 0, presets.Count - 1));
        }

        private void OnDisable()
        {
            // The pipeline asset is shared: put its shadow distance back (matters in the Editor, where it would persist).
            if (baseShadowDistance >= 0f && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                urp.shadowDistance = baseShadowDistance;
        }

        public void Next() => Apply((CurrentIndex + 1) % Mathf.Max(1, presets.Count));

        public void Apply(int index)
        {
            if (index < 0 || index >= presets.Count || index == CurrentIndex) return;
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(FadeTo(index));
        }

        private IEnumerator FadeTo(int index)
        {
            for (float t = 0; t < fadeTime; t += Time.unscaledDeltaTime)
            {
                FadeChanged?.Invoke(t / fadeTime);
                yield return null;
            }
            FadeChanged?.Invoke(1f);
            ApplyImmediate(index);
            yield return null; // let the probe render
            for (float t = 0; t < fadeTime; t += Time.unscaledDeltaTime)
            {
                FadeChanged?.Invoke(1f - t / fadeTime);
                yield return null;
            }
            FadeChanged?.Invoke(0f);
            running = null;
        }

        public void ApplyImmediate(int index)
        {
            var p = presets[index];
            if (p == null) return;
            Current = p;
            CurrentIndex = index;

            if (p.skybox != null) RenderSettings.skybox = p.skybox;
            if (targetCamera != null)
            {
                targetCamera.clearFlags = p.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = p.cameraBackground;
            }

            RenderSettings.ambientMode = p.ambientMode;
            RenderSettings.ambientSkyColor = p.ambientSky;
            RenderSettings.ambientEquatorColor = p.ambientEquator;
            RenderSettings.ambientGroundColor = p.ambientGround;
            RenderSettings.ambientLight = p.ambientSky;
            RenderSettings.reflectionIntensity = p.reflectionIntensity;

            RenderSettings.fog = p.fog;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = p.fogColor;
            RenderSettings.fogStartDistance = p.fogStart;
            RenderSettings.fogEndDistance = p.fogEnd;

            if (keyLight != null)
            {
                keyLight.color = p.sunColor;
                keyLight.intensity = p.sunIntensity;
                keyLight.transform.rotation = Quaternion.Euler(p.sunEuler);
                keyLight.shadows = p.sunShadows;
                keyLight.shadowStrength = p.shadowStrength;
                RenderSettings.sun = keyLight;
            }
            if (fillLight != null)
            {
                fillLight.color = p.fillColor;
                fillLight.intensity = p.fillIntensity;
                fillLight.enabled = p.fillIntensity > 0.001f;
            }

            if (colorAdjustments != null)
            {
                colorAdjustments.postExposure.Override(baseExposure + p.exposure + exposureBoost);
                colorAdjustments.saturation.Override(baseSaturation + p.saturation);
                colorAdjustments.contrast.Override(baseContrast + p.contrast);
            }
            if (bloom != null) bloom.intensity.Override(p.bloomIntensity);
            if (whiteBalance != null) whiteBalance.temperature.Override(baseTemperature + p.temperature);
            if (vignetteFx != null) vignetteFx.intensity.Override(p.vignette);
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                if (baseShadowDistance < 0f) baseShadowDistance = urp.shadowDistance;
                urp.shadowDistance = p.shadowDistance > 0f ? p.shadowDistance : baseShadowDistance;
            }

            if (environmentObjects != null)
            {
                var active = new HashSet<string>(p.activeObjectNames ?? new string[0]);
                var all = new HashSet<string>();
                foreach (var pr in presets)
                    if (pr != null && pr.activeObjectNames != null) all.UnionWith(pr.activeObjectNames);
                foreach (Transform child in environmentObjects)
                    if (all.Contains(child.name)) child.gameObject.SetActive(active.Contains(child.name));
            }

            DynamicGI.UpdateEnvironment();
            if (reflectionProbe != null && reflectionProbe.mode == ReflectionProbeMode.Realtime)
                reflectionProbe.RenderProbe();

            var mgr = ConfiguratorManager.Instance;
            if (mgr != null && mgr.Rig != null && mgr.LightsOn != p.vehicleLightsOn) mgr.SetLights(p.vehicleLightsOn);

            Changed?.Invoke(p);
        }
    }
}
