# M9 San Francisco: plan

**Goal:** a second city, downloaded from the landing screen: the downtown core and waterfront of San Francisco with a corridor to the Golden Gate Bridge, fading into fog on every side.

## Decided by OffsideAI, 25 December 2026

| Topic | Decision |
| --- | --- |
| Area | 26.1 km²: downtown, the waterfront, Mission Bay and the north Mission, plus a strip through the Marina and Crissy Field to the Golden Gate Bridge |
| Beyond the edge | Suburbs that fade into fog |
| Landing screen | One card per city with Day and Night buttons. San Francisco shows Download, then progress, then Day and Night. |
| Start | Fisherman's Wharf |
| Story | The same cart, passport and stamps; one moving cable car; the first full page triggers a flight out of the fog above the Golden Gate Bridge |
| Hosting | GitHub Releases of the public repo now, Cloudflare R2 later. Finished files wait in `dlc-content/sanfrancisco`. |
| Rules | Rule 2 (origin) is now per city; rule 15 allows a plain file host. A backend comes in v2. |

## Data, all downloaded once

| Need | Source | Licence |
| --- | --- | --- |
| Streets, buildings, places, water | OpenStreetMap, Geofabrik Northern California extract | ODbL |
| Building heights | City building footprints with measured heights | PDDL |
| Terrain | City elevation contours | PDDL |
| Road edges | City curbs and islands | PDDL |
| Trees, bicycle racks | City inventories | PDDL |

The city does not publish sidewalk or road polygons like Toronto's, so roads are made from the curb lines and sidewalks from the strip beside them.

## Steps and checks

1. **Pipeline per city.** `SIXCITY_CITY=sanfrancisco` picks the origin, layers and folders. Check: Toronto's output is byte for byte the same.
2. **City data.** Ground, buildings, roads, sidewalks, places, neighbourhoods. Check: report of counts and height sources; map picture looked at.
3. **Tiles.** Steep streets, stepped foundations. Check: `make validate`, slopes driven by a test.
4. **Landmarks in Blender.** Golden Gate Bridge, the pyramid tower, Coit Tower, Ferry Building clock tower, the wharf piers. Generic signs, no brands.
5. **Fog.** Clear in the core, thick at the edges, low cloud over the bay with the bridge towers rising out of it.
6. **Unity.** One City scene per city, own tiles and materials shared. Cable car, start at the wharf, finale.
7. **Passports.** One per city; saves from before stay valid.
8. **Download.** Own content catalogue, size and checksum list, resume after a break, delete to free space, clear messages when offline or full. Check: tests against a local stand-in server that breaks off and corrupts files.
9. **Landing screen.** City cards for phone, iPad and television.
10. **Delivery.** Packs for iOS and tvOS in `dlc-content/sanfrancisco`, with steps for the GitHub Release.

**Gate:** download San Francisco on a real iPhone and a real Apple TV, start at the wharf, fill a page and see the finale, at the frame rate of the device's tier.

## Risks

- **Hills.** Cart physics and road meshes were tuned on flat Toronto. San Francisco streets reach about 30% slope.
- **Apple TV storage.** tvOS may delete downloaded files when space runs low, so the card must offer the download again.
- **GitHub** is fine for testing, but it is not made for serving an app's customers. Move to R2 before release.
