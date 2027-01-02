# RIVAL FIRMS — MACHINE-READABLE BLENDER ART BIBLE
**Engine Target:** Unity 6 (URP 3D) | **DCC:** Blender 5.3+ (`bpy` Python Automation) | **Export Format:** `.fbx` (`apply_scale_options='FBX_SCALE_ALL'`, `axis_forward='-Z'`, `axis_up='Y'`, `use_mesh_modifiers=True`, `path_mode='COPY'`, `embed_textures=True`)
**Rival Firms:**
* **Firm A (Legacy Corporate):** **JK Morgan** — Direct visual translation of the *Dale & Dawson* Game Reference Set (90s/early-2000s enclosed corporate cubicle office, drop-ceiling fluorescents, beige CRTs, sage/taupe drywall, warm honey wood).
* **Firm B (Modern Quant Trading Floor):** **Coldman Snacks** — Strict low-poly *Dale & Dawson* style translation of the *Jane Street* Quant Reference Photo (high-key bright open-plan trading floor, white bench desk banks, silver articulated multi-monitor arms, cantilevered pale-oak mezzanine with black-mullioned glass, charcoal carpet, vibrant casual-wear pops).

---

## 0. CURRENT LOOK (OVERRIDES OLDER VALUES BELOW)

The target is the *Dale & Dawson* reference pair: a warm tan open office, and a sage green boss office. Where this section and a later one disagree, **this section wins**.

* **Colours live in one file:** `unity/Assets/Editor/StylePalette.cs`. It creates a shared material per `MAT_*` name and links every model to it. Change colours there, not in Blender: Blender colours arrive in Unity too dark and without glow.
* **To apply changes:** run **Rival Firms → Apply Style Pass (Look, Signs, Characters)** in Unity. It rebuilds the ceilings, trims, signs, decor, lighting and prefabs, and is safe to run again.
* **Models:** `tools/blender/style_pass/generate_style_pass_assets.py` generates the character, door, plant, wall decor and every `ITM_*` item. `tools/blender/lived_in/generate_lived_in_assets.py` generates the clutter, café, plant room and street (`LIV_*` and `OUT_*`, in `Models/LivedIn`).
* **Textures:** `tools/textures/make_surfaces.py` makes the seamless floors, tiles, brick and marble in `Textures/LivedIn`. They are pale on purpose: `StylePassBuilder.LivedIn.cs` tints them, and that file also places every prop.

| Element | Look |
| :--- | :--- |
| **Ceilings and floors** | Different for each firm and room. See "How Each Part Looks" in [04](04-office-layout.md) |
| **Walls** | JK Morgan tan `#C9B184` with wood panels below, boss office sage `#7C9080`, Coldman Snacks white `#E2DFD7`, dark skirting and cornice `#2B2927` |
| **Doors** | Orange-brown wood `#A67343`, dark kick plate and frame, tall narrow window, lever handle |
| **Characters** | One shared body, `CHR_OfficeWorker`: big head, small square eyes, angry brows, three hairstyles. Clothes show the role: shirt and tie, dark jacket for the Boss, vests for some Analysts, undershirt when bonked. Both firms dress alike, so clothes never show a team |
| **Name tags** | Thin cream text above the head that faces the viewer and fades with distance. The same colour for everyone, so it never gives away a firm. |
| **Signs** | Mounted plaques in Bebas Neue: navy for JK Morgan, wine red for Coldman Snacks, dark grey for rooms, yellow for breakers and maintenance |
| **Computers** | Beige CRTs or slim monitors with a light grey desktop, small icons and the firm logo |
| **Camera effects** | Bloom, neutral tonemapping, soft vignette, light film grain, faint colour fringing |

---

## 1. GLOBAL STYLE DNA & BLENDER PIPELINE RULES (STRICT RULES FOR BOTH FIRMS)

Every Blender asset for **JK Morgan**, **Coldman Snacks**, and **Shared Zones** MUST obey these rules verbatim to eliminate style drift.

