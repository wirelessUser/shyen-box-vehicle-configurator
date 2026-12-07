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

using UnityEngine;
using UnityEngine.Rendering;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>
    /// A lighting / backdrop look (studio, daylight, sunset, night...). Switching presets at runtime
    /// changes sky, ambient light, the key light, fog, exposure, scene objects and vehicle lights.
    /// </summary>
    [CreateAssetMenu(menuName = "Vehicle Configurator/Environment Preset", fileName = "EnvironmentPreset")]
    public class EnvironmentPreset : ScriptableObject
    {
        public string displayName = "Studio";

        [Header("Sky & ambient")]
        public Material skybox;
        public Color cameraBackground = new Color(0.08f, 0.08f, 0.09f);
        public AmbientMode ambientMode = AmbientMode.Trilight;
        [ColorUsage(false, true)] public Color ambientSky = new Color(0.55f, 0.57f, 0.62f);
        [ColorUsage(false, true)] public Color ambientEquator = new Color(0.32f, 0.32f, 0.34f);
        [ColorUsage(false, true)] public Color ambientGround = new Color(0.12f, 0.12f, 0.13f);
        [Range(0f, 2f)] public float reflectionIntensity = 1f;

        [Header("Key light")]
        public Color sunColor = new Color(1f, 0.97f, 0.92f);
        [Range(0f, 8f)] public float sunIntensity = 1.6f;
        public Vector3 sunEuler = new Vector3(48f, -35f, 0f);
        public LightShadows sunShadows = LightShadows.Soft;
        [Range(0f, 1f)] public float shadowStrength = 0.85f;

        [Header("Fill light")]
        public Color fillColor = new Color(0.75f, 0.82f, 1f);
        [Range(0f, 4f)] public float fillIntensity = 0.35f;

        [Header("Fog")]
        public bool fog;
        public Color fogColor = new Color(0.5f, 0.55f, 0.6f);
        public float fogStart = 30f;
        public float fogEnd = 120f;

        [Header("Post processing")]
        [Tooltip("Exposure offset in EV applied on top of the global volume profile.")]
        [Range(-3f, 3f)] public float exposure;
        [Range(-50f, 50f)] public float saturation;
        [Range(-50f, 50f)] public float contrast;
        [Range(0f, 3f)] public float bloomIntensity = 0.35f;
        [Tooltip("White balance temperature offset (negative = cooler, positive = warmer).")]
        [Range(-60f, 60f)] public float temperature;
        [Range(0f, 0.6f)] public float vignette = 0.24f;

        [Header("Shadows")]
        [Tooltip("Shadow distance in metres for this environment (0 = keep the quality setting). Outdoor scenes need a longer distance so trees and poles cast shadows.")]
        public float shadowDistance;

        [Header("Vehicle")]
        [Tooltip("Turn headlights / LED strips on automatically in this environment.")]
        public bool vehicleLightsOn;

        [Header("Scene objects")]
        [Tooltip("Names of scene objects (under the EnvironmentManager) that are active only in this preset.")]
        public string[] activeObjectNames = new string[0];
    }
}
