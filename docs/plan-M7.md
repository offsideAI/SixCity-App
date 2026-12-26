# M7 Apple TV: plan

**Goal:** the same two adventures, comfortable from a sofa, playable with the Siri Remote alone. Vision Pro follows separately.

| Topic | iPhone | Apple TV |
| --- | --- | --- |
| Landing screen | Upright, two cards stacked | Wide, cards side by side, one highlighted |
| Driving | Two D-pads | Remote: slide forward to go, back to brake and reverse, sideways to steer. Click the centre to keep rolling, again to stop. Or a controller. |
| Flying | Fly button | Play/Pause. Slide forward to climb, back to sink. |
| Menus | Buttons at the top | Back opens one menu. Prompts at the bottom right show what each button does now. |
| Back on the landing screen | – | Leaves the app, as Apple asks |
| Text and margins | 1600 x 900 layout | 1360 x 765 layout, so everything is 18% larger, kept inside the TV safe area |
| Photo mode | Saves pictures | Look around only: an Apple TV has nowhere to save a picture |
| Camera | Chase or driver's seat | Chase |
| Save | A file | PlayerPrefs, because tvOS gives Unity no save folder. iCloud later (M5.4.6). |
| Picture | High or Standard tier | TV tier: 30 fps, 1440p output, 67% render scale |

**Steps:** TV tier and flag, save, remote, HUD, landing screen, icon and top shelf, simulator run, device build.

**Gate:** full playthrough with a real Siri Remote alone; 30 fps on the Apple TV 4K (3rd generation).

**Risk:** the simulator shows the screens but not speed, and its remote is a stand-in for the real one.
