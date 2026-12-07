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
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>
    /// Hands-free cinematic presentation for showrooms, trade fairs and sales demos: flies between shots,
    /// drifts slowly on each one, opens the doors, switches lighting moods and shows the vehicle at night.
    /// Any user input hands control back immediately.
    /// </summary>
    public class ShowcaseDirector : MonoBehaviour
    {
        public ConfiguratorManager manager;
        [Tooltip("Seconds per shot.")]
        public float shotLength = 6f;
        [Tooltip("Degrees per second of slow drift during a shot.")]
        public float driftSpeed = 4f;
        [Tooltip("Start the showcase automatically after this many idle seconds (0 = never).")]
        public float autoStartAfterIdle = 0f;

        public bool IsPlaying { get; private set; }
        public event System.Action<bool> StateChanged;

        private Coroutine routine;
        private float startedAt;

        private void Awake()
        {
            if (manager == null) manager = FindObjectOfType<ConfiguratorManager>();
        }

        public void Toggle()
        {
            if (IsPlaying) Stop(); else Play();
        }

        public void Play()
        {
            if (manager == null || manager.Rig == null || manager.cameraController == null) return;
            if (routine != null) StopCoroutine(routine);
            IsPlaying = true;
            startedAt = Time.unscaledTime;
            routine = StartCoroutine(Run());
            StateChanged?.Invoke(true);
        }

        public void Stop()
        {
            if (!IsPlaying) return;
            if (routine != null) StopCoroutine(routine);
            routine = null;
            IsPlaying = false;
            var cam = manager != null ? manager.cameraController : null;
            if (cam != null) cam.autoRotate = true;
            StateChanged?.Invoke(false);
        }

        private void Update()
        {
            if (IsPlaying)
            {
                // Hand control back on any real input (grace period so the click that started it doesn't stop it).
                bool input = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.touchCount > 0 ||
                             Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f || Input.anyKeyDown;
                if (input && Time.unscaledTime - startedAt > 0.6f) Stop();
            }
            else if (autoStartAfterIdle > 0f && manager != null && manager.cameraController != null &&
                     manager.cameraController.IdleTime > autoStartAfterIdle)
            {
                Play();
            }
        }

        private IEnumerator Run()
        {
            var cam = manager.cameraController;
            var rig = manager.Rig;
            cam.autoRotate = false;
            var env = manager.environment;
            int shot = 0;

            while (IsPlaying)
            {
                if (rig == null || rig.viewpoints.Count == 0) yield break;
                var vp = rig.viewpoints[shot % rig.viewpoints.Count];
                cam.GoTo(vp);

                // Story beats: doors open on the interior / side shots, close elsewhere.
                bool reveal = vp.interior || vp.id == "side" || vp.id == "rear34";
                manager.SetAllPartsOpen(reveal);

                // Change mood every full loop.
                if (shot > 0 && shot % rig.viewpoints.Count == 0 && env != null && env.presets.Count > 1) env.Next();

                float t = 0f;
                yield return new WaitForSecondsRealtime(cam.transitionTime);
                while (t < shotLength && IsPlaying)
                {
                    t += Time.unscaledDeltaTime;
                    // Gentle drift keeps every shot alive, like a slow dolly move.
                    cam.Nudge(driftSpeed * Time.unscaledDeltaTime * (vp.interior ? 0.6f : 1f), 0f);
                    yield return null;
                }
                shot++;
            }
        }
    }
}
