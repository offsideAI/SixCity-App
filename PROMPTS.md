# SixCity: Claude Code prompts

The handoff is a short setup, one kickoff prompt in three phases (questions, plan, gated build), then a short prompt per milestone. Run them in Claude Code on Opus 5.6 from the repo root, with `PRD.md` and `CLAUDE.md` in place.

**Setup, once**

Inside a Claude Code session, install [Unity’s official plugin](https://docs.unity.com/en-us/ai/unity-plugin/claude-code):

```text
/plugin marketplace add Unity-Technologies/unity-agent-plugin
/plugin install unity@unity-agent-plugin
```

The plugin controls the open Editor through the Unity CLI. Install the CLI, then run these in a terminal from the `sixcity-app-src/unity/` folder once the project exists:

```text
unity pipeline install
unity status
```

**Kickoff**

```text
You are building SixCity, a photoreal driving and flying game set in
downtown Toronto, in Unity 6.7 LTS with URP, for iPhone, iPad, Apple TV
and Apple Vision Pro. PRD.md and CLAUDE.md in this repo are the source of
truth. Read both fully before doing anything.

The game in seven beats:
1. Arrival: afternoon camera move from the lake to Union Station.
2. The rental: one tap rents the golf cart.
3. First drive: a painted line leads up Bay Street to Nathan Phillips
   Square.
4. Pulling up: stopping beside a shop or cafe shows its name card, with a
   generic name.
5. The passport: each neighbourhood is a page that 8 stamps fill.
6. Lift-off: the first full page triggers a flight scene at the CN Tower.
   Flight itself is available from the start.
7. Free roam: no timer, no fail state, rooftop pads, photo mode.

Work in three phases. Do not start a phase until I approve the one before.

Phase 1: Questions
Check the tools first and report versions and gaps: macOS and Xcode,
Unity 6.7 LTS with the iOS, tvOS and visionOS modules, the Unity licence
tier, the Unity plugin and `unity status`, Blender headless, the Blender
MCP server, Python, and which Apple devices are connected. Then ask me
every question whose answer would change the design. Start with the open
questions in PRD.md. Write nothing else.

Phase 2: Plan
Write docs/plan.md: repo layout, each pipeline stage with its file
formats, the Unity assemblies and scenes, how streaming works, how each
milestone gate will be tested, and the risks you see. Check online and
name the exact Unity patch and visionOS package versions that work
together, the exact OpenStreetMap and City of Toronto downloads with
their licences, and where scanned materials and trees will come from,
with cost. If Unity 6.7 and its visionOS package do not work together,
say so and recommend 6.3 LTS. Wait for approval.

Phase 3: Build
Build milestone by milestone, M0 to M8, in order. For each: write
docs/plan-M<n>.md, build, run the gate, and stop with a short report:
what was built, gate result, captures, device numbers, and anything you
changed from the plan. Do not start the next milestone until I say so.
```

**Each milestone**

```text
Start milestone M<n> from PRD.md. Follow CLAUDE.md. Write
docs/plan-M<n>.md first and show it to me. After I approve, build it, run
its gate, and report with captures and numbers. Mark anything not tested
on a real device as unverified. If the gate fails twice, stop and tell me
why instead of trying a third approach.
```

**M1, the photoreal block**

```text
Start milestone M1. Build the King and Bay intersection, about 150 m
across, to final shipping quality. Hand-place it; do not wait for the
data pipeline. This block sets the quality bar for the whole city.

First collect openly licensed summer photos of the intersection for light
and trees. Then list the exact views you need me to take now for shape and
materials. Put them all in art/reference/king-bay.

Work in this order and finish each step before the next:
1. Greybox at true scale, with the five QA cameras matched to the
   reference photos (position, height, focal length).
2. Sun, sky and exposure, using grey materials only.
3. Road, curbs, sidewalks, lane paint and decals.
4. Facade modules for the four corner buildings, with real depth.
5. Glass: reflection probes, pane tilt and interior mapping.
6. Trees, signals, streetcar wires, props and parked cars.
7. Bounce light: build it once with baked Adaptive Probe Volumes and once
   with Surface Cache GI. Capture and time both on iPhone and iPad.
8. Colour grading and post-processing, last.

After each step, capture all five cameras, compare each with its photo,
and list the three things that look most fake. Fix those before showing
me. Do not hide weak geometry with fog, blur or bloom. Finish with
side-by-side images, frame times from the devices and your lighting
recommendation. Then stop for my approval.
```

**M7, Vision Pro**

```text
Start the Vision Pro part of M7. Ship the windowed version first and get
it through its gate. Only if Unity Pro has been bought, then build the
immersive cockpit in Metal rendering mode, starting from the settings in PRD.md under Vision Pro rendering.

Before adding any art, test an empty scene and then one city tile on a
real Vision Pro. Developers have reported this mode dropping to 45 Hz, so
record frame rate and batch count at each step and stop if it cannot hold
90 fps. Do not tune around it silently. If it fails, recommend shipping
the window only, with the numbers that show why.
```

**Hero asset, live Blender session**

```text
Model the rental golf cart in the connected Blender session, written as
art/hero/golf_cart.py so it rebuilds from an empty scene.

Brief: a believable current two-seat golf cart with a hard roof, moulded
body panels with panel gaps, vinyl seats, a windscreen, working lights, a
front basket and a rental tag on the dash. It should look used: light
scuffs, dust on the lower panels, worn tyres. Wheels, steering wheel and
the folding flight kit (canopy and tail rotor) are separate named objects
with clean pivots. Physically based materials. Levels of detail: 60,000,
20,000 and 5,000 triangles, plus a detailed dashboard for the driver's
view. Original design, no brand marks.

Method: block out the silhouette and send me front, side and
three-quarter renders. Wait for my notes. Then detail, then materials,
rendering after each pass and checking the image yourself first. Finish
by exporting to Unity and capturing it in the M1 block's lighting.
```

Landmark prompts follow the golf-cart pattern: a brief, triangle budgets per level of detail, separate named parts, and renders at the blockout, detail and material stages.