### 1.1 Scale, Units & Origins
* **Scene Units:** `bpy.context.scene.unit_settings.system = 'METRIC'`, `scale_length = 1.0` (`1 Blender Unit = 1.0 Meter`).
* **Coordinate Space:** Blender native `Z-up`, `-Y` forward (front of desks, monitors, doors, and characters faces `-Y` in Blender so Unity FBX import maps `-Y` → `+Z` forward cleanly).
* **Origin Placement Rules:**
  * **Floor Props & Furniture** (desks, chairs, bookshelves, servers, printers, couches, plants, trash bins): **Bottom-Center** `(X=0, Y=0, Z=0 at lowest bounding vertex)`.
  * **Modular Architecture** (wall panels, columns, floor tiles, ceiling tiles, cubicle dividers, mezzanine modules): **Bottom-Center** `(X=0, Y=0, Z=0)` snapped to `0.5m` grid increments.
  * **Hinged Doors:** **Bottom-Hinge Pivot** `(X=0, Y=0, Z=0 at hinge edge)` so Z-rotation in Blender / Y-rotation in Unity swings cleanly.
  * **Desktop Clutter** (monitors, keyboards, mugs, phones, binders, water bottles): **Bottom-Center** `(Z=0 at resting contact plane)`.
  * **Wall-Mounted Props** (posters, whiteboards, breaker panels, stock tickers, clocks, nameplates): **Back-Center** `(Y=0 at rear mounting face)`.
  * **Characters:** **Bottom-Center between feet** `(Z=0 at shoe soles)`.
* **Pre-Export Transform Lock:** Every object MUST run `bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)` so `Scale == (1.0, 1.0, 1.0)` and `Rotation == (0.0, 0.0, 0.0)` before FBX export.

### 1.2 Geometry & Proportions (Extracted from Game Reference Set)
* **Chunky Stylized Silhouette:** No razor-thin planes (`< 0.015m`). Thicken bezels, frames, tabletops, and partitions to read clearly at low-poly distance:
  * Desk surfaces: `0.04m–0.05m` thick.
  * Monitor bezels / frames: `0.03m–0.05m` (Firm A CRT) or `0.018m–0.025m` (Firm B LCD).
  * Cubicle dividers / wall trims: `0.06m–0.10m` thick.
  * Doorframes / window mullions: `0.05m–0.08m` wide.
* **Blocky Low-Poly Primitives:** Cylinders use `8–12` sides (cups, legs, monitor arms, bottles) or `16` sides max (hero rounded columns/water jugs). Spheres/heads use `12×8` UV-spheres or subdivided cubes (level 2).
* **Character Proportions (1.80m total height, matching Unity `CharacterController` height `1.8m`, radius `0.35m`):**
  * Oversized rounded-block head: `0.34m W × 0.36m H × 0.34m D` (center at `Z = 1.56m`), distinct molded hair cap + bold dark-brown/black brow/eye blocks, minimal/no nose/mouth geometry (classic *Dale & Dawson* charm).
  * Boxy torso with crisp shoulder bevel: `0.48m W × 0.54m H × 0.28m D` (`Z = 0.84m–1.38m`).
  * Tapered cylindrical/boxy arms (`0.12m` diameter) and legs (`0.16m` width per leg, `Z = 0.0m–0.84m`) with chunky flat shoes (`0.12m H`).

### 1.3 Blender Modeling & Shading Standards
* **Shading Mode:**
  * Default for **Architecture, Desks, Monitors, Cubicles, Cabinets, Bookshelves:** `Shade Flat` (`mesh.polygons.foreach_set('use_smooth', [False]*len(mesh.polygons))`) OR `Shade Smooth` with `EDGE_SPLIT` modifier (`split_angle = math.radians(35.0)`).
  * **Characters, Chairs, Couches, Mugs, Plants, Bottles:** Smooth shading with sharp edges split at `38°` (`bpy.ops.mesh.edges_select_sharp(sharpness=math.radians(38.0))` + `EDGE_SPLIT` modifier) so silhouettes feel plump/friendly while creases stay crisp.
