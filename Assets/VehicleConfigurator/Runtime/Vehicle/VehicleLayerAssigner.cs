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

namespace AppFanMedia.ShyenBox.Configurator
{
    /// <summary>
    /// Moves every spawned vehicle onto its own layer so the showroom reflection probe captures the studio,
    /// not the inside of the vehicle (which would darken and mirror the paint).
    /// </summary>
    [RequireComponent(typeof(ConfiguratorManager))]
    public class VehicleLayerAssigner : MonoBehaviour
    {
        [Range(0, 31)] public int layer = 8;
        private ConfiguratorManager manager;

        private void OnEnable()
        {
            manager = GetComponent<ConfiguratorManager>();
            manager.VehicleChanged += Assign;
            Assign();
        }

        private void OnDisable()
        {
            if (manager != null) manager.VehicleChanged -= Assign;
        }

        private void Assign()
        {
            if (manager == null || manager.Rig == null) return;
            foreach (var t in manager.Rig.GetComponentsInChildren<Transform>(true))
                if (t.GetComponent<Hotspot>() == null) t.gameObject.layer = layer;
        }
    }
}
