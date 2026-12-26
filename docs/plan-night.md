# Plan: landing screen and night mode

Added to M5 on 2026-12-24 at OffsideAI's request.

| Part | How it works | Where |
| --- | --- | --- |
| Landing screen | Lives in the first scene, held upright on phones and tablets. Two cards with pictures taken from the game (`make adventures`). Works by touch, remote, controller and keyboard. | `Runtime/UI/Landing.cs`, `UI/Landing.uss` |
| Turning the screen | `Loader` holds portrait, then landscape, then lets the player choose either landscape side | `Runtime/Platform/Loader.cs` |
| Back to the landing screen | “Home” in the game bar, “Change adventure” in Settings. Saves first, then starts clean. The passport is shared by day and night. | `Game.Home`, `Game.Restart` |
| Night | One shader switch, `_SixNight`. Day renders as before when it is 0. | `Runtime/World/TimeOfDay.cs` |
| Street lamps | `pipeline/sixcity/lights.py` lists every lamp. The game turns that into a map of the two nearest lamps for each 4 m square, so a surface costs the same however many lamps the city has. | `SixLampLight` in `SixCityCommon.hlsl` |
| Lamp heads, signals, beacons | One mesh for the whole city | `Shaders/Glow.shader` |
| Lake | Moon path with glints, and skyline reflections drawn out by the waves | `Shaders/Water.shader` |

Limits: lamp light does not cast shadows, parked cars are dark, and lamps have no light beams in the air.
