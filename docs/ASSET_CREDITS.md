# Asset Credits — Delivery Life 3D (environment detailing)

All third-party 3D models below are **CC0 (Creative Commons Zero)** —
free for personal, educational and commercial use, attribution not
required. Credit is given here anyway. License text from each pack is
kept beside the models in `Assets/ThirdParty/Kenney/<Pack>/License.txt`.
Downloaded 2026-12-12 from kenney.nl via each pack's official
download flow. Only the listed subset is in the project (53 FBX,
~3.1 MB total including colormaps); the rest of each pack was not copied.

## Kenney — City Kit (Suburban) 2.0
- Author: Kenney (www.kenney.nl)
- URL: https://kenney.nl/assets/city-kit-suburban
- License: CC0 — http://creativecommons.org/publicdomain/zero/1.0/
- Used: building-type-a/b/d/f/h/k/t, fence, fence-low, planter,
  tree-large, tree-small, path-stones-messy, Textures/colormap.png
- In game as: KenneyHouseA/B/D/F/H/K/T, KenneyFence, KenneyFenceLow,
  KenneyPlanter, KenneyTreeLarge/Small, StonePath

## Kenney — City Kit (Commercial) 2.1
- Author: Kenney (www.kenney.nl)
- URL: https://kenney.nl/assets/city-kit-commercial
- License: CC0 — http://creativecommons.org/publicdomain/zero/1.0/
- Used: building-a/c/e/f/i/l/m, building-skyscraper-b/d,
  low-detail-building-a/c/f/h/wide-a, detail-parasol-a,
  Textures/colormap.png
- In game as: KenneyShopA/C/E, KenneyBlockF/I/L/M, KenneyTowerB/D,
  SkylineA/C/F/H/Wide, Parasol

## Kenney — City Kit (Roads) 2.2
- Author: Kenney (www.kenney.nl)
- URL: https://kenney.nl/assets/city-kit-roads
- License: CC0 — http://creativecommons.org/publicdomain/zero/1.0/
- Used: construction-cone, construction-barrier, construction-fence,
  construction-light, dumpster, road-sign-street, road-sign-stop,
  electricity-pole, Textures/colormap.png
- In game as: TrafficCone, RoadBarrier, ConstructionFence, WorkLight,
  Dumpster, StreetSign, StopSign, PowerPole

## Kenney — Car Kit 3.1
- Author: Kenney (www.kenney.nl)
- URL: https://kenney.nl/assets/car-kit
- License: CC0 — http://creativecommons.org/publicdomain/zero/1.0/
- Used: sedan, suv, taxi, van, delivery, cone, Textures/colormap.png
- In game as: ParkedSedan/Suv/Taxi/Van/Delivery, ConeFlat
  (parked dressing only; traffic still uses authored NPC cars)

## Kenney — Nature Kit 2.1
- Author: Kenney (www.kenney.nl)
- URL: https://kenney.nl/assets/nature-kit
- License: CC0 — http://creativecommons.org/publicdomain/zero/1.0/
- Used: tree_oak, tree_pineTallA, tree_palm, tree_cone,
  plant_bushLarge, rock_largeA, flower_redA, flower_yellowA,
  grass_large, mushroom_redGroup, stump_round
  (no colormap; builder maps its named materials to shared palette)
- In game as: NatureOak/Pine/Palm/ConeTree/Bush/Rock, FlowerRed,
  FlowerYellow, GrassTuft, Mushrooms, TreeStump

