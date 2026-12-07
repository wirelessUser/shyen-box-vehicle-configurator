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
using UnityEngine;
using UnityEngine.Rendering;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>
    /// Makes vehicle interiors bright and readable. When the camera steps inside it fades in a row of ceiling
    /// lights plus a low fill light, raises exposure (like a camera adapting), lifts ambient light and captures an
    /// interior reflection probe so glossy surfaces reflect the cabin instead of the sky. Everything fades back
    /// out when you step outside, so the exterior look is untouched. Works for any vehicle size.
    /// </summary>
    [RequireComponent(typeof(ConfiguratorManager))]
    public class InteriorLighting : MonoBehaviour
    {
        [Header("Lights")]
        [Range(2, 8)] public int ceilingLights = 4;
        public float ceilingIntensity = 1.8f;
        public float fillIntensity = 0.7f;
        public Color lightColor = new Color(1f, 0.94f, 0.86f);

        [Header("Camera & ambient")]
        [Tooltip("Extra post-exposure (stops) while inside.")]
        public float exposureBoost = 0.35f;
        [Tooltip("Ambient light multiplier while inside.")]
        public float ambientBoost = 1.35f;
        public float fadeTime = 0.6f;
        public bool interiorReflections = true;
        [Tooltip("Reflection strength while inside (lower = fewer shiny glints on cabinets and trim).")]
        [Range(0f, 1f)] public float interiorReflectionIntensity = 0.45f;

        private ConfiguratorManager manager;
        private Transform root;
        private readonly List<Light> lights = new List<Light>();
        private readonly List<float> targets = new List<float>();
        private ReflectionProbe probe;
        private SphericalHarmonicsL2 baseAmbient;
        private Color baseSky, baseEquator, baseGround;
        private float baseReflection = 1f;
        private bool inside;
        private float t;
        private Coroutine fade;

        public bool IsActive => inside;

        private void Awake() => manager = GetComponent<ConfiguratorManager>();

        private void OnEnable()
        {
            manager.VehicleChanged += Rebuild;
            if (manager.cameraController != null) manager.cameraController.InteriorChanged += OnInterior;
            if (manager.environment != null) manager.environment.Changed += OnEnvironment;
            if (manager.Rig != null) Rebuild();
        }

        private void OnDisable()
        {
            manager.VehicleChanged -= Rebuild;
            if (manager.cameraController != null) manager.cameraController.InteriorChanged -= OnInterior;
            if (manager.environment != null) manager.environment.Changed -= OnEnvironment;
            if (inside) { SetBlend(0f); inside = false; }
        }

        private void Rebuild()
        {
            if (root != null) Destroy(root.gameObject);
            lights.Clear();
            targets.Clear();
            var rig = manager.Rig;
            if (rig == null) return;

            // Prefer the measured cabin volume (the outer bounds include awnings, mirrors and roof gear).
            var lb = rig.HasInterior ? rig.interiorBounds : VehicleRig.CalculateLocalBounds(rig.transform);
            float w = lb.size.x, h = lb.size.y, L = lb.size.z;
            root = new GameObject("Interior Lighting").transform;
            root.SetParent(rig.transform, false);

            float y, zFront, zRear;
            if (rig.HasInterior)
            {
                // Measured cabin: lights just under the ceiling along the real centre line.
                y = lb.max.y - 0.12f;
                zFront = lb.max.z - 0.35f;
                zRear = lb.min.z + 0.35f;
                if (rig.interiorLightPoints.Count > 0)
                {
                    for (int i = 0; i < rig.interiorLightPoints.Count; i++)
                        Add("Ceiling Light " + (i + 1), rig.interiorLightPoints[i], Mathf.Max(2.4f, w * 1.6f), ceilingIntensity);
                }
                else
                    for (int i = 0; i < ceilingLights; i++)
                        Add("Ceiling Light " + (i + 1), new Vector3(lb.center.x, y, Mathf.Lerp(zFront, zRear, i / Mathf.Max(1f, ceilingLights - 1f))), Mathf.Max(2.4f, w * 1.6f), ceilingIntensity);
                Add("Fill Light", new Vector3(lb.center.x, lb.min.y + h * 0.45f, lb.center.z), Mathf.Max(2.5f, L * 0.7f), fillIntensity);
            }
            else
            {
                y = lb.min.y + h * 0.8f;
                zFront = lb.max.z - L * 0.24f;
                zRear = lb.min.z + L * 0.1f;
                for (int i = 0; i < ceilingLights; i++)
                {
                    float z = Mathf.Lerp(zFront, zRear, ceilingLights == 1 ? 0.5f : i / (float)(ceilingLights - 1));
                    Add("Ceiling Light " + (i + 1), new Vector3(lb.center.x, y, z), Mathf.Max(2.2f, w * 1.35f), ceilingIntensity);
                }
                // Low fill: opens up cabinets, benches and the floor.
                Add("Fill Light", new Vector3(lb.center.x, lb.min.y + h * 0.42f, (zFront + zRear) * 0.5f), Mathf.Max(2.5f, L * 0.55f), fillIntensity);
                // Cab light for the driver area.
                Add("Cab Light", new Vector3(lb.center.x, y, lb.max.z - L * 0.1f), Mathf.Max(1.8f, w), ceilingIntensity * 0.6f);
            }

            if (interiorReflections)
            {
                var pgo = new GameObject("Interior Reflections");
                pgo.transform.SetParent(root, false);
                pgo.transform.localPosition = new Vector3(lb.center.x, lb.min.y + h * 0.55f, rig.HasInterior ? lb.center.z : (zFront + zRear) * 0.5f);
                probe = pgo.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                probe.resolution = 128;
                probe.hdr = true;
                probe.boxProjection = true;
                probe.size = rig.HasInterior ? lb.size + new Vector3(0.1f, 0.1f, 0.1f) : new Vector3(w * 0.95f, h * 0.7f, L * 0.85f);
                probe.blendDistance = 0.3f;
                probe.importance = 10;
                probe.nearClipPlane = 0.05f;
                probe.enabled = false; // only while inside, so exterior paint keeps the sky reflections
            }

            bool nowInside = manager.cameraController != null && manager.cameraController.IsInterior;
            inside = false;
            t = 0f;
            SetBlend(0f);
            if (nowInside) OnInterior(true);
        }

        private void Add(string name, Vector3 localPos, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.color = lightColor;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            l.enabled = false;
            lights.Add(l);
            targets.Add(intensity);
        }

        private void OnInterior(bool value)
        {
            if (value == inside) return;
            inside = value;
            if (inside) CaptureAmbient();
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(Fade(inside ? 1f : 0f));
        }

        private void OnEnvironment(EnvironmentPreset p)
        {
            // The new environment replaced the ambient light: re-capture it and keep the interior boost.
            CaptureAmbient();
            if (inside) { SetBlend(t); RenderProbe(); }
        }

        private void CaptureAmbient()
        {
            baseAmbient = RenderSettings.ambientProbe;
            baseSky = RenderSettings.ambientSkyColor;
            baseEquator = RenderSettings.ambientEquatorColor;
            baseGround = RenderSettings.ambientGroundColor;
            baseReflection = RenderSettings.reflectionIntensity;
        }

        private IEnumerator Fade(float to)
        {
            if (to > 0f) { foreach (var l in lights) l.enabled = true; if (probe != null) probe.enabled = true; }
            float from = t;
            for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / Mathf.Max(0.05f, fadeTime))
            {
                SetBlend(Mathf.Lerp(from, to, k * k * (3f - 2f * k)));
                yield return null;
            }
            SetBlend(to);
            if (to > 0f) RenderProbe();
            else { foreach (var l in lights) l.enabled = false; if (probe != null) probe.enabled = false; }
            fade = null;
        }

        private void RenderProbe()
        {
            if (probe != null && probe.enabled) probe.RenderProbe();
        }

        private void SetBlend(float v)
        {
            t = v;
            for (int i = 0; i < lights.Count; i++) if (lights[i] != null) lights[i].intensity = targets[i] * v;
            if (manager.environment != null) manager.environment.SetExposureBoost(exposureBoost * v);

            RenderSettings.reflectionIntensity = Mathf.Lerp(baseReflection, Mathf.Min(baseReflection, interiorReflectionIntensity), v);
            float a = Mathf.Lerp(1f, ambientBoost, v);
            if (RenderSettings.ambientMode == AmbientMode.Trilight || RenderSettings.ambientMode == AmbientMode.Flat)
            {
                RenderSettings.ambientSkyColor = baseSky * a;
                RenderSettings.ambientEquatorColor = baseEquator * a;
                RenderSettings.ambientGroundColor = baseGround * a;
            }
            else
            {
                var sh = baseAmbient;
                sh *= a;
                RenderSettings.ambientProbe = sh;
            }
        }
    }
}
