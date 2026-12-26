# SixCity roadmap

Updated 26 December 2026. Each epic is one milestone in [docs/plan.md](docs/plan.md) and [PRD.md](PRD.md), with the same ID, name and order. An epic holds stories, and a story holds tasks.

**The game has run on an iPhone 16 Pro Max, and in the Apple TV simulator. Nothing has run on a real iPad, Apple TV or Vision Pro.** ✅ means built and checked on the Mac or in the data. It never stands for a device test. No milestone has passed its full gate.

## Status key

| Emoji | Meaning |
| --- | --- |
| ✅ | Completed |
| 🔨 | In progress: partly built |
| 🧪 | Built, but still needs a real test |
| 🚧 | Not yet started |
| ⛔ | Waiting on OffsideAI |
| ❌ | Checked and missed its target; needs a fix or a decision |
| 🔀 | Done a different way from the plan |
| ⏸️ | On hold until a decision is made |

Stories and epics take their status from their tasks. 🔀 counts as completed. A story or epic shows ⛔ when everything left in it needs OffsideAI or a device test.

## Summary

| Epic | Status | Tasks completed | What is left |
| --- | --- | --- | --- |
| M0 Toolchain | 🔨 | 10 of 14 | First runs on iPad, Apple TV and Vision Pro |
| M1 Photoreal block | 🔨 | 17 of 23 | Light seam test, patios and hydro poles, device light comparison, 60 fps on iPad, approval |
| M2 Slice data | 🔨 | 8 of 10 | The height gate was missed; 20-building photo check |
| M3 Slice tiles | 🔨 | 8 of 11 | Roof detail, side-by-side check |
| M4 Drive | 🔨 | 7 of 12 | Touch by hand, frame rate on iPhone and iPad |
| M5 Game | 🔨 | 20 of 28 | Night and screen turning on the iPhone, sound, iCloud sync, TestFlight |
| M6 Full map | 🔨 | 4 of 17 | Landmark detail, district downloads, device budgets |
| M7 Apple TV and Vision Pro | 🔨 | 4 of 15 | Real remote, Vision Pro window, Unity Pro decision |
| M8 Release | 🔨 | 1 of 8 | Store page, privacy, contrast check, beta |
| M9 San Francisco | 🔨 | 19 of 22 | Reference photos, uploading the new city files, a real iPhone and Apple TV |
| **Total** | | **98 of 160** | |

## What OffsideAI needs to do now

| Action | Unblocks |
| --- | --- |
| Run each new build on the iPhone; pair the iPad, Apple TV and Vision Pro | M0.4, then every device test |
| Add the new San Francisco files to the `city-packs` release: [dlc-content/README.md](dlc-content/README.md) | M9.4.4, then playing it on a device |
| Put `ELEVENLABS_API_KEY=...` in `sixcity-app-src/.env` | M5.6 |
| Decide on the building-height gate (M2.4.2) | M2 gate |

## ⛔ Epic M0: Toolchain

One pinned Unity project that builds, tests and captures from the command line.

### ✅ Story M0.1: Pinned project

- ✅ **M0.1.1** Unity 6000.7.1f1 project with exact package versions
- ✅ **M0.1.2** High, Standard and Vision quality tiers
- ✅ **M0.1.3** One code assembly per game system
- ✅ **M0.1.4** Bundle ID, OS 26 minimum and landscape settings for all platforms

### ✅ Story M0.2: Blender to Unity

- ✅ **M0.2.1** Headless Blender export in metres
- ✅ **M0.2.2** Automated test of size and axes in Unity

### 🧪 Story M0.3: One-command workflow

- ✅ **M0.3.1** Lit toolchain test scene
- ✅ **M0.3.2** `make` commands for data, tiles, import, validate, capture and test
- ✅ **M0.3.3** Mac build, used as a stand-in for devices
- 🧪 **M0.3.4** iOS, tvOS and visionOS build commands (iOS and tvOS build; visionOS never run successfully)

### 🔨 Story M0.4: Apple devices and gate

- ✅ **M0.4.1** Install the Unity iOS, tvOS and visionOS modules
- 🔨 **M0.4.2** Signing, Team ID and device pairing (iPhone done; iPad, Apple TV and Vision Pro still to pair)
- 🔨 **M0.4.3** Gate: run on a real iPhone, iPad and Apple TV (runs on the iPhone 16 Pro Max)
- ⛔ **M0.4.4** Gate: try a windowed Vision Pro build on Unity Personal

## 🔨 Epic M1: Photoreal block

King and Bay at final quality, approved by OffsideAI before it sets the bar for the city.

### ✅ Story M1.1: Reference photos and cameras

- ✅ **M1.1.1** Nine openly licensed summer photos of King and Bay
- ✅ **M1.1.2** Shot list for OffsideAI's own photos
- ✅ **M1.1.3** Five fixed cameras matched to the photos