* **Standard Modifier Rules (Applied on Export):**
  * `BEVEL`: `width = 0.012m–0.025m` (furniture/props), `segments = 1` (single chamfer for crisp low-poly edge catchlight), `limit_method = 'ANGLE'`, `angle_limit = math.radians(35.0)`, `clamp_overlap = True`.
  * `SOLIDIFY`: `thickness = 0.02m–0.04m` for any hollow shell (mug walls, lampshades, hoodie collars, monitor housings, trash bins).
* **Topology & Validation:**
  * Strict manifold geometry: quads and tris only (`bmesh.ops.triangulate` on any face with `len(f.verts) > 4` prior to export).
  * Consistent outward normals (`bmesh.ops.recalc_face_normals`).
  * Zero loose vertices, zero degenerate faces (`area < 1e-6`), zero non-manifold edges.

### 1.4 Polycount Budgets (Strict Triangle Ceilings)
| Asset Category | Max Triangles (Tris) | Notes |
| :--- | :---: | :--- |
| **Hero Props** (desks, ergonomic chairs, 4-monitor rigs, exec desks, servers, printers, couches) | `≤ 1,800` | Multi-monitor arm rigs may reach `2,200` tris max |
| **Small Clutter** (mugs, keyboards, mice, phones, water bottles, binders, hoodies, pennants) | `≤ 300` | Mugs/bottles `≤ 160` tris |
| **Characters** (base body + modular clothing + hair) | `≤ 2,400` | Rig/LOD-friendly blocky stylized topology |
| **Modular Architecture** (wall panels, columns, floor/ceiling tiles, glass partitions, mezzanine) | `≤ 600` | Single-piece room shells excluded; per-module ceiling |

### 1.5 Blender Texturing & UV Strategy
* **Primary Strategy:** **Multi-Slot Principled BSDF Materials + Compact Baked/Procedural 256×256 Subtle Grain Maps** (no heavy 4K PBR textures).
  * Every asset assigns clean named material slots (`MAT_JMK_*` for JK Morgan, `MAT_CSN_*` for Coldman Snacks, `MAT_SHD_*` for Shared) using Principled BSDF nodes so Unity FBX import automatically maps clean URP Lit materials with exact base colors, metallic, roughness, and emission.
  * For surfaces requiring readable graphics (screen displays, whiteboards, framed posters, nameplate plaques, stock tickers, company signs), generate crisp procedural/PIL `256×256` or `512×256` PNG textures packed into `.blend` and exported alongside `.fbx` (`embed_textures=True`).
* **UV Rules:**
  * Every mesh MUST have a valid `UVMap` layer (`Smart UV Project`, `angle_limit=66°`, `island_margin=0.02`).
  * Texel density target for graphic panels: `256 px/m`.
  * Keep materials deduplicated across the firm kit (never create `.001` duplicate materials).

---

## 2. FIRM A (JK MORGAN) vs. FIRM B (COLDMAN SNACKS) — BLENDER MATERIALS & LIGHTING SPEC

