# M1 Photoreal block: plan

**Goal:** King and Bay looks like a photograph at a glance, and the same methods carry to every tile.

The block is made by the pipeline, not placed by hand, so whatever works here works for all 524 tiles.

1. **References.** Nine openly licensed photos in `sixcity-app-src/art/reference/king-bay`, with sources. Five cameras in `qa/cameras.json` match five of them. `SHOTLIST.md` lists the photos OffsideAI should take.
2. **The right buildings.** Fix heights, styles and colours at the corner against the photos: black steel towers and pavilion, white tower, stone bank, steel-banded tower, red granite tower.
3. **Shade.** Bake sky light and one bounce of sunlight into a small 3D grid per tile, and dim reflections where the sky is hidden.
4. **Windows.** Vary blinds, room depth and lamps, so that neighbouring windows differ.
5. **Road.** Patches, sealed cracks, manholes, tyre wear and stains.
6. **Cars.** Better bodies, lights and glass.
7. **Grading and motion blur**, last.

After each step: capture the cameras, put them beside the photos, and list what looks most fake.

**Reflections.** Instead of a probe on each block, every tile carries a small map: roof height, distance to the nearest building, style and wall angle, 2 m a cell. Shaders trace rays through it, so glass, car paint and water show the actual street. Trees, cars and people are not in the map.

**Change from the plan.** Unity's Adaptive Probe Volumes belong to scenes and cannot stream from Addressables bundles. Our tiles are prefabs in bundles. The light grid is our own data, travels with its tile and has a fixed memory cost.

**Gate:** OffsideAI approves five captures beside their photos; 60 fps on iPad for 5 minutes; frame times on iPhone. The device parts stay **unverified** until the Unity iOS module is installed. So does the comparison with Surface Cache GI, which only means something on a phone.
