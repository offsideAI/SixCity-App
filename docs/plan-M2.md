# M2 Data: plan

**Goal:** clean, joined map data for the whole boundary, with the slice validated first.

1. `osm.py` reads the Ontario extract once and keeps features inside the boundary.
2. `city.py` reprojects to local metres and joins the City of Toronto layers: road, intersection and sidewalk polygons, building heights, ground elevation, tree points and bike racks.
3. Heights come from OSM tags on building parts, then city massing, then OSM levels, then an estimate. The source is stored on each building.
4. Styles come from height, use, age and neighbourhood, with `overrides.json` on top.
5. Place names: business names are replaced by generic ones here. Sensitive places are dropped.
6. `tile.py` cuts everything into 250 m tiles. `validate.py` checks the result.

**Gate:** counts with no errors, at least 95% of heights not estimated, 20 sampled buildings checked.