### ✅ Story M1.2: Streets and materials

- 🔀 **M1.2.1** King and Bay block (built by the pipeline, not placed by hand)
- ✅ **M1.2.2** Scanned brick, stone, asphalt, paving and grass
- ✅ **M1.2.3** Curbs, lane paint, crossings and streetcar tracks
- 🔀 **M1.2.4** Cracks, patches, manholes and stains (drawn by the road shader, not decals)

### ✅ Story M1.3: Facades and glass

- 🔀 **M1.3.1** Building styles with window depth (one shader, not about 40 modelled modules)
- ✅ **M1.3.2** Rooms visible behind windows
- ✅ **M1.3.3** Blinds, lamps and room depth vary from window to window
- 🔀 **M1.3.4** Glass, car paint and water reflect the real buildings around them (traced through a map in each tile, not probes)

### 🔨 Story M1.4: Trees, props and cars

- ✅ **M1.4.1** Five tree models with wind
- ✅ **M1.4.2** Lamps, signals, wires, benches, bins, planters, hydrants and bike rings
- ✅ **M1.4.3** Parked cars: sedan, hatchback, SUV, minivan and pickup, modelled in Blender, in typical paint colours
- 🚧 **M1.4.4** Patios and hydro poles

### 🔨 Story M1.5: Light and grading

- ✅ **M1.5.1** Late-afternoon sun, sky, haze and soft shadows
- ✅ **M1.5.2** Exposure, colour, bloom and vignette (were silently switched off until 24 December)
- 🧪 **M1.5.3** Mild motion blur, off on Vision Pro (needs a look on a phone)
- 🔨 **M1.5.4** Baked light: our own grid in every tile, not Unity probes; memory and seam test still to do
- 🚧 **M1.5.5** Surface Cache GI, compared with baked probes on iPhone and iPad

### 🔨 Story M1.6: Gate

- ✅ **M1.6.1** Five captures beside their reference photos
- 🚧 **M1.6.2** 60 fps on iPad for 5 minutes, and frame times on iPhone
- 🚧 **M1.6.3** OffsideAI approves the look

## 🔨 Epic M2: Slice data

Clean, joined map data. It already covers the full map, not only the slice.

### ✅ Story M2.1: Downloads

- ✅ **M2.1.1** Map boundary, slice and 17 neighbourhood outlines
- ✅ **M2.1.2** One-time downloads with checksums and licences recorded

### ✅ Story M2.2: Join and clean

- ✅ **M2.2.1** Roads, sidewalks, tracks, parks, water, trees and bike racks
- ✅ **M2.2.2** Building outlines joined to city heights and ground levels (32,565 building parts)
- ✅ **M2.2.3** Generic business names; sensitive places removed (5,286 places)

### ✅ Story M2.3: Styles and tiles

- ✅ **M2.3.1** A style for every building, with hand corrections in one file
- ✅ **M2.3.2** 250 m tile files

### 🔨 Story M2.4: Gate

- ✅ **M2.4.1** Counts reported with no errors
- ❌ **M2.4.2** At least 95% of heights not estimated. Measured: 73.7% in the slice, 91.5% across the map
- 🚧 **M2.4.3** Check 20 random buildings against photos

## 🔨 Epic M3: Slice tiles

Data turned into streamed Unity tiles. All 524 tiles of the full map are built, including the 95 in the slice.

### 🔨 Story M3.1: Tile geometry

- 🔀 **M3.1.1** Roads, ground, buildings and roofs (written from Python, not Blender)
- ✅ **M3.1.2** Sloped, domed and copper roofs
- 🚧 **M3.1.3** Roof detail such as vents and plant rooms
- ✅ **M3.1.4** Ponds with real water and reflections

### ✅ Story M3.2: Unity import

- 🔀 **M3.2.1** Near tiles, far tiles and collision (prefabs, not scenes)
- ✅ **M3.2.2** Props drawn at three levels of detail
- 🔀 **M3.2.3** Light baked per tile (our own light grid, `make bake`)

### 🔨 Story M3.3: Gate

- ✅ **M3.3.1** Triangle budgets, materials and tile edges checked by `make validate`
- ✅ **M3.3.2** Overlap check in `make validate` (finds a surface that is drawn twice)
- 🚧 **M3.3.3** Side-by-side captures against the approved M1 block
- 🔨 **M3.3.4** Size forecast under 4 GB (Mac content is 387 MB; iPhone size unknown)

## 🔨 Epic M4: Drive

The cart, the cameras and a city that loads around the player.

### ✅ Story M4.1: Golf cart

- ✅ **M4.1.1** Cart and rental kiosk modelled in Blender
- ✅ **M4.1.2** Four-wheel suspension, 40 km/h top speed and reset to road
- ✅ **M4.1.3** Chase and driver's-seat cameras

