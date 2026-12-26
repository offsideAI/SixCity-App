# SixCity: project rules

## What this is
A photoreal driving and flying game set in downtown Toronto, for iPhone,
iPad, Apple TV and Apple Vision Pro. Unity 6.7 LTS, URP, C#. A Python and
Blender pipeline turns open map data into streamed Unity scenes.
Read PRD.md before any task.

## Layout
PRD.md, CLAUDE.md, PROMPTS.md and docs/ are at the repo root. Everything
else below is inside sixcity-app-src/. Run make from there.
- data/          boundary, overrides, raw downloads (git-ignored), tiles
- pipeline/      Python and headless Blender scripts
- art/           reference photos, hero build scripts, LICENSES.md
- unity/         the Unity project
  - Assets/SixCity/Runtime/   game code, one assembly per system
  - Assets/SixCity/Editor/    TileBuilder, build and capture tools
  - Assets/SixCity/Tests/     edit-mode and play-mode tests
  - Assets/Generated/         pipeline output (git-ignored)
- qa/            camera list, approved captures, device reports
- docs/          plans and milestone reports
- Makefile       make data | tiles | import | bake | validate |
                 capture | test | build-ios | build-tvos | build-visionos

## Hard rules
1. Generated content is never edited by hand. Change the script or
   data/overrides.json and rebuild.
2. One unit is one metre. Each city has its own origin and UTM zone, set
   once in the pipeline: Toronto is Union Station in EPSG:32617, San
   Francisco is in EPSG:32610.
   Blender is Z-up, Unity is Y-up; convert only in the exporter.
3. Raw downloads are fetched once into data/raw. Never call a map API in
   a loop.
4. Unity, its packages and Blender are pinned to exact versions. Do not
   upgrade inside a milestone.
5. Never edit .unity, .prefab, .asset or .meta files as text. Change them
   through Editor scripts or the Unity CLI. Commit every .meta file.
6. Run jobs longer than 60 seconds in the background and poll them. Only
   one Unity process may open the project at a time.
7. You cannot see the scene. After any visual change, capture it, look at
   the image next to art/reference, say what still looks fake, and only
   then report.
8. Editor frame rate proves nothing. Performance claims need a device
   capture. If no device is connected, say so and leave it unverified.
9. Stay inside the budgets in PRD.md. make validate and make test must
   pass before a milestone is called done.
10. URP only. Every material is physically based. New shaders must
    compile for iOS, tvOS and visionOS.
11. Platform differences live in quality tiers, input maps and camera
    rigs. No #if platform checks in gameplay code.
12. No allocations per frame in Update loops. No Find calls at runtime.
13. The asset budget is US$0. Third-party assets must be free, CC0 or Fab
    Standard, with a line in art/LICENSES.md. Model the rest in Blender.
    No logos, brand marks or real business names; shop signs are generic.
14. The HUD never uses purple, indigo or cyan.
15. No accounts, ads or analytics in v1, and no backend except a plain file
    host for city downloads (GitHub Releases now, Cloudflare R2 later). A
    backend is planned for v2 and will be specified later.
16. Never handle signing certificates, passwords or store submission.
    Stop and ask OffsideAI to do those steps.
17. API keys live only in sixcity-app-src/.env, which is git-ignored. Never
    print, log or commit them. The game itself never calls a paid API.
18. Do not add the visionOS XR or PolySpatial packages while the Unity
    licence is Personal. They are rejected and break asset import.

## Working method
- One milestone at a time, in PRD order. Stop at each gate and report.
- Before coding a milestone, write docs/plan-M<n>.md.
- Commit small. Each message says what changed and how it was verified.
- If a rule here blocks the task, stop and ask. Do not work around it.
