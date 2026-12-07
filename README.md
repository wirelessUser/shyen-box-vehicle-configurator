
<img width="320" height="180" alt="image" src="https://github.com/user-attachments/assets/dd2adf85-3d03-480c-988c-8ec9e34802ed" />

<img width="320" height="180" alt="image" src="https://github.com/user-attachments/assets/a7c45352-0736-4092-af5c-f5b9107c5b12" />


<img width="320" height="180" alt="image" src="https://github.com/user-attachments/assets/f7e180ee-8e0e-4f05-b9c4-b25b41f1788a" />

<iframe width="1030" height="579" src="https://www.youtube.com/embed/U2jmCztDK_w" title="3D van , car  Configurator" frameborder="0" allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share" referrerpolicy="strict-origin-when-cross-origin" allowfullscreen></iframe>


# SHYEN BOX Vehicle Configurator

**A real-time 3D configurator for any car, van or truck, by AppFan Media.**
Unity 2021.3 LTS · Universal Render Pipeline · runs in the browser (WebGL), on desktop and on mobile.

> Copyright (C) 2026 AppFan Media. Licensed under the **[GNU GPLv3](LICENSE)** with additional terms and a Unity exception ([NOTICE.md](NOTICE.md)).
> If you distribute it or a modified version, including hosting a WebGL build, you must publish your full source under GPLv3, keep the AppFan Media notices and keep the visible **"Powered by SHYEN BOX · AppFan Media"** credit.
> For closed-source or attribution-free use, get a **commercial licence** from AppFan Media.

---

## Features
- **Any vehicle in minutes.** Import a GLB / glTF / FBX / OBJ model and get, automatically:
  - URP materials (clear-coat paint, glass, chrome)
  - openable doors, lights and feature hotspots
  - exterior and interior camera views
  - a priced option catalogue
- **Showroom quality.** A studio and a procedural open road, with day, golden hour, blue hour and night lighting. Reflections and post-processing are tuned for real-time.
- **Step inside.** Interior views light themselves automatically, with soft, matte cabin surfaces and no glare.
- **Rich buyer UI.**
  - category stepper, live pricing with a monthly finance estimate, and key figures
  - dimensions overlay, Inspire me (a random build), My garage (saved builds) and A/B compare
  - summary screen, shareable links and quote requests to your website
- **Hands-free guided tour.** A narrated walkthrough of every feature, with original synthesised music and sound effects.
- **White-label.** Rebrand the UI, 3D titles, number plates, decals and the web loader for a client in one dialog.

## Quick start
1. Install **Unity 2021.3.45f2** with **WebGL Build Support**.
2. Clone this repository and open the folder in Unity Hub.
3. Run **SHYEN BOX ▸ 1. Setup AAA Rendering (URP)**.
4. Run **SHYEN BOX ▸ Template ▸ Replace Vehicle Model…**, drag in your vehicle model, set the name and price, then click **Replace vehicle**.
5. Press **Play**.

The full guide is in [`Assets/VehicleConfigurator/README.md`](Assets/VehicleConfigurator/README.md). It covers options and prices, environments, branding, the web API and publishing.

## Not included
To respect third-party licences, this repository does **not** include the demo van model, Asset Store packs or HDRI sky photos. Use your own vehicle model. To use photo skies, add your own equirectangular images to `Assets/VehicleConfigurator/Settings/Road/Sky/`, named `SB_Sky_HDRI_GoldenHour.png` and `SB_Sky_HDRI_BlueHour.png`. Without them the road scenes use procedural skies.

Included third-party code keeps its own licence: [GLTFUtility](Assets/GLTFUtility-0.7/LICENSE.md) (MIT), Unity TextMesh Pro, and the Quicksand font.

## Licence
- **Open source:** [GNU GPLv3](LICENSE) with the additional terms in [NOTICE.md](NOTICE.md): keep the notices and the in-app credit, mark modified versions, and no use of the SHYEN BOX or AppFan Media names. A Unity exception allows the code to run inside the Unity engine.
- **Commercial:** for proprietary products, removing the attribution, full white-labelling or support, contact AppFan Media via [github.com/wirelessUser](https://github.com/wirelessUser).

**SHYEN BOX** and **AppFan Media** are names and trademarks of AppFan Media.