## Attempted but not used
- Quaternius Downtown City MegaKit (https://quaternius.com/packs/downtowncitymegakit.html):
  page confirms CC0; download is via itch.io. Not pursued — Kenney
  packs already covered buildings/props/cars/nature in one style.
- Poly Pizza (https://poly.pizza/search/city) and OpenGameArt
  (https://opengameart.org): reachable, but licensing is per-asset and
  mixed; nothing was downloaded, to keep every shipped model clearly CC0.

## Authored content
Everything else (bus stops, billboards, market stalls, bike racks,
hedges, bollards, vending machine, phone booth, street clock, picnic
tables, gazebo, playground, clouds, birds, facade/road/sidewalk
detail, skyline placement, particles) is original MeshFactory geometry
authored in `Assets/Editor/SceneBuilder.Environment.cs`.

Attribution line for an in-game credits screen (optional under CC0):
"Environment models: Kenney (kenney.nl), CC0."

---

# Asset register — Reconstruction Phase 2 staging (2026-12-13)

Downloaded and staged under `Assets/ThirdParty/` for evaluation.
**Not yet integrated into any scene/prefab. Modifications: none** for every
entry below (files copied byte-for-byte from the official downloads;
NunitoSans filename URL-decoded only). License file kept beside each pack.
Full attempts log (incl. failures): docs/AUDIT_BASELINE.md §10.

## Google Fonts — Poppins
- Author: The Poppins Project Authors (Indian Type Foundry)
- Source: https://github.com/google/fonts/tree/main/ofl/poppins
- License: SIL Open Font License 1.1 (`OFL.txt` beside fonts; attribution
  not required, font may not be sold by itself)
- Files: `Assets/ThirdParty/GoogleFonts/Poppins/Poppins-Regular.ttf`,
  `Poppins-SemiBold.ttf`, `Poppins-Bold.ttf`, `Poppins-ExtraBold.ttf`

## Google Fonts — Nunito Sans (variable)
- Author: The Nunito Sans Project Authors
- Source: https://github.com/google/fonts/tree/main/ofl/nunitosans
- License: SIL Open Font License 1.1 (`OFL.txt` beside font)
- Files: `Assets/ThirdParty/GoogleFonts/NunitoSans/NunitoSans[YTLC,opsz,wdth,wght].ttf`

## Kenney — Mini Characters 2.0
- Author: Kenney (www.kenney.nl)
- Source: https://kenney.nl/assets/mini-characters (official download flow)
- License: CC0 1.0 — http://creativecommons.org/publicdomain/zero/1.0/
  (`License.txt` in folder; attribution not required)
- Files: `Assets/ThirdParty/Kenney/MiniCharacters/character-male-a.fbx`,
  `character-male-c.fbx`, `character-female-a.fbx`, `character-worker.fbx`,
  `Textures/colormap.png` (subset of pack; rest not copied)

## Kenney — Food Kit
- Author: Kenney (www.kenney.nl)
- Source: https://kenney.nl/assets/food-kit (official download flow)
- License: CC0 1.0 (`License.txt` in folder)
- Files: `Assets/ThirdParty/Kenney/FoodKit/` pizza.fbx, pizza-box.fbx,
  burger.fbx, burger-cheese.fbx, hot-dog.fbx, fries.fbx, soda.fbx,
  cup-coffee.fbx, bag.fbx, `Textures/colormap.png` (subset)

## Kenney — Furniture Kit 2.0
- Author: Kenney (www.kenney.nl)
- Source: https://kenney.nl/assets/furniture-kit (official download flow)
- License: CC0 1.0 (`License.txt` in folder; pack has no colormap texture)
- Files: `Assets/ThirdParty/Kenney/FurnitureKit/` chair.fbx,
  chairRounded.fbx, table.fbx, tableRound.fbx, kitchenBar.fbx,
  pottedPlant.fbx (subset)

## KayKit — City Builder Bits 1.0
- Author: Kay Lousberg (www.kaylousberg.com)
- Source: https://github.com/KayKit-Game-Assets/KayKit-City-Builder-Bits-1.0
  (also https://kaylousberg.itch.io/city-builder-bits)
- License: CC0 1.0 (`LICENSE.txt` in folder; attribution not required)
- Files: `Assets/ThirdParty/KayKit/CityBuilderBits/` building_A/B/C_withoutBase
  (.obj+.mtl), trafficlight_A, streetlight, bench, bush, dumpster,
  firehydrant (.obj+.mtl each), citybits_texture.png (subset, OBJ format)

## Quaternius — Ultimate Animated Character Pack
- Author: Quaternius (quaternius.com)
- Source: https://quaternius.com/packs/ultimatedanimatedcharacter.html
  (download via the public Google Drive folder linked from that page)
- License: CC0 1.0 (`License.txt` in folder; attribution not required)
- Files: `Assets/ThirdParty/Quaternius/UltimateAnimatedCharacter/`
  Casual_Male.fbx, Casual_Female.fbx, Worker_Male.fbx (subset of 52)

## Checked but nothing downloaded (2026-12-13)
- Poly Pizza bicycles: CC-BY 3.0, GLB-only — not downloaded.
- Poly Haven / ambientCG (CC0): PBR style mismatch — not downloaded.
- OpenGameArt: mixed per-asset licenses — not downloaded.
- Freesound: API 401, needs account/token — unavailable.
- Sonniss: 403 to curl, multi-GB bundle — not pursued.
- Mixamo / Unity Asset Store: require accounts — unavailable.
- Kenney Character Assets (itch.io): paid bundle — not purchased.

---

# Integration status — Reconstruction v1.1 (2026-12-13)

Integrated into the vertical slice (builder-authored, see
docs/RECONSTRUCTION_V1_1.md):
- **Poppins** Regular/SemiBold/Bold/ExtraBold — all UI text (OFL).
- **Kenney Mini Characters** male-a / female-a / male-c / worker —
  pedestrian variants, idle+walk clips only (other 30 clips stripped
  at import), scaled to 1.68 m, shared colormap material (CC0).
- **Kenney Food Kit** pizza, pizza-box, burger, burger-cheese, fries,
  soda, cup-coffee, hot-dog, bag — restaurant table/counter/staging
  props (CC0).
- **Kenney Furniture Kit** chair, tableRound, kitchenBar, pottedPlant
  — restaurant counter/stools/seating (CC0; materials remapped to
  shared palette: wood/woodDark/metal/plant).
- **KayKit City Builder Bits** bench, bush, firehydrant, streetlight,
  dumpster — restaurant street props with citybits_texture (CC0).
  KayKit buildings evaluated, not integrated (authored/Kenney
  buildings already LOD'd; style match was weaker).
- **Quaternius** characters evaluated, NOT integrated: 3.4 m import
  height, 6 materials, 6.5k tris, realistic proportions clash with
  Kenney city style. Files remain staged, unused, not in build.
- **Nunito Sans** staged, not used (Poppins chosen per GDD).
Modifications: uniform scale normalization by measured bounds,
material remapping to shared materials, clip stripping (Mini).