### ✅ Story M4.2: Streaming

- ✅ **M4.2.1** Tiles load and unload around the player
- 🔀 **M4.2.2** Distant city always visible (far tiles stay loaded, no separate skyline mesh)

### 🔨 Story M4.3: Input

- ✅ **M4.3.1** Keyboard controls
- 🧪 **M4.3.2** Game controller (tested with a simulated one)
- 🧪 **M4.3.3** Two on-screen D-pads (right drives, left turns the camera), each with a switch, and a switch to a paired controller (needs a try by hand)
- 🧪 **M4.3.4** Horn button for touch (works in tests; not tried by hand on a phone)

### 🔨 Story M4.4: Gate

- ✅ **M4.4.1** Scripted drive from Union Station to Nathan Phillips Square, with no gaps or falls (Mac)
- 🚧 **M4.4.2** The same drive on iPhone and iPad, with 95% of frames on time
- 🚧 **M4.4.3** 20-minute heat run on iPhone and iPad

## 🔨 Epic M5: Game

The full loop: drive, discover, collect, then fly.

### ✅ Story M5.1: Story beats

- ✅ **M5.1.1** Arrival over the lake and the cart rental
- ✅ **M5.1.2** Painted line for the first drive
- ✅ **M5.1.3** CN Tower flight after the first full page

### ✅ Story M5.2: Places and passport

- ✅ **M5.2.1** Shop signs and name cards
- ✅ **M5.2.2** 17-page passport, 8 stamps a page

### ✅ Story M5.3: Flight

- ✅ **M5.3.1** Fly from the start, with a 600 m ceiling
- ✅ **M5.3.2** 48 rooftop landing pads

### 🔨 Story M5.4: Screens and save

- ✅ **M5.4.1** HUD, mini-map, full map and settings
- 🧪 **M5.4.2** Photo mode; pictures go to the Photos app on iPhone and iPad (not yet tried on a device)
- ✅ **M5.4.3** Map credits and a reduce-motion setting
- 🔀 **M5.4.4** Text table ready for translation (our own table, not Unity Localization)
- ✅ **M5.4.5** Progress saved on the device
- 🚧 **M5.4.6** iCloud save sync

- ✅ **M5.4.7** Upright landing screen to pick an adventure, and the way back to it
- ✅ **M5.4.8** Fly / Land button in the bottom right corner, with a switch in Settings
- 🧪 **M5.4.9** The screen turns between upright and sideways (needs a phone)

### ✅ Story M5.5: Street life

- ✅ **M5.5.1** King Street streetcar that stops for the cart
- ✅ **M5.5.2** Walking people who step out of the way and stay on the sidewalks

### 🔨 Story M5.6: Sound

- ✅ **M5.6.1** Sound playback code and 20 sound prompts
- ⛔ **M5.6.2** ElevenLabs key in `.env`
- 🚧 **M5.6.3** Generate, check and add the sounds

### 🔨 Story M5.7: Gate

- ✅ **M5.7.1** Scripted run: fly, fill a page, play the tower scene, land on a pad and keep the save (Mac)
- 🚧 **M5.7.2** App Store Connect record and TestFlight upload (OffsideAI)
- 🚧 **M5.7.3** OffsideAI plays it on TestFlight

### 🔨 Story M5.8: Night mode

- ✅ **M5.8.1** Lit rooms, shops, tower crowns and landmarks
- ✅ **M5.8.2** Every street lamp in the city lights the ground and walls near it
- ✅ **M5.8.3** Moon, stars, and moonlight and skyline on the lake
- 🧪 **M5.8.4** Frame rate and heat at night on the iPhone

## 🔨 Epic M6: Full map

The whole city from the lake to Eglinton, small enough to ship.

### 🔨 Story M6.1: All tiles

- ✅ **M6.1.1** All 524 tiles, with terrain
- ✅ **M6.1.2** Lake and skyline
- 🚧 **M6.1.3** Shoreline foam

### 🔨 Story M6.2: Landmarks

- ✅ **M6.2.1** CN Tower, stadium and City Hall
- 🔨 **M6.2.2** Union Station (columns modelled, walls plain)
- 🔨 **M6.2.3** Old City Hall (clock tower modelled, walls plain)
- 🔨 **M6.2.4** Gooderham Building and Legislature (shape and roofs, little detail)
- 🚧 **M6.2.5** St. Lawrence Market detail
- 🚧 **M6.2.6** Distillery District lanes

### 🚧 Story M6.3: Downloads

- 🚧 **M6.3.1** Split the map into a first install and about 12 district packs
- 🚧 **M6.3.2** Apple-hosted background downloads
- 🚧 **M6.3.3** "Downloading" note on the map

### 🔨 Story M6.4: Gate