| Parameter | Firm A: **JK Morgan** (Legacy Corporate) | Firm B: **Coldman Snacks** (Modern Quant Floor) |
| :--- | :--- | :--- |
| **60/30/10 Color Palette (Hex & Linear RGB)** | **60% Dominant:** Institutional Taupe Drywall `#9E9382` `(0.34, 0.29, 0.22)` & Dark Charcoal-Blue Carpet `#262932` `(0.02, 0.022, 0.032)`<br>**30% Secondary:** Honey Wood Laminate `#8C5A32` `(0.26, 0.10, 0.032)`, Sage Office Wall `#55685E` `(0.09, 0.14, 0.11)`, Cubicle Gray Fabric `#76797E` `(0.18, 0.19, 0.21)`, Drop-Ceiling Grid `#36393F` `(0.037, 0.041, 0.050)`<br>**10% Accent:** Retro Beige Plastic `#C2B89E` `(0.54, 0.48, 0.34)`, Corporate Cobalt Blue `#263B8C` `(0.020, 0.044, 0.26)`, CRT Cyan/Green Glow `#4FD1A5` `(0.08, 0.64, 0.38)`, Red Binder/Sign `#B82929` `(0.48, 0.022, 0.022)` | **60% Dominant:** Matte White Desk/Column/Ceiling `#F0F2F5` `(0.87, 0.89, 0.91)` & Speckled Charcoal Quant Carpet `#2E3239` `(0.028, 0.032, 0.041)`<br>**30% Secondary:** Pale Bleached Oak Wood `#D2B892` `(0.64, 0.48, 0.28)`, Brushed Silver Aluminum `#BCC2CA` `(0.50, 0.54, 0.59)`, Black Steel Mullions `#1E2126` `(0.013, 0.015, 0.019)`<br>**10% Accent:** Draped Hoodie Yellow `#E6C229` `(0.79, 0.54, 0.022)`, Trader Red `#C83232` `(0.58, 0.032, 0.032)`, Cobalt Blue `#2A60C8` `(0.024, 0.12, 0.58)`, Lime Acoustic Glass-Room Wall `#7CA832` `(0.20, 0.39, 0.032)`, Terminal Chart Blue/Green `#38B6FF` / `#2CE67A` |
| **Core Principled BSDF Recipes** | • **Taupe Drywall (`MAT_JMK_WallTaupe`):** Base `#9E9382`, Rough `0.85`, Metal `0.0`, IOR `1.45`, Spec `0.35`<br>• **Sage Boss Wall (`MAT_JMK_WallSage`):** Base `#55685E`, Rough `0.82`, Metal `0.0`, IOR `1.45`, Spec `0.35`<br>• **Dark Carpet (`MAT_JMK_Carpet`):** Base `#262932`, Rough `0.95`, Metal `0.0`, IOR `1.45`, Spec `0.15`<br>• **Honey Laminate (`MAT_JMK_WoodHoney`):** Base `#8C5A32`, Rough `0.42`, Metal `0.0`, IOR `1.50`, Spec `0.50`<br>• **Beige CRT Plastic (`MAT_JMK_PlasticBeige`):** Base `#C2B89E`, Rough `0.55`, Metal `0.0`, IOR `1.48`, Spec `0.45`<br>• **Dark Trim (`MAT_JMK_TrimDark`):** Base `#24262B`, Rough `0.50`, Metal `0.15`, IOR `1.50`, Spec `0.50` | • **Matte White Laminate (`MAT_CSN_DeskWhite`):** Base `#F0F2F5`, Rough `0.35`, Metal `0.0`, IOR `1.48`, Spec `0.45`<br>• **Pale Oak Paneling (`MAT_CSN_PaleOak`):** Base `#D2B892`, Rough `0.58`, Metal `0.0`, IOR `1.50`, Spec `0.40`<br>• **Quant Carpet (`MAT_CSN_Carpet`):** Base `#2E3239`, Rough `0.92`, Metal `0.0`, IOR `1.45`, Spec `0.18`<br>• **Brushed Aluminum (`MAT_CSN_Aluminum`):** Base `#BCC2CA`, Rough `0.28`, Metal `0.88`, IOR `1.50`, Spec `0.60`<br>• **Architectural Glass (`MAT_CSN_Glass`):** Base `#DDF0F8`, Rough `0.06`, Metal `0.0`, IOR `1.52`, Transmission `0.85`, Alpha `0.24`<br>• **Black Steel Frame (`MAT_CSN_BlackSteel`):** Base `#1E2126`, Rough `0.38`, Metal `0.75`, IOR `1.50`, Spec `0.50` |
| **Procedural Noise / Bump** | • **Carpet:** `Noise Texture` (`Scale=45.0, Detail=4.0, Roughness=0.6`) → `Bump` (`Strength=0.06, Distance=0.01`)<br>• **Wood Laminate:** `Wave Texture` (`Scale=4.0, Distortion=3.5, Detail=2.0`) → subtle color mix (`Fac=0.12`) + `Bump` (`Strength=0.03`) | • **Pale Oak:** `Wave Texture` (`Scale=6.0, Distortion=2.2, Detail=2.0`) → subtle warm/pale band mix (`Fac=0.10`) + `Bump` (`Strength=0.025`)<br>• **Brushed Aluminum:** `Noise Texture` (`Scale=80.0` stretched `X=1, Y=12, Z=1`) → `Bump` (`Strength=0.02`) |
| **Key Light (Blender Light Type, Kelvin, Watts)** | Recessed overhead `AREA` lights (`Rectangle 1.2m × 1.2m`) in 2×2 drop-ceiling grid, `4100K` (`#FFF1DC`), `35W–45W` per panel, `spread = 115°` — moody pools of light with shadowed corners | High-key overhead linear `AREA` lights (`Rectangle 4.0m × 0.4m`) + bright skylight `SUN` (`5600K`, `#F7FAFF`, `Energy=3.2`, angle `2.5°`) — airy, even, shadow-softened atrium |
| **Fill, Bounce & World Shader** | Enclosed warm-muted shadows; `World` background `#22252E`, `Strength = 0.28`; Unity URP localized cool-neutral point/spot fills (`#EEDFC8`, low intensity `9–12`) | Crisp cool-white ceiling fill (`#F2F6FF`, intensity `18–22`) + subtle warm bounce from pale oak mezzanine (`#F5E8D4`); `World` background `#DDE6F2`, `Strength = 0.75` |
| **Emissive Shaders (`Emission Strength`)** | • **Fluorescent Ceiling Panels:** `#FFF5E0`, `Strength = 2.4`<br>• **CRT Blue/Gray UI Screens:** `#62A4FF` / `#C8D0C8`, `Strength = 1.6`<br>• **Amber/Green Server & Printer LEDs:** `Strength = 2.2` | • **Linear LED Ceiling Coffers:** `#F8FBFF`, `Strength = 3.0`<br>• **Multi-Monitor Quant Charts:** Dark-mode `#141C28` with bright `#38B6FF` / `#2CE67A` / `#FF4A5A` bars, `Strength = 1.9`<br>• **Mezzanine Accent Glow:** `Strength = 1.4` |
| **Color Management / Post (EEVEE / URP)** | **Blender:** `AgX`, Look `AgX - Medium High Contrast`, Exposure `-0.15`, AO Distance `0.8m` / Factor `0.45`, Bloom Threshold `1.15`<br>**Unity URP:** ACES Tonemapping, slight warm-dim vignette (`0.22`), Bloom `0.28` | **Blender:** `AgX`, Look `AgX - Base Contrast`, Exposure `+0.20`, AO Distance `0.5m` / Factor `0.25`, Bloom Threshold `1.25`<br>**Unity URP:** ACES Tonemapping, crisp airy exposure, subtle Bloom `0.22` |

