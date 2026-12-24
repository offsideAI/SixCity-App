# M0 Toolchain: plan

**Goal:** one pinned Unity project that builds, tests and captures from the command line, with geometry arriving from headless Blender at the right scale and orientation.

1. Unity project with the pins from `docs/plan.md`, three quality tiers (High, Standard, Vision) and the `SixCity.*` assemblies.
2. `pipeline/blender/axis_test.py` exports an object with known corners. An edit-mode test checks its size and axes in Unity.
3. `QA_Toolchain`: a lit scene with the test object, sun, sky and post-processing.
4. `make test`, `make capture` and `make build-*`.

**Gate:** the scene runs on iPhone, iPad and Apple TV, and a windowed Vision Pro build is tried on Unity Personal.

**Blocked for now:** the Unity iOS, tvOS and visionOS modules and Apple signing are not installed; OffsideAI is doing both by hand. Until then a macOS player stands in. It proves the project builds and runs, not that it runs on any Apple mobile device.
