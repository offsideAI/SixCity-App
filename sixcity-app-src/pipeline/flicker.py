"""Scores flicker in frames recorded by "SixCity -sixcity-run glide".

Each frame is lined up with the one before, block by block, so plain movement cancels out. What is left is change that
movement does not explain: shimmer and flicker. 0 is perfectly steady; the unit is brightness out of 255.

python -m pipeline.flicker folder [folder to compare] [-map out.png]
"""
import pathlib, sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from PIL import Image
from scipy.ndimage import median_filter, uniform_filter

REACH_X, REACH_Y, BLOCK = 14, 5, 13


def grey(path):
    return np.asarray(Image.open(path).convert("L"), "f4")


def left_over(pair):
    """Per pixel, the smallest block difference between two frames over all small shifts."""
    a, b = grey(pair[0]), grey(pair[1])
    best = np.full(a.shape, 1e9, "f4")
    lo = hi = None
    for half in ((0, 0), (.5, 0), (0, .5), (.5, .5)):  # movement is rarely a whole pixel
        s = b
        if half[0]: s = (s + np.roll(s, -1, 1)) / 2
        if half[1]: s = (s + np.roll(s, -1, 0)) / 2
        for dx in range(-REACH_X, REACH_X + 1):
            for dy in range(-REACH_Y, REACH_Y + 1):
                best = np.minimum(best, uniform_filter(np.abs(a - np.roll(s, (dy, dx), (0, 1))), BLOCK))
    return best


def flashes(path):
    """Faults an average hides: single dark dots on a plain surface, and the longest hair-thin dark line across the view."""
    a = grey(path)
    flat = uniform_filter(np.abs(a - median_filter(a, 5)), 9) < 3
    dots = int(((median_filter(a, 5) - a > 45) & flat)[115:530, 230:-240].sum())
    across = (median_filter(a, (5, 1)) - a > 25)[115:530, 230:-240].sum(1).max()
    up = (median_filter(a, (1, 5)) - a > 25)[115:530, 230:-240].sum(0).max()
    return dots, int(max(across, up))


def score(folder):
    folder = pathlib.Path(folder)
    out = {}
    names = sorted({p.stem.rsplit("-", 1)[0] for p in folder.glob("*-*.png")})
    pairs = {n: sorted(folder.glob(f"{n}-*.png")) for n in names}
    jobs = [(n, (f[i], f[i + 1])) for n, f in pairs.items() for i in range(4, len(f) - 1, 3)]
    with ProcessPoolExecutor(10) as ex:
        for (n, _), m in zip(jobs, ex.map(left_over, [j[1] for j in jobs])):
            out.setdefault(n, []).append(m)
    return {n: np.mean(m, 0) for n, m in out.items()}


def main():
    args = sys.argv[1:]
    save = args[args.index("-map") + 1] if "-map" in args else None
    folders = [a for a in args if a != "-map" and a != save]
    res = [score(f) for f in folders]
    for n in res[0]:
        m = [r[n][115:530, 230:-240] for r in res if n in r]  # clear of the HUD
        print(f"FLICKER_REPORT {n:8}", "  ->  ".join(f"mean {x.mean():.2f} worst-1% {np.percentile(x, 99):.1f} area>6 {100 * (x > 6).mean():.1f}%" for x in m))
    for f in folders:
        files = sorted(pathlib.Path(f).glob("*-*.png"))
        with ProcessPoolExecutor(10) as ex:
            r = list(ex.map(flashes, files))
        print(f"FLASH_REPORT {f}: dots {sum(d for d, _ in r)} in {len(r)} frames, frames with a line across the view {sum(n > 200 for _, n in r)}, longest {max(n for _, n in r)} px")
    if save:
        rows = [np.hstack([np.clip(r[n] * 10, 0, 255) for r in res if n in r]) for n in res[0]]
        Image.fromarray(np.vstack([x[:, :max(y.shape[1] for y in rows)] for x in rows]).astype("u1")).save(save)


if __name__ == "__main__":
    main()