---

## 3. MODULAR BLENDER ASSET MANIFEST

### 3.1 Shared Base Assets (Neutral Zone & Maintenance Corridor — Prefix `SHD_`)
Export path: `unity/Assets/Models/Shared/`
1. `SHD_ReceptionDesk.fbx` — Curved/beveled wood & stone reception desk (`3.4m × 1.0m × 1.08m`, Cube + Bevel)
2. `SHD_CafeCounter.fbx` — Skyline Café espresso bar counter with pastry glass case & espresso machine (`6.2m × 1.15m × 1.55m`, Cubes + Cylinders)
3. `SHD_CafeTableSet.fbx` — Round/square café pedestal table + 2 stylized café chairs (`2.1m × 1.15m × 0.80m`, Cylinders + Cubes)
4. `SHD_ElevatorFrame.fbx` — Brushed metal elevator portal + double sliding doors + amber floor indicator (`2.2m × 0.25m × 3.0m`, Cubes)
5. `SHD_LobbyBench.fbx` — Minimalist oak-and-steel waiting bench (`1.8m × 0.65m × 0.48m`, Cubes)
6. `SHD_DoorStandard.fbx` — Stylized framed interior door leaf with lever handle (`2.14m × 0.12m × 2.66m`, Cube + Cylinder)
7. `SHD_MaintPipeCluster.fbx` — Industrial overhead twin-pipe bracket module (`4.0m × 0.45m × 0.45m`, 10-side Cylinders + Cubes)
8. `SHD_TrashBin.fbx` — Tapered low-poly office wastebasket (`0.32m × 0.32m × 0.38m`, 8-side Cone/Cylinder + Solidify)
9. `SHD_CoffeeMug.fbx` — Chunky ceramic office mug with handle (`0.11m × 0.09m × 0.11m`, 10-side Cylinder + Torus/Cube handle)
10. `SHD_PickupBriefcase.fbx` — Stylized world pickup item mesh (`0.42m × 0.14m × 0.32m`, Beveled Cube + Handle)

