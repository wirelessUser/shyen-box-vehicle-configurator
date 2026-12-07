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
using UnityEngine.EventSystems;

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>
    /// Showroom camera: orbit / pan / zoom with inertia for mouse and touch, smooth fly-to viewpoints,
    /// interior look-around, idle turntable, ground clamping, and click-to-open doors / hotspots.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class OrbitCameraController : MonoBehaviour
    {
        [Header("Input")]
        public float rotateSpeed = 0.25f;
        public float touchRotateSpeed = 0.2f;
        public float zoomSpeed = 0.12f;
        public float panSpeed = 1f;
        [Tooltip("How quickly drag velocity fades after release (higher = stops sooner).")]
        public float inertiaDamping = 5f;
        [Tooltip("Camera smoothing time in seconds.")]
        public float smoothTime = 0.12f;

        [Header("Limits")]
        public float minPitch = -2f;
        public float maxPitch = 80f;
        public float interiorMinPitch = -55f;
        public float interiorMaxPitch = 55f;
        [Tooltip("Minimum / maximum distance as a multiple of the vehicle length.")]
        public float minDistanceFactor = 0.55f;
        public float maxDistanceFactor = 2.6f;
        public float minFov = 20f;
        public float maxFov = 85f;
        [Tooltip("Keep the camera this far above the floor.")]
        public float groundClearance = 0.12f;
        [Tooltip("How far the user may pan away from the vehicle, as a multiple of its length.")]
        public float maxPanFactor = 0.6f;

        [Header("Turntable")]
        public bool autoRotate = true;
        public float autoRotateSpeed = 6f;
        public float idleSecondsBeforeAutoRotate = 8f;

        [Header("Fly-to")]
        public float transitionTime = 1.1f;

        public Camera Camera { get; private set; }
        public bool IsInterior => interior;
        /// <summary>0..1 — screen fade used when stepping into or out of the vehicle (the UI draws it).</summary>
        public float CrossFade { get; private set; }
        public event Action<bool> InteriorChanged;
        private Coroutine stepRoutine;
        public bool IsUserInteracting => dragging || pinching;
        public float IdleTime => Time.unscaledTime - lastInputTime;
        public bool IsMoving => transitioning || Mathf.Abs(yawVel) > 0.01f || Mathf.Abs(pitchVel) > 0.01f || autoRotating;
        public event Action<AnimatedPart> PartClicked;
        public event Action<Hotspot> HotspotClicked;

        private VehicleRig rig;
        private float yaw, pitch, distance, fov;
        private float tYaw, tPitch, tDistance, tFov;
        private Vector3 pivot, tPivot, basePivot;
        private float yawVel, pitchVel;
        private float sYawV, sPitchV, sDistV, sFovV;
        private Vector3 sPivotV;
        private bool interior;
        private bool dragging, pinching, panning, pointerOnUi, autoRotating;
        private Vector2 pressPos, lastPos;
        private float pressTime, lastInputTime;
        private float lastPinchDist;
        private Vector2 lastPinchCenter;

        private bool transitioning;
        private float transitionT;
        private float fromYaw, fromPitch, fromDistance, fromFov;
        private Vector3 fromPivot;

        private float vehicleLength = 5f;
        private float floorY;

        private void Awake()
        {
            Camera = GetComponent<Camera>();
            fov = tFov = Camera.fieldOfView;
            distance = tDistance = 8f;
            lastInputTime = Time.unscaledTime;
        }

        public void SetVehicle(VehicleRig vehicle)
        {
            rig = vehicle;
            if (rig == null) return;
            var lb = VehicleRig.CalculateLocalBounds(rig.transform);
            vehicleLength = Mathf.Max(lb.size.z, lb.size.x, 1f);
            floorY = rig.WorldBounds.min.y;
            basePivot = rig.transform.TransformPoint(lb.center);
        }

        /// <summary>Flies to a viewpoint (instantly if <paramref name="snap"/>).</summary>
        public void GoTo(Viewpoint vp, bool snap = false)
        {
            if (vp == null || rig == null) return;
            float vehicleYaw = rig.transform.eulerAngles.y;
            var target = rig.transform.TransformPoint(vp.localPivot);
            if (stepRoutine != null) { StopCoroutine(stepRoutine); stepRoutine = null; CrossFade = 0f; }
            if (!snap && vp.interior != interior && isActiveAndEnabled)
            {
                // Never fly through the bodywork: dip to black, cut, and fade back in.
                stepRoutine = StartCoroutine(StepThrough(vp, target, vehicleYaw));
                return;
            }
            SetInterior(vp.interior);
            BeginTransition(target, vehicleYaw + vp.yaw, vp.pitch, vp.distance, vp.fieldOfView, snap);
        }

        private System.Collections.IEnumerator StepThrough(Viewpoint vp, Vector3 target, float vehicleYaw)
        {
            const float half = 0.35f;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / half) { CrossFade = t * t; yield return null; }
            CrossFade = 1f;
            SetInterior(vp.interior);
            // Start slightly off the final framing so the reveal has a gentle push-in.
            BeginTransition(target, vehicleYaw + vp.yaw, vp.pitch, vp.distance, vp.fieldOfView, true);
            fov = vp.fieldOfView + 8f;
            yaw = tYaw - (vp.interior ? 12f : -18f);
            if (!vp.interior) distance = tDistance * 1.15f;
            ApplyTransform();
            fromPivot = pivot; fromYaw = yaw; fromPitch = pitch; fromDistance = distance; fromFov = fov;
            transitionT = 0f;
            transitioning = true;
            yield return null;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / (half * 1.6f)) { CrossFade = 1f - t * (2f - t); yield return null; }
            CrossFade = 0f;
            stepRoutine = null;
        }

        private void SetInterior(bool value)
        {
            if (interior == value) return;
            interior = value;
            InteriorChanged?.Invoke(value);
        }

        public void GoTo(string viewpointId, bool snap = false)
        {
            if (rig == null) return;
            GoTo(rig.GetViewpoint(viewpointId), snap);
        }

        public void FocusOn(Vector3 worldPoint, float dist, float fieldOfView = 32f)
        {
            SetInterior(false);
            // Keep the current horizontal angle so the move feels natural.
            BeginTransition(worldPoint, tYaw, Mathf.Clamp(tPitch, 5f, 35f), dist, fieldOfView, false);
        }

        private void BeginTransition(Vector3 newPivot, float newYaw, float newPitch, float newDist, float newFov, bool snap)
        {
            tPivot = newPivot;
            tYaw = Mathf.Repeat(newYaw - yaw + 180f, 360f) - 180f + yaw; // shortest way round
            tPitch = newPitch;
            tDistance = newDist;
            tFov = newFov;
            yawVel = pitchVel = 0f;
            lastInputTime = Time.unscaledTime;

            if (snap)
            {
                pivot = tPivot; yaw = tYaw; pitch = tPitch; distance = tDistance; fov = tFov;
                transitioning = false;
                ApplyTransform();
                return;
            }
            fromPivot = pivot; fromYaw = yaw; fromPitch = pitch; fromDistance = distance; fromFov = fov;
            transitionT = 0f;
            transitioning = true;
        }

        private void LateUpdate()
        {
            if (rig == null) return;
            HandleInput();

            float dt = Time.unscaledDeltaTime;
            if (transitioning)
            {
                transitionT += dt / Mathf.Max(0.05f, transitionTime);
                float e = EaseInOut(Mathf.Clamp01(transitionT));
                // Arc the distance outwards a little mid-flight for a cinematic swoop.
                float swoop = interior ? 0f : Mathf.Sin(e * Mathf.PI) * vehicleLength * 0.12f;
                pivot = Vector3.Lerp(fromPivot, tPivot, e);
                yaw = Mathf.Lerp(fromYaw, tYaw, e);
                pitch = Mathf.Lerp(fromPitch, tPitch, e);
                distance = Mathf.Lerp(fromDistance, tDistance, e) + swoop;
                fov = Mathf.Lerp(fromFov, tFov, e);
                if (transitionT >= 1f) transitioning = false;
            }
            else
            {
                // Inertia after a drag.
                if (!dragging)
                {
                    tYaw += yawVel * dt;
                    tPitch += pitchVel * dt;
                    float k = Mathf.Exp(-inertiaDamping * dt);
                    yawVel *= k;
                    pitchVel *= k;
                }

                autoRotating = autoRotate && !interior && IdleTime > idleSecondsBeforeAutoRotate;
                if (autoRotating) tYaw += autoRotateSpeed * dt;

                ClampTargets();
                yaw = Mathf.SmoothDamp(yaw, tYaw, ref sYawV, smoothTime, Mathf.Infinity, dt);
                pitch = Mathf.SmoothDamp(pitch, tPitch, ref sPitchV, smoothTime, Mathf.Infinity, dt);
                distance = Mathf.SmoothDamp(distance, tDistance, ref sDistV, smoothTime, Mathf.Infinity, dt);
                fov = Mathf.SmoothDamp(fov, tFov, ref sFovV, smoothTime, Mathf.Infinity, dt);
                pivot = Vector3.SmoothDamp(pivot, tPivot, ref sPivotV, smoothTime, Mathf.Infinity, dt);
            }
            ApplyTransform();
        }

        private void ClampTargets()
        {
            if (interior)
            {
                tPitch = Mathf.Clamp(tPitch, interiorMinPitch, interiorMaxPitch);
                tFov = Mathf.Clamp(tFov, minFov + 20f, maxFov);
            }
            else
            {
                tPitch = Mathf.Clamp(tPitch, minPitch, maxPitch);
                tDistance = Mathf.Clamp(tDistance, vehicleLength * minDistanceFactor * 0.35f, vehicleLength * maxDistanceFactor);
                tFov = Mathf.Clamp(tFov, minFov, maxFov);
                var offset = tPivot - basePivot;
                float max = vehicleLength * maxPanFactor;
                if (offset.magnitude > max) tPivot = basePivot + offset.normalized * max;
            }
        }

        private void ApplyTransform()
        {
            var rot = Quaternion.Euler(pitch, yaw + 180f, 0f);
            var pos = pivot - rot * Vector3.forward * distance;
            if (!interior && pos.y < floorY + groundClearance)
            {
                pos.y = floorY + groundClearance;
                rot = Quaternion.LookRotation(pivot - pos, Vector3.up);
            }
            transform.SetPositionAndRotation(pos, rot);
            Camera.fieldOfView = fov;
        }

        // ------------------------------------------------------------------ Input

        private void HandleInput()
        {
            if (Input.touchSupported && Input.touchCount > 0) HandleTouch();
            else HandleMouse();
        }

        private void HandleMouse()
        {
            var mouse = (Vector2)Input.mousePosition;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f && !overUi) Zoom(scroll * zoomSpeed * 1.2f);

            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                pointerOnUi = overUi;
                if (!pointerOnUi)
                {
                    dragging = true;
                    panning = !Input.GetMouseButton(0) || Input.GetKey(KeyCode.LeftShift);
                    pressPos = lastPos = mouse;
                    pressTime = Time.unscaledTime;
                    yawVel = pitchVel = 0f;
                    Touched();
                }
            }

            if (dragging)
            {
                var delta = mouse - lastPos;
                lastPos = mouse;
                if (panning) Pan(delta);
                else Rotate(delta, rotateSpeed);
            }

            if (Input.GetMouseButtonUp(0) || Input.GetMouseButtonUp(1) || Input.GetMouseButtonUp(2))
            {
                if (dragging && !panning && IsClick(mouse)) Click(mouse);
                if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2)) dragging = false;
            }

            // Keyboard shortcuts for desktop power users.
            if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null)
            {
                float k = Time.unscaledDeltaTime * 90f;
                if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) { tYaw -= k; Touched(); }
                if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) { tYaw += k; Touched(); }
                if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) { tPitch += k * 0.5f; Touched(); }
                if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) { tPitch -= k * 0.5f; Touched(); }
            }
        }

        private void HandleTouch()
        {
            if (Input.touchCount == 1 && !pinching)
            {
                var t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began)
                {
                    pointerOnUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId);
                    if (!pointerOnUi)
                    {
                        dragging = true;
                        panning = false;
                        pressPos = lastPos = t.position;
                        pressTime = Time.unscaledTime;
                        yawVel = pitchVel = 0f;
                        Touched();
                    }
                }
                else if (dragging && (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary))
                {
                    var delta = t.position - lastPos;
                    lastPos = t.position;
                    Rotate(delta, touchRotateSpeed);
                }
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    if (dragging && t.phase == TouchPhase.Ended && IsClick(t.position)) Click(t.position);
                    dragging = false;
                }
            }
            else if (Input.touchCount >= 2)
            {
                var a = Input.GetTouch(0);
                var b = Input.GetTouch(1);
                float d = Vector2.Distance(a.position, b.position);
                var c = (a.position + b.position) * 0.5f;
                if (!pinching)
                {
                    pointerOnUi = EventSystem.current != null &&
                                  (EventSystem.current.IsPointerOverGameObject(a.fingerId) || EventSystem.current.IsPointerOverGameObject(b.fingerId));
                    pinching = !pointerOnUi;
                    dragging = false;
                    lastPinchDist = d;
                    lastPinchCenter = c;
                    yawVel = pitchVel = 0f;
                }
                else
                {
                    float dpi = Screen.dpi > 0 ? Screen.dpi : 160f;
                    Zoom((d - lastPinchDist) / dpi * 1.6f);
                    Pan(c - lastPinchCenter);
                    lastPinchDist = d;
                    lastPinchCenter = c;
                }
                Touched();
            }
            else
            {
                pinching = false;
                dragging = false;
            }
        }

        private bool IsClick(Vector2 pos) => (pos - pressPos).sqrMagnitude < 64f && Time.unscaledTime - pressTime < 0.35f;

        private void Rotate(Vector2 delta, float speed)
        {
            transitioning = false;
            // Interior look-around turns the opposite way so it feels like turning your head.
            float sign = interior ? -1f : 1f;
            float dYaw = delta.x * speed * sign;
            float dPitch = -delta.y * speed * sign;
            tYaw += dYaw;
            tPitch += dPitch;
            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            yawVel = Mathf.Lerp(yawVel, dYaw / dt, 0.5f);
            pitchVel = Mathf.Lerp(pitchVel, dPitch / dt, 0.5f);
            Touched();
        }

        private void Zoom(float amount)
        {
            transitioning = false;
            if (interior) tFov = Mathf.Clamp(tFov - amount * 20f, minFov + 20f, maxFov);
            else tDistance *= 1f - Mathf.Clamp(amount, -0.5f, 0.5f);
            Touched();
        }

        private void Pan(Vector2 delta)
        {
            if (interior) return;
            transitioning = false;
            float scale = distance * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 2f / Mathf.Max(1, Screen.height) * panSpeed;
            tPivot -= transform.right * delta.x * scale + transform.up * delta.y * scale;
            Touched();
        }

        private void Touched() => lastInputTime = Time.unscaledTime;

        private void Click(Vector2 screenPos)
        {
            var ray = Camera.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out var hit, 500f, ~0, QueryTriggerInteraction.Collide))
            {
                var hs = hit.collider.GetComponentInParent<Hotspot>();
                if (hs != null) { HotspotClicked?.Invoke(hs); return; }
                var part = hit.collider.GetComponentInParent<AnimatedPart>();
                if (part != null && part.clickable)
                {
                    part.Toggle();
                    PartClicked?.Invoke(part);
                }
            }
        }

        /// <summary>Scripted camera drift (used by the showcase). Does not count as user input.</summary>
        public void Nudge(float deltaYaw, float deltaPitch)
        {
            if (transitioning) return;
            tYaw += interior ? -deltaYaw : deltaYaw;
            tPitch += deltaPitch;
        }

        /// <summary>Returns to the vehicle's default framing after free panning.</summary>
        public void Recenter()
        {
            if (interior && rig != null)
            {
                var outside = rig.viewpoints.Find(v => !v.interior);
                if (outside != null) { GoTo(outside); return; }
            }
            SetInterior(false);
            BeginTransition(basePivot, tYaw, 10f, vehicleLength * 1.3f + 1.5f, 35f, false);
        }

        private static float EaseInOut(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
    }
}
