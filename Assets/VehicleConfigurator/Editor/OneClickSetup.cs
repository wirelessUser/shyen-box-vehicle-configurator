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

using UnityEditor;
using UnityEngine;

namespace AppFanMedia.ShyenBox.Configurator.EditorTools
{
    /// <summary>Runs the whole pipeline: rendering, vehicle import (the van in the open scene), showroom, WebGL settings.</summary>
    public static class OneClickSetup
    {
        [MenuItem("SHYEN BOX/★ One-Click Setup (do everything)", priority = 0)]
        public static void Run()
        {
            var vehicle = Selection.activeGameObject != null ? Selection.activeGameObject : VehicleImportWizard.GuessSceneVehicle();
            if (vehicle == null)
            {
                EditorUtility.DisplayDialog("SHYEN BOX", "Open the scene that contains your vehicle (or select the vehicle model), then run this again.", "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("SHYEN BOX — One-Click Setup",
                $"This will:\n\n1. Set up AAA URP rendering (quality levels, SSAO, post FX)\n2. Convert '{vehicle.name}' into a configurable vehicle\n3. Build the SHYEN BOX showroom scene\n4. Apply WebGL release settings\n\nYour original scenes and model are not modified.",
                "Do it", "Cancel")) return;

            RenderingSetup.Run(false);
            var result = VehicleImportWizard.Build(vehicle, "SHYEN BOX Nomad", "Your home. Anywhere.", 64900f, "$", 0f,
                VehicleImportWizard.ForwardAxis.Auto, false, true, true, true, true, true, true);
            if (result.definition == null) return;
            WebGLSettings.Apply();
            ShowroomBuilder.Build(result.definition);
        }
    }
}