### 3.2 Firm A Exclusive Kit — **JK Morgan** (Legacy Corporate — Prefix `JMK_`)
Export path: `unity/Assets/Models/JKMorgan/`
1. `JMK_CubicleDesk.fbx` — Honey-wood laminate desk (`1.60m × 0.85m × 0.76m`, Cubes + drawer pedestal)
2. `JMK_CubicleDivider.fbx` — Gray fabric partition wall (`1.80m × 0.08m × 1.45m`) with cobalt top accent bar & white diegetic nameplate plaque (`"JK MORGAN"` / analyst plaque)
3. `JMK_CRTWorkstation.fbx` — Chunky retro beige CRT monitor (`0.44m × 0.42m × 0.40m`) sitting on horizontal desktop tower (`0.46m × 0.42m × 0.14m`) + beige keyboard (`0.44m × 0.16m × 0.035m`) + ball mouse (`0.08m × 0.11m × 0.04m`)
4. `JMK_SwivelChair.fbx` — Classic 90s cobalt-blue fabric swivel chair on 5-star black caster base (`0.58m × 0.58m × 0.96m`, Cylinders + Beveled Cubes)
5. `JMK_ExecDesk.fbx` — Heavy dark-mahogany/honey executive boss desk (`2.40m × 1.20m × 0.78m`) with modesty panel, blotter pad, landline phone & dual-CRT terminal
6. `JMK_LeatherCouch.fbx` — Beige tufted 2-seat manager's office sofa (`1.85m × 0.85m × 0.82m`, Beveled Cubes)
7. `JMK_WoodBookshelf.fbx` — Tall 5-shelf honey-wood bookcase (`1.50m × 0.40m × 2.05m`) stocked with red/blue/yellow ring binders & paper stacks
8. `JMK_DropCeilingTile.fbx` — Modular `2.0m × 2.0m × 0.12m` dark-grid drop ceiling panel with recessed glowing 2×2 fluorescent diffuser
9. `JMK_LegacyPrinter.fbx` — Chunky beige-and-charcoal floor photocopier/printer (`1.05m × 0.85m × 1.12m`) with paper tray & green status LED
10. `JMK_FilingCabinet.fbx` — 4-drawer dark-gray steel vertical filing cabinet (`0.55m × 0.65m × 1.38m`) with brass label slots
11. `JMK_ServerRack.fbx` — Vintage enclosed black/beige server cabinet (`0.90m × 0.90m × 2.25m`) with tape-drive bays & blinking green/amber LED strips
12. `JMK_BreakroomSet.fbx` — Retro laminate counter + drip coffee pot + beige boxy microwave + chrome 2-slot toaster + 5-gallon blue-jug watercooler
13. `JMK_BreakerPanel.fbx` — Industrial wall-mounted steel electrical cabinet (`0.95m × 0.24m × 1.30m`) with red pull-lever & amber warning beacon
14. `JMK_Whiteboard.fbx` — Wall-mounted aluminum-framed dry-erase board (`2.60m × 0.08m × 1.35m`) with marker tray & diegetic corporate chart texture
15. `JMK_PottedPlant.fbx` — Chunky gray square planter (`0.42m × 0.42m × 0.55m`) with stylized low-poly tropical office palm leaves (`1.75m` total height)
16. `JMK_CharacterSuited.fbx` — Blocky *Dale & Dawson* corporate employee (`1.80m H`): white dress shirt + colored tie / navy suit jacket + slacks + rounded-block head with combed hair cap

