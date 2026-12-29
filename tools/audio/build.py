"""Makes every file in game/audio, then checks them. Run it with tools/audio/build."""
import os
import subprocess
import sys
import time
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

for limit in ("OPENBLAS_NUM_THREADS", "VECLIB_MAXIMUM_THREADS", "OMP_NUM_THREADS"):
    os.environ.setdefault(limit, "1")

import numpy as np
import soundfile as sf

import ambience
import check
import effects
import music
import score
from dsp import fade, highpass, limit, rng, to_lufs, to_peak, write_ogg

OUT = Path(__file__).resolve().parents[2] / "game" / "audio"


def make_loop(name):
    """A circular sound may start anywhere. The encoder treats the two ends apart,
    which can leave a faint kink, so keep the start that joins most smoothly."""
    x = to_lufs(ambience.LOOPS[name](), -24, -4.0)
    path, best = OUT / f"{name}.ogg", None
    for turn in range(6):
        write_ogg(str(path), np.roll(x, -turn * x.shape[1] // 6, axis=1), .5)
        worst = max(check.seam(sf.read(str(path))[0].T))
        if best is None or worst < best[0]:
            best = worst, path.read_bytes()
        if worst < .8:
            break
    path.write_bytes(best[1])


def make(name):
    start = time.time()
    if name in ambience.LOOPS:
        make_loop(name)
        return name, time.time() - start
    if name in effects.ONE_SHOTS:
        x = highpass(effects.ONE_SHOTS[name](rng(name)), 28)
        x = limit(to_peak(x, 0), -effects.PRESS.get(name, 0), window=.0015)[0]
        x = to_peak(fade(x, 0, .01), effects.PEAK.get(name, -3.0))
        quality = .6
    else:
        x, quality = music.perform(name, score.PIECES[name]()), .38 if name in score.ROOMS else .6
    write_ogg(str(OUT / f"{name}.ogg"), x, quality)
    return name, time.time() - start


def main():
    names = [*score.PIECES, *ambience.LOOPS, *effects.ONE_SHOTS]     # slowest first
    wanted = sys.argv[1:] or names
    unknown = set(wanted) - set(names)
    if unknown:
        sys.exit(f"No such sound: {', '.join(sorted(unknown))}")
    OUT.mkdir(parents=True, exist_ok=True)
    if not sys.argv[1:]:
        for old in OUT.glob("*.ogg"):
            old.unlink()
    (OUT / ".gdignore").touch()
    with ProcessPoolExecutor() as pool:
        for name, took in pool.map(make, wanted):
            print(f"made {name} ({took:.1f} s)")
    sys.exit(subprocess.run([sys.executable, str(Path(__file__).with_name("check.py"))]).returncode)


if __name__ == "__main__":
    main()
