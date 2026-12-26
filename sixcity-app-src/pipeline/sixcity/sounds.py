"""Makes the game's sounds with the ElevenLabs API, once each, at build time. The game itself never calls it.

Usage: python -m pipeline.sixcity.sounds            list what is missing; sends nothing
       python -m pipeline.sixcity.sounds make       make the missing ones
       python -m pipeline.sixcity.sounds make horn  remake named ones
The key is read from ELEVENLABS_API_KEY in sixcity-app-src/.env and is never printed.
"""
import json, pathlib, subprocess, sys, urllib.error, urllib.request

ROOT = pathlib.Path(__file__).parents[2]
OUT = ROOT / "unity/Assets/SixCity/Resources/Audio"
URL = "https://api.elevenlabs.io/v1/sound-generation?output_format=opus_48000_128"
# name: (seconds, loops, prompt). No music in v1.
SOUNDS = {
    "motor": (8, True, "Small electric golf cart motor humming steadily at medium speed, close, clean, no music, no voices"),
    "rotor": (8, True, "Four small electric drone rotors spinning steadily, soft airy whirr, close, no wind gusts, no music"),
    "tyres": (8, True, "Small rubber tyres rolling steadily on dry city asphalt, close, no engine, no music"),
    "city": (24, True, "Calm downtown city street on a summer afternoon, distant traffic, soft footsteps, faint indistinct crowd murmur, no horns, no sirens, no music"),
    "wind": (12, True, "Steady gentle wind high above a city, open air, smooth, no gusts, no music"),
    "lake": (12, True, "Small lake waves lapping against a stone harbour wall, a few distant gulls, no voices, no music"),
    "tram": (10, True, "Modern electric streetcar rolling on steel rails, low hum and soft wheel rumble, steady, no bell, no voices"),
    "horn": (2, True, "Friendly small golf cart horn held steadily, single mid pitch tone"),
    "tap": (0.5, False, "Single soft wooden interface tap, short, dry"),
    "ui_open": (0.5, False, "Soft paper page turning open, short, light"),
    "ui_close": (0.5, False, "Soft paper booklet closing, short, light"),
    "shutter": (0.6, False, "Single camera shutter click, crisp, short"),
    "stamp": (0.9, False, "Rubber stamp pressed firmly onto a paper passport page, single thud"),
    "rent": (1.4, False, "Key turning and a small electric cart switching on with a soft rising chirp"),
    "arrive": (1.6, False, "Two warm soft bell notes, gentle arrival chime"),
    "rotor_start": (2.5, False, "Small electric drone rotors unfolding and spinning up from silence"),
    "land": (1.2, False, "Small light vehicle settling on its tyres on concrete, soft suspension thump, rotors slowing"),
    "reset": (0.9, False, "Quick soft whoosh, short, neutral"),
    "tram_bell": (1.6, False, "Classic streetcar gong rung twice, metallic, outdoors"),
    "tower_theme": (12, False, "Slow airy swell of wind rising around a very tall tower, opening into wide calm air, no melody, no instruments"),
}


def key():
    env = ROOT / ".env"
    for line in env.read_text().splitlines() if env.exists() else []:
        k, _, v = line.partition("=")
        if k.strip() == "ELEVENLABS_API_KEY" and v.strip():
            return v.strip().strip("\"'")
    sys.exit("SOUNDS_NO_KEY add ELEVENLABS_API_KEY=... to sixcity-app-src/.env")


def body(name):
    seconds, loop, text = SOUNDS[name]
    return dict(text=text, duration_seconds=seconds, loop=loop, prompt_influence=0.5, model_id="eleven_text_to_sound_v2")


def make(name, secret):
    req = urllib.request.Request(URL, json.dumps(body(name)).encode(), {"xi-api-key": secret, "Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=120) as r:
            data = r.read()
    except urllib.error.HTTPError as e:
        sys.exit(f"SOUNDS_FAILED {name}: HTTP {e.code}")  # the reply is not printed, in case it repeats the key
    save(name, data)


def save(name, data):
    """Opus has no padding, so loops stay seamless as WAV. Unity compresses it again per platform."""
    OUT.mkdir(parents=True, exist_ok=True)
    level = ["-af", "loudnorm=I=-20:TP=-2"] if SOUNDS[name][0] >= 3 else []
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", "pipe:0", *level, "-ac", "1", "-ar", "48000", str(OUT / f"{name}.wav")], input=data, check=True)


def main():
    if len(sys.argv) < 2 or sys.argv[1] != "make":
        missing = [n for n in SOUNDS if not (OUT / f"{n}.wav").exists()]
        print(f"SOUNDS missing {len(missing)} of {len(SOUNDS)}, {sum(SOUNDS[n][0] for n in missing):.0f} seconds to generate: {' '.join(missing)}")
        return
    todo = sys.argv[2:] or [n for n in SOUNDS if not (OUT / f"{n}.wav").exists()]
    if any(n not in SOUNDS for n in todo):
        sys.exit("SOUNDS_FAILED unknown name")
    secret = key()
    for n in todo:
        make(n, secret)
        print("made", n, flush=True)
    print("SOUNDS_OK", len(todo))


if __name__ == "__main__":
    main()