### 3.3 Firm B Exclusive Kit — **Coldman Snacks** (Modern Quant Trading Floor — Prefix `CSN_`)
Export path: `unity/Assets/Models/ColdmanSnacks/`
1. `CSN_QuantDeskBank.fbx` — Sleek matte-white modern trading bench (`1.80m × 0.90m × 0.75m`) with under-desk cable tray & white mobile pedestal drawers
2. `CSN_QuadMonitorRig.fbx` — Signature Jane-Street-style brushed-silver articulated pole & 4-arm mount holding 4 slim-bezel black LCDs (`1.45m × 0.45m × 0.85m`) at slight ergonomic angles with glowing quant terminal charts + low-profile mechanical keyboard & mouse
3. `CSN_ErgonomicChair.fbx` — Low-poly black mesh Aeron-style ergonomic chair (`0.62m × 0.60m × 1.02m`) with curved lumbar frame, armrests & 5-star caster base
4. `CSN_MezzanineFacade.fbx` — Signature cantilevered **pale bleached oak** overhanging mezzanine beam (`4.0m × 0.55m × 1.45m`) with inset black-mullioned 4×3 industrial glass conference windows
5. `CSN_GlassPartition.fbx` — Floor-to-ceiling black-steel-mullioned architectural glass wall panel (`2.0m × 0.12m × 3.80m`) with subtle frosted privacy band
6. `CSN_WhiteColumn.fbx` — Tall crisp matte-white square structural atrium column (`0.65m × 0.65m × 3.80m`) with subtle recessed dark-steel base reveal
7. `CSN_LinearCeilingCoffer.fbx` — White ribbed acoustic ceiling beam & recessed cool-white linear LED strip module (`2.0m × 2.0m × 0.20m`)
8. `CSN_ModernExecDesk.fbx` — White-and-pale-oak executive quant boss desk (`2.40m × 1.15m × 0.76m`) with ultrawide curved-angle dual monitor bar & glass accent
9. `CSN_ModernServerRack.fbx` — High-density perforated matte-black quant colocation rack (`0.90m × 0.95m × 2.30m`) with cyan/green fiber LED columns
10. `CSN_ModernPrinter.fbx` — Sleek white-and-charcoal multifunction enterprise copier (`1.05m × 0.80m × 1.15m`) with angled touchscreen & cyan LED
11. `CSN_EspressoBreakBar.fbx` — Pale-oak & white-quartz kitchenette counter + brushed-steel espresso bar + modern black microwave + stainless toaster + sleek filtered water dispenser
12. `CSN_ModernBreakerPanel.fbx` — Clean brushed-steel smart power distribution cabinet (`0.95m × 0.22m × 1.30m`) with digital load readout & red emergency cutoff
13. `CSN_QuantClutterPack.fbx` — Modular cluster of lived-in quant desk props: draped bright yellow/red hoodie over chair back, stainless insulated water bottle, tangled black cable curve bundle, desk fidget/plushie, sticky notes
14. `CSN_TradingPennant.fbx` — Tall floor-mounted pole with bright yellow triangular/rectangular quant desk pennant flag (`0.35m × 0.10m × 2.15m`)
15. `CSN_LimeAccentWall.fbx` — Sound-baffle vertical slat accent panel in signature lime-green (`2.0m × 0.12m × 2.60m`) for conference/glass zones
16. `CSN_SaboteurLocker.fbx` — Sleek matte-white & black-steel smart gear locker (`1.10m × 0.70m × 2.10m`) with glowing blue keypad
17. `CSN_CharacterQuant.fbx` — Blocky *Dale & Dawson* style casual quant employee (`1.80m H`): relaxed hoodie (with hood collar) or casual t-shirt + jeans/chinos + sneakers + rounded-block head with messy hair cap (matching exact Global Style DNA proportions)