- ✅ **M6.4.1** Scripted flight from the lake to Eglinton with no falls (Unity Editor on the Mac)
- 🚧 **M6.4.2** The same flight on both device tiers, inside budget
- 🚧 **M6.4.3** First install under 2 GB, whole city under 4 GB
- 🚧 **M6.4.4** Download test on a clean device
- 🚧 **M6.4.5** 20-minute heat run

## 🔨 Epic M7: Apple TV and Vision Pro

The same game with a remote, then in a floating window.

### 🔨 Story M7.1: Apple TV

- 🧪 **M7.1.1** Siri Remote controls and menus (tested with a simulated remote)
- 🚧 **M7.1.2** 30 fps at the TV tier on Apple TV
- 🚧 **M7.1.3** Gate: full playthrough with a real Siri Remote alone
- ✅ **M7.1.4** Screens for the sofa: larger text, TV margins, button prompts for remote or controller
- ✅ **M7.1.5** Save without a folder
- ✅ **M7.1.6** App icon and top shelf picture
- ✅ **M7.1.7** Builds for the device and the simulator; every screen checked in the simulator

### 🔨 Story M7.2: Vision Pro window

- 🧪 **M7.2.1** Vision quality tier (never run)
- 🚧 **M7.2.2** Pinch-and-drag controls checked on the device
- 🧪 **M7.2.3** Turn off photo mode, bloom, vignette and motion blur on Vision Pro
- 🚧 **M7.2.4** Gate: full playthrough in the window

### ⏸️ Story M7.3: Vision Pro immersive

- ⏸️ **M7.3.1** Decide whether to buy Unity Pro
- ⏸️ **M7.3.2** Immersive cockpit with comfort settings
- ⏸️ **M7.3.3** Gate: 90 fps for 20 minutes

### 🚧 Story M7.4: Heat

- 🚧 **M7.4.1** 20-minute heat run on Apple TV and Vision Pro

## 🔨 Epic M8: Release

Everything the App Store needs.

### 🔨 Story M8.1: Store and legal

- 🚧 **M8.1.1** Store text, screenshots and app icon
- 🚧 **M8.1.2** Privacy details
- ✅ **M8.1.3** Full credits screen, with the map data date
- 🚧 **M8.1.4** Legal check on OpenStreetMap, the CN Tower and place names (OffsideAI)

### 🔨 Story M8.2: Accessibility and beta

- 🔨 **M8.2.1** Accessibility review: larger text and VoiceOver are in and tested in the Editor; contrast, and both on a real iPhone, still to check
- 🚧 **M8.2.2** One week of beta with no open crash

### 🚧 Story M8.3: Gate

- 🚧 **M8.3.1** Release checklist complete
- 🚧 **M8.3.2** OffsideAI submits the App Store builds

## 🔨 Epic M9: San Francisco

A second city, downloaded from the landing screen. Plan: [docs/plan-M9.md](docs/plan-M9.md).

### ✅ Story M9.1: City data

- ✅ **M9.1.1** Pipeline works for more than one city
- ✅ **M9.1.2** Boundary and one-time downloads
- ✅ **M9.1.3** Ground, buildings with heights, roads and sidewalks
- ✅ **M9.1.4** Places, neighbourhoods, map picture and walking paths
- ✅ **M9.1.5** All tiles built and validated

### 🔨 Story M9.2: Look

- ✅ **M9.2.1** Golden Gate Bridge
- ✅ **M9.2.2** Pyramid tower, Coit Tower, Ferry Building
- ✅ **M9.2.3** Wharf: fishing piers, fishing boats, sea lions on their floats
- ✅ **M9.2.4** Suburbs that fade into fog, and low cloud over the bay
- ✅ **M9.2.6** Bay windows, garage and front doors; shop windows only where there is a shop
- ✅ **M9.2.7** Palms on the Embarcadero, cypresses in the Presidio, flower beds on Lombard Street
- 🔨 **M9.2.5** Day and night captures looked at; reference photos of San Francisco still missing

### ✅ Story M9.3: Game

- ✅ **M9.3.1** Start at Fisherman's Wharf
- ✅ **M9.3.2** Moving cable car
- ✅ **M9.3.3** Golden Gate finale
- ✅ **M9.3.4** A passport for each city
- ✅ **M9.3.5** Driving on steep hills

### ⛔ Story M9.4: Download

- ✅ **M9.4.1** One card per city on the landing screen
- ✅ **M9.4.2** Download with progress, resume, checks and delete
- ✅ **M9.4.3** Packs for iPhone, iPad and Apple TV in dlc-content
- 🔨 **M9.4.4** GitHub Release: published, and the checksums match. The city has changed since, so the new files must be added to it (OffsideAI)
- ⛔ **M9.4.5** Gate: downloaded and played on a real iPhone and Apple TV
