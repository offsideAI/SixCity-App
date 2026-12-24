# SixCity: build plan

Phase 2 plan · 24 December 2026 · **Waiting for OffsideAI's approval. Nothing in Phase 3 starts before that.**

This plan covers all nine milestones, M0 to M8. Each milestone also gets its own `docs/plan-M<n>.md` before work starts. Where this plan and `PRD.md` differ, the difference is listed in section 1 or section 11.

Labels used here:

- **Tested**: I ran it on this Mac.
- **Confirmed**: read from the vendor's page, package registry, SDK or licence record.
- **To prove**: an assumption, with the milestone that settles it.

## 1. Summary

**Use Unity 6.7 LTS. The 6.3 fallback is not needed.** Unity 6000.7.1f1 and the visionOS packages 4.0.1 resolve together and compile with no errors (tested).

Five findings change the plan:

| # | Finding | Effect |
| --- | --- | --- |
| 1 | Unity Personal rejects `com.unity.xr.visionos` and PolySpatial. In my test they logged that they are only for Pro, Enterprise and Industry and "will be uninstalled", and asset import kept failing. The same project without them ran cleanly. | These packages stay out of the project until OffsideAI has Pro. The Vision Pro window uses only Unity's visionOS module. |
| 2 | Unity's docs disagree on whether Personal may build windowed visionOS apps. The platform page limits only immersive apps; the package page limits all "visionOS support". | M0 tries a windowed build on Personal. If it is refused, Vision Pro waits for the Pro decision. iPhone, iPad and Apple TV are not affected. |
| 3 | Apple's managed asset packs need OS 26 (confirmed in the Xcode 27 SDK). The PRD first asked for iOS 18, tvOS 18.4 and visionOS 2.4. | Decided: the minimum is OS 26 everywhere. |
| 4 | The city's street-tree inventory has no stated licence. | Use the city's tree points from aerial survey instead, which are under the Open Government Licence. |
| 5 | Baked light probes cannot stream from disk when they ship through Addressables. | Probe memory must be budgeted and tested early, in M1. |

**Map size.** The full rectangle is about 26.5 km² and touches about 476 tiles. The extended slice is about 3.8 km² and 80 tiles, up from 16. Both are estimates from approximate street corners; M2 replaces them with measured values.

## 2. Pinned versions

| Tool | Version | Status |
| --- | --- | --- |
| Unity | 6000.7.1f1 | Tested |
| URP and Shader Graph | 17.7.0 | Tested |
| Addressables / Scriptable Build Pipeline | 4.2.0 / 4.0.3 | Tested |
| Input System | 6.7.0 | Tested |
| Cinemachine | 6.7.0 | Tested |
| Localization | 2.0.0 | Tested |
| Splines | 2.9.2 | Tested |
| AI Navigation | 2.0.17 | Tested |
| Test Framework / Performance Testing | 1.9.0 / 6.7.0 | Tested |
| Memory Profiler | 1.2.1 | Tested |
| Unity Pipeline (Editor control) | 1.2.0 | Tested |
| `com.unity.xr.visionos` | 4.0.1 | Resolves and compiles; blocked by the Personal licence |
| `com.unity.polyspatial`, `.visionos`, `.xr` | 4.0.1 | Same. Not needed for Metal rendering, so they stay out even with Pro |
| Xcode | 27.0 (27A266a) | Installed |
| Blender | 5.3.1 | Installed; headless FBX exporter present |
| Python | 3.12.x | Not installed yet |
| Python packages | osmium 4.4.0, geopandas 1.2.1, shapely 2.2.0, pyogrio 0.13.0, pyproj 3.8.0, numpy 2.5.5, rasterio 1.5.2 | On PyPI; locked with hashes in M0 |

"Tested" means the package resolved and compiled in a throwaway Editor project. **No player build has been made for any Apple platform**, because the iOS, tvOS and visionOS modules are not installed yet.

The 6000.7.1f1 Editor itself lists visionOS packages 3.4.1, while the registry and Unity's docs give 4.0.1 for 6000.7. We pin 4.0.1 by hand if Pro is bought.

**If 6.7 fails in M0 or M1**, the fallback is 6000.3.31f1 with visionOS packages 3.4.2. It costs us Surface Cache GI, so lighting would be baked probes only.

## 3. Repo layout

`PRD.md`, `CLAUDE.md`, `PROMPTS.md` and `docs/` stay at the repo root. Everything else is in `sixcity-app-src/`.