---

## 4. SPATIAL LAYOUT & CLUTTER RULES (FOR SCENE ASSEMBLY AGENT)

### 4.1 Grid & Modularity
* **World Footprint (`AcrossTheHall.unity`):** `54m × 24m` (`X: -27..+27`, `Z: -10..+14`, `CeilingHeight: 3.8m`).
  * **JK Morgan (Firm A — West Wing):** `X: -27..-7`, `Z: -10..+10` (6 rooms: Trading Floor, Boss's Glass Office, Printer & Records Corner, Breakroom, Server & Mail Room, Breaker Closet).
  * **Shared Neutral Zone:** `X: -7..+7`, `Z: -10..+10` (Elevators, Reception Desk, Skyline Café).
  * **Coldman Snacks (Firm B — East Wing):** `X: +7..+27`, `Z: -10..+10` (6 rooms mirrored for fair competitive balance, visually transformed into a bright open-plan quant trading floor with pale-oak mezzanine fascia & black-mullioned glass).
  * **Maintenance Corridor:** `X: -27..+27`, `Z: +10..+14`.
* **Snapping Grid:** `0.5m` horizontal snap for architectural modules; `0.005m` minimum offset on overlapping trims/plaques to prevent Z-fighting.

### 4.2 Firm A (**JK Morgan**) Layout & Dressing Rules
* **Mood:** Enclosed, compartmentalized 90s corporate bureaucracy.
* **Ceiling:** Continuous `2.0m × 2.0m` dark drop-ceiling grid with alternating glowing warm-fluorescent diffuser tiles.
* **Trading Floor:** 4 honey-wood analyst desks framed by gray fabric cubicle dividers with cobalt top bars and diegetic nameplate plaques; chunky beige CRT workstations, swivel blue chairs, honey-wood bookshelves stocked with binders along perimeter walls, potted office palms, dry-erase whiteboard.
* **Boss's Office:** Sage-green interior walls, heavy wood executive desk, beige leather couch, framed corporate art, blinds on glass wall.
* **Clutter Density:** Neat, stagnant, geometric alignment (`0°` or `90°` angles; aligned keyboards, stacked binders, single ceramic mug per desk).

### 4.3 Firm B (**Coldman Snacks**) Layout & Dressing Rules
* **Mood:** High-key, energetic, bright modern quant trading floor.
* **Ceiling & Upper Architecture:** Crisp matte-white acoustic ceiling coffers with bright cool-white linear LEDs, white square structural columns along the trading floor perimeter, and a signature cantilevered **pale bleached oak mezzanine facade with black-mullioned windows** running along the upper wall (`Y = 2.45m..3.80m`) overlooking the trading floor.
* **Trading Floor:** Sleek matte-white bench desk banks topped with silver articulated 4-monitor rigs (screens angled organically `±8°–15°`), black ergonomic mesh chairs, yellow trading pennant flags, and lime-green acoustic slats visible inside the Boss's black-mullioned glass office.
* **Clutter Density:** Lived-in quant energy — draped yellow/red hoodies on chair backs, stainless water bottles, coffee mugs, desk cables, and slight natural chair rotations (`±10°–25°`) while keeping all player walkways (`≥ 1.6m` clear) and spawn points 100% unobstructed.
