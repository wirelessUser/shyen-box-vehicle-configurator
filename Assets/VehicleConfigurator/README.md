# SHYEN BOX Vehicle Configurator — Template Guide

**By AppFan Media.** Copyright (C) 2026 AppFan Media. GNU GPLv3 with additional terms. See `LICENSE` and `NOTICE.md` in the repository root, or get a commercial licence from AppFan Media.

A real-time 3D configurator for any car, van or truck. Unity 2021.3 LTS + URP, runs in the browser (WebGL), desktop and mobile.

## Quick start
1. Open the project in Unity 2021.3.45f2 (install **WebGL Build Support** in Unity Hub for web builds).
2. Open `Assets/Scenes/SampleScene.unity` and press **Play**.

## Put your own vehicle in
**SHYEN BOX ▸ Template ▸ Replace Vehicle Model…**
- Drag in a GLB / glTF / FBX / OBJ model, set the name and base price, then click **Replace vehicle**. Or click **Add as another model** to list several models under *Change model*.
- The import step does all of this automatically:
  - converts the materials to editable URP materials (clear-coat paint, glass, chrome)
  - compresses the meshes and textures for the web
  - finds the doors, bonnet and tailgate, and sets them up to open
  - adds headlights, feature hotspots, exterior and interior camera views
  - builds a priced option catalogue
- If a model faces the wrong way, set **Front of vehicle** or tick **Turn around 180°**.

## Re-brand for a client
**SHYEN BOX ▸ Template ▸ White-label Branding…**
- Set the brand name, slogan, accent colour and logo.
- These update: the UI, intro, 3D showroom titles, number plates, body decals, TV screen, web loading page, screenshot file names and quote messages.

## Buyer-facing features
- **Guided tour:** the highlighted button in the header starts a hands-free, narrated walkthrough of every feature. In web builds the browser reads it aloud. The buyer can pause it, skip a step or end it, and their own build is restored at the end.
- **Key figures and finance:** length, width and height (measured from the model), a live options count, and a monthly payment under the price. Set months, APR and deposit on the vehicle's Definition asset (`financeMonths = 0` hides it).
- **Step-by-step flow:** a progress bar and Back / Next buttons step through the categories, ending at Review & quote.
- **Dimensions overlay, Inspire me** (random build), **My garage** (saved builds on the device) and **Compare** (A/B against the latest saved build, with the price difference).

## Edit options and prices
- Select the vehicle's `… Definition.asset`.
- Each **category** (Paint, Wheels, Accessories, Comfort & Living, Packages…) holds **options**. Each option has:
  - a price and description
  - **actions** that change the vehicle: set paint, set material, set colour, set texture, set emission, show or hide parts
  - **requires** and **excludes** rules, e.g. a package that requires its items and gives a discount, or a roof box that excludes the solar roof
- Customer configurations are saved between visits and can be shared as a link (`#cfg=…`).

## Environments and lighting
- The environments are Studio, Garage, Open Road (day), Golden Hour Road, Blue Hour Road, Night Road and Night Studio. Pick one with the **Scene** button.
- The road skies are real photographed panoramas (`Settings/Road/Sky`). The sun light is lined up with the sun in each photo. To use your own sky, replace the PNG with any equirectangular image.
- To add your own, create **Vehicle Configurator ▸ Environment Preset** and add it to *EnvironmentManager ▸ Presets*.
- The interior lights up automatically when the camera steps inside. Adjust it in the **InteriorLighting** component.

## Web page integration
```js
// listen
window.addEventListener("shyenbox", e => console.log(e.detail.type, e.detail.payload));
// control
unityInstance.SendMessage("ConfiguratorBridge", "Select", "paint:paint-shyen-amber");
unityInstance.SendMessage("ConfiguratorBridge", "ApplyShareCode", "<code>");
```
Quote requests arrive as a `quote` event with the full configuration as JSON. Send it to your CRM.

## Publish
1. Run **SHYEN BOX ▸ 4. Apply WebGL Release Settings**.
2. Run **SHYEN BOX ▸ 6. Build WebGL (Release)**.
3. Upload `Builds/WebGL`. The build uses Brotli compression with a decompression fallback, so it works on any static host.

## Licence and attribution
- Every source file carries the AppFan Media copyright header, and all code lives in the `AppFanMedia.ShyenBox.*` namespaces.
- Every build shows **"Powered by SHYEN BOX · AppFan Media"**: in the app, on the intro and summary screens, in quote payloads (`poweredBy`), and on the web loading page.
- The GPLv3 additional terms (NOTICE.md) require you to keep the notices and the credit. White-label branding changes your client's brand, never the credit. Closed-source use or removing the credit needs a commercial licence from AppFan Media.

## Sound
- `ConfiguratorAudio` (added automatically) plays UI clicks, option chimes, camera whooshes, door and light sounds, and an original ambient score during the Guided Tour. All of it is synthesised at runtime, with no audio files to download.
- To use your own music or effects, assign clips in the Inspector. Buyers can switch sound on or off in the toolbar.