```text
docs/                       plan.md, plan-M<n>.md, reports/M<n>.md
sixcity-app-src/
  Makefile                  data | tiles | import | bake | validate | capture | test | build-*
  .env                      ElevenLabs key; git-ignored; never printed or committed
  data/
    boundary.geojson        map polygon
    slice.geojson           M2-M5 slice polygon
    neighbourhoods.geojson  passport pages
    overrides.json          hand corrections
    sources.json            URL, date, size, SHA-256 and licence of each download
    raw/                    git-ignored
    build/                  intermediate GeoPackages; git-ignored
    tiles/                  {x}_{y}.json
  pipeline/                 Python package, Blender scripts, tests, lock file
  art/
    reference/              photos, each with source and licence
    kit/  hero/  props/  trees/  people/     Blender build scripts
    source/                 third-party source files (Git LFS)
    audio/                  prompts.json and generated sounds (Git LFS)
    LICENSES.md
  unity/                    Unity project
  qa/                       cameras.json, approved captures, device reports
```

Git LFS holds textures, meshes, audio and photos. The repo is private, and Fab's licence summary allows sharing assets with collaborators through a private repo. It must not become public without removing those files from its history.

## 4. Data sources

Every download happens once, into `data/raw`, with its checksum written to `sources.json`.

| Data | File | Size | Licence |
| --- | --- | --- | --- |
| OpenStreetMap | Geofabrik [`ontario-261223.osm.pbf`](https://download.geofabrik.de/north-america/canada/ontario-261223.osm.pbf) | 1.02 GB | ODbL 1.0 |
| Building heights | [3D Massing](https://open.toronto.ca/dataset/3d-massing/), `3dmassingshapefile_2026_wgs84.zip`, 9 Dec 2026 | 166 MB | OGL – Toronto |
| Building outlines (cross-check) | [Building Outlines](https://open.toronto.ca/dataset/topographic-mapping-building-outlines/), `building-outlines-4326.gpkg`, 23 Nov 2026 | 200 MB | OGL – Toronto |
| Road edges | [Edge of Road](https://open.toronto.ca/dataset/topographic-mapping-edge-of-road/), 4326 gpkg, 23 Nov 2026 | 110 MB | OGL – Toronto |
| Sidewalks | [Physical Area of Sidewalks](https://open.toronto.ca/dataset/topographic-mapping-physical-area-of-sidewalks/), `sidewalks-4326.gpkg`, 23 Nov 2026 | 84 MB | OGL – Toronto |
| Ground height | [Triangular Irregular Network](https://open.toronto.ca/dataset/triangular-irregular-network-tin/), from 2023 LiDAR | 188 MB | OGL – Toronto |
| Trees | [Physical Location of Trees](https://open.toronto.ca/dataset/topographic-mapping-physical-location-of-trees/), `tree_wgs84.zip`, 7 Aug 2026 | 61 MB | OGL – Toronto |
| Bike racks | [Street Furniture: Bicycle Parking](https://open.toronto.ca/dataset/street-furniture-bicycle-parking/), 4326 gpkg | 4 MB | OGL – Toronto |
| Streetcar route and stops | [TTC Routes and Schedules](https://open.toronto.ca/dataset/ttc-routes-and-schedules/), GTFS, 11 Dec 2026 | 52 MB | OGL – Toronto |

Notes:

- **Trees.** The aerial points give positions, not species. Species are assigned by a seeded rule per neighbourhood. The city says this extraction is still in development, so M2 checks it against photos. If the city confirms a licence for its street-tree inventory, we can use real species.
- **Commercial use.** OGL – Toronto allows it, with the line "Contains information licensed under the Open Government Licence – Toronto."
- **OpenStreetMap.** ODbL allows commercial use with credit. Whether a game world counts as a "produced work" or a "derivative database" is not settled, so combined map data stays in `data/tiles`, apart from art and code, ready to publish if the legal check requires it.
- **Names.** Stage 2 replaces business names with generic ones. Real business names never leave `data/raw`.

## 5. Art and sound sources

The asset budget is US$0. Every item gets a line in `art/LICENSES.md` before it is used.

| Need | Source | Cost |
| --- | --- | --- |
| Brick, concrete, asphalt, paving | Poly Haven (CC0; 877 textures today, including 112 tagged brick and 157 concrete) | Free |
| Limestone, facade detail, decals | Megascans on Fab, Fab Standard License. Poly Haven has almost no limestone. | Free now, no end date announced; claim early |
| Trees | **Modelled by us** in Blender, five species: Norway maple, honey locust, linden, London plane, elm | Free |
| Leaf and bark scans | Poly Haven and Megascans surfaces | Free |
| Facade kit, signals, poles, bins, patios, cars, streetcar | Modelled by us in Blender | Free |
| Golf cart and landmarks | Modelled by us in Blender, from our own reference | Free |
| People | MakeHuman/MPFB bodies and clothes (exports are CC0; each clothing item is checked) | Free |
| Walk and idle animation | Made by us, or Quaternius Universal Animation Library (CC0; free portion to be checked for walk and idle) | Free |
| Sky | Unity physically based sky, or a Poly Haven HDRI (CC0) | Free |
| Reference photos | Wikimedia Commons and other openly licensed summer photos, plus OffsideAI's new photos | Free |
| Sound | ElevenLabs sound effects API, generated at build time | **Starter plan, US$6 a month** |

- **Megascans trees are out.** The hornbeam and alder packs are free but offered only in Unreal Engine format. This makes trees one of the largest modelling jobs in M1.
- **ElevenLabs.** The free plan does not include a commercial licence; Starter is the cheapest that does. Its terms allow output inside games but not sold as separate sound files. Generated files are committed, so the game never calls the API. I will ask for the key in `.env` in M5.
- **MPFB with Blender 5.3** is to be proved in M5. The standalone MakeHuman app is the fallback.

## 6. Pipeline

Each stage reads files and writes files, so any stage can run alone. Unchanged inputs are skipped by hash.

| # | Stage | Tool | Input | Output |
| --- | --- | --- | --- | --- |
| 1 | Fetch | Python | `sources.json` | `data/raw/*`, checksums |
| 2 | Clip and clean | osmium, GeoPandas | raw files, `boundary.geojson` | `build/city.gpkg` in EPSG:32617: roads, tracks, footprints, parks, water, trees, places with generic names |
| 3 | Heights | GeoPandas | `city.gpkg`, 3D Massing, TIN | heights with a source flag: city, OSM or estimated |
| 4 | Style | Python | buildings, `overrides.json` | one of six styles and a fixed random seed per building |
| 5 | Tile | Python | `city.gpkg` | `data/tiles/{x}_{y}.json`, with a versioned schema |
| 6 | Kits | headless Blender | `art/**.py` | FBX, three levels of detail each |
| 7 | Tile geometry | headless Blender | tile JSON | `{x}_{y}.fbx` (roads, curbs, ground, roofs, shoreline) and `{x}_{y}.place.json` |
| 8 | Import | Unity `TileBuilder`, batch mode | FBX, placement JSON | near scene, merged far mesh, colliders, probes |
| 9 | Bake and pack | Unity batch mode | scenes | light data, Addressables, size report |
| 10 | Validate | Python and Unity | all outputs | `validate.json`, contact sheet; fails on any error |

Rules that keep it reliable:

- **Axes.** Data and Blender are Z-up in metres. Only the FBX exporter converts to Unity's Y-up. A test object with known corners checks this on every run.
- **Edges.** Roads and ground are cut on exact tile lines, and shared edge points are rounded to 1 mm. The validator compares both sides of each edge.
- **Rebuilds.** The same input gives the same output. Random choices use a seed from the building ID.
- **Speed.** Stages 6 and 7 run several Blender processes at once. Unity stages use a single process, since only one may open the project.

## 7. Unity project

### Assemblies in `Assets/SixCity/`

| Assembly | Job | Depends on |
| --- | --- | --- |
| `SixCity.Core` | Events, settings, quality tiers, save interface | none |
| `SixCity.World` | Tile streaming, far tiles, skyline | Core |
| `SixCity.Vehicle` | Cart, flight, reset to road | Core |
| `SixCity.Places` | Signs, name cards, stamps, passport | Core, World |
| `SixCity.Street` | Walkers and the King streetcar | Core, World |
| `SixCity.Story` | Arrival, rental, painted line, CN Tower scene | Core, Vehicle, Places |
| `SixCity.Audio` | Cart, rotor, ambience, interface sounds | Core |
| `SixCity.UI` | HUD, map, passport, photo mode | Core, Vehicle, Places |
| `SixCity.Platform` | Input maps, camera rigs, iCloud save, asset packs | Core |
| `SixCity.Editor` | `TileBuilder`, builds, captures, budget checks | all |
| `SixCity.Tests.EditMode`, `SixCity.Tests.PlayMode` | Tests | all |

Platform differences are data: a quality tier, an input map and a camera rig chosen at start-up. Only `SixCity.Platform` holds native code.

### Scenes

| Scene | Content |
| --- | --- |
| `Boot` | Picks the tier and rig, checks content, loads `City` |
| `City` | Always loaded: sun, sky, lake, skyline, player, HUD |
| `Tile_{x}_{y}` | Generated full-detail tile |
| `KingBay` | Hand-placed M1 block. It is the quality reference, and replaces its generated tile. |
| `QA_Toolchain` | M0 lit test scene |

### Rendering

| | High | Standard | Vision Pro window |
| --- | --- | --- | --- |
| Path | Forward+ or deferred; M1 picks | Forward+ | Forward+ |
| Upscaling | MetalFX temporal, 67% | MetalFX temporal, 60% | STP or MSAA |
| Bounce light | M1 winner | Baked probes | Baked probes |
| Walkers near the player | 24 | 10 | 12 |

URP 17.7 lists MetalFX temporal for iOS and tvOS but not visionOS (confirmed in the package source), so Apple TV can use it too.

## 8. Streaming

- **Grid.** 250 m tiles, named by column and row from Union Station.
- **Three rings.** Full-detail tiles around the player (5 × 5 on High, 3 × 3 on Standard), merged far tiles beyond them, and one skyline mesh that never unloads.
- **Order.** Tiles load by distance and direction of travel. In flight, the ring shifts forward and high altitude uses far tiles only.
- **Smooth loading.** Scenes load asynchronously, one activation per frame at most, under a 2 ms per-frame budget. A tile unloads one ring farther out than it loads, so driving along an edge does not reload it.
- **If a tile is late.** Its far version stays visible, with a simple ground collider that is always loaded, so the cart cannot fall through.
- **Precision.** The farthest point is about 8 km from the origin, where positions are still accurate to about a millimetre. No floating origin is needed.

**Baked probes.** URP can stream probes from disk only when they are outside Addressables; the package source says to turn that off for bundled content. So probe data loads into memory with each district. M1 bakes the block and two test tiles and measures memory and seams. If it does not fit, the fallback is coarser probe spacing, then Unity's older light probe groups for each tile.

**Install and download**

| Part | Budget |
| --- | --- |
| App code and engine | 0.2 GB |
| Shared kit, textures, landmarks, skyline, sound | 1.2 GB |
| Downtown tiles, about 80 at 6 MB | 0.5 GB |
| **First install** | **1.9 GB; the limit is 2 GB** |
| Remaining tiles, about 396 at 5 MB | 2.0 GB |
| **Total** | **3.9 GB; the limit is 4 GB** |

This is tight. The first real tile sizes come in M3, and M3 stops if the forecast is over 4 GB.

Remaining tiles ship as about 12 district packs per platform. Three platforms make 36 packs, under Apple's limit of 100 packs and 200 GB per app. Until a district is downloaded, players see its far version and a "downloading" note on the map.

## 9. Milestones and gates

Every gate also needs `make validate` and `make test` to pass, and a report in `docs/reports/`. Anything not measured on a real device is marked **unverified**.

| Milestone | Builds | How the gate is tested |
| --- | --- | --- |
| **M0 Toolchain** | Unity project, version pins, Blender export test, lit test scene, build scripts | Installed and launched on iPhone, iPad and Apple TV; device logs and a screenshot from each. Windowed visionOS build tried on Personal. |
| **M1 Photoreal block** | King and Bay to final quality, first kit modules, trees, props, both lighting options, probe memory test | Five fixed cameras beside the reference photos; 60 fps on iPad over a 5-minute run; frame times on iPhone. **OffsideAI approves.** |
| **M2 Slice data** | Stages 1 to 5 for the extended slice | Validation report with counts and no errors; at least 95% of buildings have a height that is not estimated; 20 random buildings checked against photos. |
| **M3 Slice tiles** | Stages 6 to 10. First 16 tiles around King and Bay, then the other 64 or so | Every tile in budget; no edge gaps; side-by-side captures with M1; size forecast under 4 GB. |
| **M4 Drive** | Cart, streaming, cameras, touch and controller input | Scripted drive from Union Station to Nathan Phillips Square on iPhone and iPad: 95% of frames on time, no gaps, no falls. |
| **M5 Game** | Signs, cards, passport, map, story, flight, save, sound, walkers, streetcar | Scripted run: fly at once, stamp a full 8-stamp page, play the CN Tower scene, land on a pad, restart and find the save intact. **OffsideAI plays it on TestFlight.** |
| **M6 Full map** | All tiles, terrain, final landmarks, asset packs | Scripted flight from the lake to Eglinton on both tiers; first install under 2 GB, total under 4 GB; download tested on a clean device. |
| **M7 Apple TV and Vision Pro** | Siri Remote play, then the window. Immersive only if Pro is bought. | Full playthrough with the Siri Remote alone; window playthrough on Vision Pro; immersive must hold 90 fps for 20 minutes. |
| **M8 Release** | Store text, privacy details, credits, accessibility, beta | Checklist complete and a week of beta with no open crash. **OffsideAI submits.** |

**Three kinds of test**

1. **Code tests:** Edit-mode and play-mode tests, and Python tests for each stage.
2. **Look tests:** `make capture` renders the fixed cameras in `qa/cameras.json`. I compare each image with its photo and report what still looks fake.
3. **Device tests:** A development build runs a scripted route and writes frame times, memory and heat state to a file that I copy back. The 20-minute heat run happens in M4, M6 and M7.

**What needs you**

| When | What |
| --- | --- |
| Before M0 | Install checklist, signing in Xcode, Team ID, device pairing |
| M1 | Photos from my shot list; approval of the look |
| M5 | ElevenLabs key; App Store Connect record and TestFlight upload |
| Before M7 | Decision on Unity Pro |
| Before M8 | Legal check on OpenStreetMap, the CN Tower and place names |

## 10. Risks

| Risk | Likelihood | Response |
| --- | --- | --- |
| With no art budget, trees, cars and people fall short of photoreal | High | M1 includes trees and cars, so this shows early. Walkers stay at mid-distance. If M1 fails twice, I stop and give you the cost of buying those assets. |
| 476 tiles do not fit in 4 GB | Medium | Forecast in M3 on real tiles. First cuts: outer-tile texture size, then probe spacing. |
| Baked probe memory is too high or shows seams | Medium | Tested in M1, with two fallbacks |
| Surface Cache GI is too slow on phones; on Metal it runs without hardware ray tracing | Medium | Baked probes are the default; M1 measures both |
| Personal refuses windowed visionOS builds | Medium | Known in M0; no other platform is affected |
| Unity 6.7 LTS is about two weeks old | Medium | Exact pin; no upgrades inside a milestone; 6.3 fallback until the end of M1 |
| Generated streets look repetitive | Medium | Six styles, about 40 modules, seeded variation, hand corrections |
| Tree positions are poor | Medium | Check in M2; fall back to OpenStreetMap trees and regular spacing along sidewalks |
| Winter photos mislead the summer look | Low | New photos are used for shape and materials only |
| Real landmarks raise legal questions | Low | Sponsored names already removed; legal check before M8 |

## 11. Decisions needed with this approval

1. **Minimum systems: raise to iOS, iPadOS, tvOS and visionOS 26?** I recommend yes. Apple's managed asset packs start at OS 26. Staying on 18 means unmanaged background downloads, with more code to write and test.
2. **Passport pages for the wider map.** The full rectangle adds areas the PRD's 13 pages do not cover. I suggest four more: **Cabbagetown, Regent Park, Rosedale and Moore Park**.
3. **Sound cost.** The US$0 budget covers assets. Is the ElevenLabs Starter plan, at US$6 a month while we generate sounds, acceptable?

If you approve without comment, I will use my recommendation for 1 and 2, and will not need 3 until M5.

## 12. Sources

- Unity: [visionOS platform page](https://docs.unity.com/en-us/engine/6000.7/manual/platform-specific/vision-os), [visionOS XR package](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-safe/com-unity-xr-visionos), [Surface Cache GI preview](https://discussions.unity.com/t/surface-cache-gi-preview/1720494), package registry at `packages.unity.com`
- Apple: [asset pack limits](https://developer.apple.com/help/app-store-connect/reference/app-uploads/apple-hosted-asset-pack-size-limits), Background Assets headers in the Xcode 27.0 SDK
- Data: [Geofabrik Ontario](https://download.geofabrik.de/north-america/canada/ontario.html), [Toronto Open Data](https://open.toronto.ca/), [OGL – Toronto](https://www.toronto.ca/city-government/data-research-maps/open-data/open-data-licence/), [OSMF licence FAQ](https://osmfoundation.org/wiki/Licence_and_Legal_FAQ)
- Assets: [Fab EULA](https://www.fab.com/eula) (I read its summary, not the full legal text), [hornbeam pack](https://www.fab.com/listings/c6f917b6-ffcb-4b86-9d9f-5274ba7f6a8e), [Poly Haven](https://polyhaven.com/), [MakeHuman licence](https://static.makehumancommunity.org/about/license.html), [Quaternius animations](https://quaternius.com/packs/universalanimationlibrary.html), [ElevenLabs pricing](https://elevenlabs.io/pricing), [ElevenLabs terms](https://elevenlabs.io/sound-effects-terms)
