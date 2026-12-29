"""Listens to game/audio by measurement and fails if anything is off.

  python check.py                  check everything
  python check.py --pictures DIR   also draw a spectrogram of every sound
"""
import re
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor, ThreadPoolExecutor
from pathlib import Path

import numpy as np
from scipy import signal

import instruments as band
import music
import score
from dsp import SR, db, lufs, rng, secs
from effects import HORN_D, KNOCK_HZ, KNOCKS, ONE_SHOTS, PEAK

AUDIO = Path(__file__).resolve().parents[2] / "game" / "audio"
AMBIENCE = ("sea_calm", "sea_storm", "wind", "rain", "harbour", "hull_creak", "shoal_surf", "coastal_birds", "bow_wash")
LAYERS = ("music_calm", "music_chase", "music_battle")
MUSIC = (*LAYERS, "music_port", *score.ROOMS)
STINGS = ("sting_victory", "sting_defeat", "sting_divide")
CODA = "coda_epilogue"
BATTLE = ("broadside_1", "broadside_2", "broadside_3", "cannon_far", "hit_hull_1", "hit_hull_2", "hit_hull_3", "hit_sail_1",
          "hit_sail_2", "hit_guns", "hit_crew", "splash_1", "splash_2", "splash_3", "gun_loaded", "sail_set", "sail_reef",
          "wind_shift", "thunder_1", "thunder_2", "grapple", "clash", "cheer", "sink")
MAX_BYTES = 12_000_000

problems = []


def expect(ok, message):
    if not ok:
        problems.append(message)
        print("  FAIL:", message)


def decode(path):
    """Decoded by ffmpeg, not by the library that wrote it."""
    info = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=codec_name,sample_rate,channels", "-of",
                           "csv=p=0", str(path)], capture_output=True, text=True, check=True).stdout.strip().split(",")
    raw = subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-i", str(path), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, "<f4").astype(float).reshape(-1, int(info[2])).T
    return x, info[0], int(info[1])


def ebur128(path):
    out = subprocess.run(["ffmpeg", "-nostdin", "-nostats", "-i", str(path), "-af", "ebur128", "-f", "null", "-"], capture_output=True,
                         text=True).stderr
    return float(re.findall(r"I:\s+(-?[\d.]+) LUFS", out)[-1])


def spectrum(x, size=4096):
    f, p = signal.welch(np.pad(x, (0, max(0, size - len(x)))), SR, nperseg=size)
    return f, p


def centroid(x):
    f, p = spectrum(x)
    return float((f * p).sum() / p.sum())


def frames(x, size=512, hop=256):
    x = np.pad(x, (0, size))
    return np.lib.stride_tricks.sliding_window_view(x, size)[::hop]


def seam(x, bar=None):
    """How unusual the join is beside every other moment of the same loop:
    the jump in level, the jump in slope, and the change of tone across it.
    In music a new bar is a real change, so there the join is held against the
    other barlines."""
    worst_step, worst_bend, worst_tone = 0, 0, 0
    for c in x:
        w = np.concatenate([c[-2:], c[:2]])
        step, bend = np.abs(np.diff(c)), np.abs(np.diff(c, 2))
        worst_step = max(worst_step, abs(w[2] - w[1]) / np.percentile(step, 99.9))
        worst_bend = max(worst_bend, np.abs(np.diff(w, 2)).max() / np.percentile(bend, 99.9))
        size = 1024
        win = np.hanning(size)
        looped = np.concatenate([c, c[:size * 2]])

        def tone(at):
            """dB change per band between the two sides of a moment."""
            def bands(s):
                p = np.abs(np.fft.rfft(s * win)) ** 2
                return 10 * np.log10(np.array([p[a:b].sum() for a, b in ((1, 6), (6, 20), (20, 70), (70, 230))]) + 1e-9)
            return np.abs(bands(looped[at:at + size]) - bands(looped[at - size:at])).mean()

        others = np.arange(bar, len(c), bar) if bar else np.linspace(size, len(c) - size, 400).astype(int)
        worst_tone = max(worst_tone, tone(len(c)) / np.percentile([tone(a) for a in others], 99))
    return worst_step, worst_bend, worst_tone


def onsets(x, lo, hi, gap=.06, drop=12):
    """Moments when the sound in one band jumps up."""
    y = signal.sosfiltfilt(signal.butter(2, [lo, hi], "band", fs=SR, output="sos"), x)
    e = 10 * np.log10((frames(y, 256, 64) ** 2).mean(1) + 1e-10)
    lag = secs(.012) // 64
    up = np.pad(e[lag:] - e[:-lag], (lag, 0))
    top, found = e.max(), []
    for i in np.flatnonzero((up > 6) & (e > top - drop)):
        if not found or i * 64 / SR - found[-1] > gap:
            found.append(i * 64 / SR)
    return found


def measure(name):
    x, codec, rate = decode(AUDIO / f"{name}.ogg")
    mono = x.mean(0)
    peak = np.abs(x).max()
    e = (frames(mono) ** 2).mean(1)
    above = np.flatnonzero(e > e.max() * 1e-4)
    m = dict(name=name, codec=codec, rate=rate, channels=x.shape[0], n=x.shape[1], seconds=x.shape[1] / SR,
             peak=20 * np.log10(peak), lufs=ebur128(AUDIO / f"{name}.ogg"), own_lufs=lufs(x),
             crest=20 * np.log10(peak / np.sqrt((x ** 2).mean())), centroid=centroid(mono),
             lead=above[0] * 256 / SR, dc=float(np.abs(x.mean(1)).max()), edge=float(np.abs(x[:, -8:]).max()),
             loud=float(10 * np.log10(np.sort(e)[-max(1, secs(.3) // 256):].mean())))
    if name in AMBIENCE or name in MUSIC:
        m["seam"] = seam(x, music.EIGHTH[name] * 6 if name in MUSIC else None)
        side = (x[0] - x[1]) / 2
        m["width"] = float(np.sqrt((side ** 2).mean() / (mono ** 2).mean()))
    return m


# --- What the player must be able to tell ---------------------------------

def ring_strength(x, f):
    """How far one pure tone stands out of its neighbourhood, over time, in dB."""
    size, hop = 4096, 512
    s = np.abs(np.fft.rfft(frames(x, size, hop) * np.hanning(size), axis=1)) ** 2
    k = f * size / SR
    here = s[:, int(k - 1.5):int(k + 2.5)].max(1)
    near = np.concatenate([s[:, int(k * .80):int(k * .92)], s[:, int(k * 1.09):int(k * 1.22)]], 1).mean(1)
    return 10 * np.log10((here + 1e-9) / (near + 1e-9))


def signature(x):
    """The strongest 'low bell then high bell, 0.19 s apart' anywhere in x, in dB."""
    x = np.pad(x, 4096)
    a, b = (ring_strength(x, f) for f in KNOCK_HZ)
    level = 10 * np.log10((frames(x, 4096, 512) ** 2).mean(1) + 1e-12)
    gap = round((KNOCKS[1] - KNOCKS[0]) * SR / 512)
    fresh = b[gap:] - b[:-gap]          # the high bell must be new, not a held note
    score = np.minimum(np.minimum(a[:-gap], b[gap:]), fresh)
    return float(np.where(level[gap:] > level.max() - 25, score, -99).max())


def check_guns_ready(sounds):
    print("\nguns_ready")
    x = sounds["guns_ready"][0]
    hits = onsets(x, 1000, 5000)
    print("  knocks at", [round(h, 3) for h in hits], "s")
    expect(len(hits) >= 2 and abs(hits[-1] - hits[-2] - (KNOCKS[1] - KNOCKS[0])) < .02, "guns_ready does not end in a double knock")
    f, p = spectrum(x[:secs(KNOCKS[0] - .03)])
    expect(p[f < 500].sum() / p.sum() > .8, "the run-out before the knocks is not a low rumble")
    own = signature(x)
    others = {n: signature(sounds[n].mean(0)) for n in BATTLE + ("music_battle", "music_chase", "sea_storm", "wind", "rain")}
    nearest = max(others, key=others.get)
    print(f"  two-bell signature {own:.1f} dB; closest other sound is {nearest} at {others[nearest]:.1f} dB")
    expect(own - others[nearest] > 10, f"guns_ready is too like {nearest}")
    # Now bury it: battle music, storm and a broadside going off just before.
    worst = lead = 99
    for i, at in enumerate((4, 17, 29, 41, 52)):
        n = secs(2.2)
        bed = sum(sounds[k][:, secs(at % (sounds[k].shape[1] / SR - 3)):][:, :n].mean(0) * db(g)
                  for k, g in (("music_battle", -3), ("sea_storm", -3), ("wind", -6)))
        shot = sounds[f"broadside_{i % 3 + 1}"][0]
        bed[:len(shot)] += shot[:n]
        without = signature(bed)
        bed[secs(.3):secs(.3) + len(x)] += x
        worst, lead = min(worst, signature(bed)), min(lead, signature(bed) - without)
    print(f"  in the thick of a battle the bells stand {worst:.1f} dB clear, {lead:.1f} dB more than the same moment without them")
    expect(worst > 8 and lead > 6, "guns_ready is lost in a full battle")


def check_seas(sounds, info):
    print("\nsea and shoal")
    calm, surf = info["sea_calm"]["centroid"], info["shoal_surf"]["centroid"]

    def bright(n):
        f, p = spectrum(sounds[n].mean(0))
        return 10 * np.log10(p[f > 1500].sum() / p.sum())
    print(f"  centroid: calm {calm:.0f} Hz, shoal {surf:.0f} Hz; share above 1.5 kHz: calm {bright('sea_calm'):.1f} dB, "
          f"storm {bright('sea_storm'):.1f} dB, shoal {bright('shoal_surf'):.1f} dB")
    expect(surf > 2.5 * calm, "shoal_surf is too like sea_calm")
    expect(bright("shoal_surf") - bright("sea_storm") > 6, "shoal_surf is too like sea_storm")


# --- The music ------------------------------------------------------------

def check_score(name):
    """Read the notes: the tune and every held voice sit on the harmony."""
    p = score.PIECES[name]()
    eighth = music.EIGHTH[name] / SR
    wrong = [n for n in p.notes if n.dur >= .5 and n.at % 3 == 0 and not score.in_chord(n.midi, p.chords[int(n.at // 3)])]
    for n in wrong[:5]:
        expect(False, f"{name} bar {int(n.at // 6) + 1}: {n.voice} plays {n.midi} on the beat over {p.chords[int(n.at // 3)]}")
    # Semitone rubs between sounding notes: allowed in passing, never held.
    held = [n for n in p.notes if n.dur >= .5]
    longest, count = 0, 0
    for i, a in enumerate(held):
        for b in held[i + 1:]:
            if abs(a.midi - b.midi) in (1, 13):
                lap = min(a.at + a.dur, b.at + b.dur) - max(a.at, b.at)
                if lap > .15:
                    count += 1
                    longest = max(longest, lap)
    expect(longest <= 1.1, f"{name} holds a semitone clash for {longest:.1f} eighths")
    outside = sorted({n.midi % 12 for n in p.notes} - {0, 2, 4, 5, 7, 9, 10, 1})
    if name.startswith("music"):
        expect(not outside, f"{name} has notes outside D minor: {outside}")
    voices = sorted({n.voice for n in p.notes} | {h.drum for h in p.hits})
    print(f"  {name}: {p.bars} bars, {p.bars * 6 * eighth:.2f} s, {len(p.notes)} notes, {len(p.hits)} drum hits, "
          f"{count} passing semitones (longest {longest:.1f} eighths); {', '.join(voices)}")
    return p


def check_phrases():
    """The tune should not go round in small circles."""
    for name, tune in (("sea tune", score.TUNE), ("jig", score.JIG)):
        notes, bars = score.melody(tune)
        by_bar = [tuple((a % 6, d, m) for a, d, m in notes if a // 6 == i) for i in range(bars)]
        pitches = [m for *_, m in notes]
        leaps = np.abs(np.diff(pitches))
        print(f"  {name}: {len(set(by_bar))} different bars of {bars}, range {max(pitches) - min(pitches)} semitones, "
              f"{(leaps <= 4).mean():.0%} of moves are steps or thirds, largest leap {leaps.max()}")
        expect(len(set(by_bar)) >= .6 * bars, f"the {name} repeats itself too much")
        expect(leaps.max() <= 12 and (leaps <= 5).mean() > .7, f"the {name} leaps about too much to sing")


def pitch_error(voice, midi):
    """Cents between a played note's lowest overtones and where they belong."""
    x = music.VOICES[voice][0](midi, .9, .7, rng(f"tune {voice}{midi}"))
    x = x[secs(.15):secs(.85)]
    size = 1 << 19
    s = np.abs(np.fft.rfft(x * np.hanning(len(x)), size))
    f0, errs, weights = band.hz(midi), [], []
    for k in (1, 2, 3):
        a, b = (int(f0 * k * 2 ** (c / 1200) * size / SR) for c in (-60, 60))
        i = a + s[a:b].argmax()
        errs.append(1200 * np.log2(i * SR / size / (f0 * k)))
        weights.append(s[i])
    return float(np.average(errs, weights=weights))


def check_tuning(sounds):
    for voice in music.VOICES:
        low = voice in ("low_strings", "bass", "cello", "cello_low", "brass", "brass_low", "lute")
        errs = [pitch_error(voice, m) for m in ((38, 45, 53, 57) if low else (57, 62, 69, 77))]
        expect(max(map(abs, errs)) < 12, f"{voice} is out of tune by {max(errs, key=abs):.0f} cents")
    print(f"  all {len(music.VOICES)} voices play within 12 cents of pitch")
    # In the finished mix, each bar should sound mostly of its own chord.
    for name in MUSIC:
        p, x = score.PIECES[name](), sounds[name].mean(0)
        half = music.EIGHTH[name] * 3
        shares = []
        for i, c in enumerate(p.chords):
            s = x[i * half:(i + 1) * half]
            size = 1 << 16
            spec = np.abs(np.fft.rfft(s * np.hanning(len(s)), size)) ** 2
            f = np.fft.rfftfreq(size, 1 / SR)
            use = (f > 120) & (f < 1000)
            pc = np.round(69 + 12 * np.log2(f[use] / 440)).astype(int) % 12
            chroma = np.bincount(pc, spec[use], 12)
            shares.append(chroma[list(score.CHORDS[c])].sum() / chroma.sum())
        print(f"  {name}: {np.mean(shares):.0%} of the pitch in each bar belongs to its chord, worst bar {min(shares):.0%}")
        expect(np.mean(shares) > .6, f"{name} does not sound like its chords")


def check_layers(sounds, info):
    lengths = {info[n]["n"] for n in LAYERS}
    plans = {score.HARMONY for _ in LAYERS}
    parts = [score.PIECES[n]() for n in LAYERS]
    expect(len(lengths) == 1, f"the three layers differ in length: {lengths}")
    expect(all(p.chords == parts[0].chords and p.tune == parts[0].tune for p in parts) and len(plans) == 1,
           "the three layers do not share tune and chords")
    expect(len({music.EIGHTH[n] for n in LAYERS}) == 1, "the three layers differ in tempo")
    for n in MUSIC:
        want = score.PIECES[n]().bars * 6 * music.EIGHTH[n]
        expect(info[n]["n"] == want, f"{n} is {info[n]['n']} samples, not {want}: a gap at the loop")
    # The beats themselves must line up in the finished files.
    def pulse(x):
        e = np.log((frames(x, 1024, 256) ** 2).mean(1) + 1e-6)
        d = np.maximum(np.diff(e), 0)
        return d - d.mean()
    a, b = pulse(sounds["music_chase"].mean(0)), pulse(sounds["music_battle"].mean(0))
    lags = np.arange(-40, 41)
    lag = lags[np.argmax([(a * np.roll(b, k)).sum() for k in lags])] * 256 / SR * 1000
    print(f"  layers: {lengths.pop()} samples each; chase and battle beats line up within {abs(lag):.0f} ms")
    expect(abs(lag) < 20, "chase and battle are out of step")
    # Half way through a fade, nothing should jump out or cancel.
    for one, two in (("music_calm", "music_chase"), ("music_chase", "music_battle"), ("music_calm", "music_battle")):
        both = (sounds[one] + sounds[two]) * np.sqrt(.5)
        expect(abs(lufs(both) - (info[one]["own_lufs"] + info[two]["own_lufs"]) / 2) < 2, f"{one} and {two} do not cross-fade evenly")
    busy = [len(p.hits) for p in parts]
    expect(busy[0] < busy[1], "chase is no busier than calm")


# --- Everything -----------------------------------------------------------

def draw(names, folder):
    folder.mkdir(parents=True, exist_ok=True)
    def one(n):
        subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-y", "-i", str(AUDIO / f"{n}.ogg"), "-lavfi",
                        "aformat=channel_layouts=mono,showspectrumpic=s=900x360:scale=log:fscale=log:start=30:stop=16000:"
                        "legend=1:drange=90", str(folder / f"{n}.png")], check=True)
    with ThreadPoolExecutor(8) as pool:
        list(pool.map(one, names))


def main():
    names = [*MUSIC, *STINGS, CODA, *AMBIENCE, *ONE_SHOTS]
    found = {p.stem for p in AUDIO.glob("*.ogg")}
    expect(found == set(names), f"files missing or unexpected: {sorted(found ^ set(names))}")
    names = [n for n in names if n in found]
    if "--pictures" in sys.argv:
        draw(names, Path(sys.argv[sys.argv.index("--pictures") + 1]))
    with ProcessPoolExecutor() as pool:
        info = {m["name"]: m for m in pool.map(measure, names)}
    with ThreadPoolExecutor(8) as pool:
        sounds = dict(zip(names, pool.map(lambda n: decode(AUDIO / f"{n}.ogg")[0], names)))

    print(f"{'sound':14}{'secs':>7}{'LUFS':>7}{'peak':>7}{'crest':>7}{'centre':>8}  seam: step, bend, tone (1 = usual extreme)")
    for n in names:
        m = info[n]
        s = "  " + ", ".join(f"{v:.2f}" for v in m["seam"]) if "seam" in m else ""
        print(f"{n:14}{m['seconds']:7.2f}{m['lufs']:7.1f}{m['peak']:7.1f}{m['crest']:7.1f}{m['centroid']:8.0f}{s}")
        loop = n in AMBIENCE or n in MUSIC
        expect(m["codec"] == "vorbis" and m["rate"] == SR, f"{n} is not 44.1 kHz Vorbis")
        expect(m["channels"] == (2 if loop or n in STINGS or n == CODA else 1), f"{n} has {m['channels']} channels")
        expect(m["peak"] < -.8, f"{n} peaks at {m['peak']:.1f} dBFS")
        expect(m["dc"] < .003, f"{n} is off centre")
        if m["seconds"] > 1:
            expect(abs(m["lufs"] - m["own_lufs"]) < .6, f"{n}: our loudness meter and ffmpeg's disagree")
        if loop:
            target = -24 if n in AMBIENCE else music.LEVEL[n]
            expect(abs(m["lufs"] - target) < 1, f"{n} is {m['lufs']:.1f} LUFS, not {target}")
            expect(max(m["seam"]) < 1.5, f"{n} has a seam where it loops: {m['seam']}")
            expect(.05 < m["width"] < 1.3, f"{n} is not a sensible stereo width: {m['width']:.2f}")
        else:
            expect(m["edge"] < .003, f"{n} is cut off at its end")
            expect(m["lead"] < .2, f"{n} starts {m['lead']:.2f} s late")
        if n in ONE_SHOTS:
            expect(abs(m["peak"] - PEAK.get(n, -3)) < 1.2, f"{n} peaks at {m['peak']:.1f} dBFS, not {PEAK.get(n, -3)}")
        if n in AMBIENCE:
            expect(12 <= m["seconds"] <= 30.01, f"{n} lasts {m['seconds']:.1f} s")
    for n in LAYERS:
        expect(45 <= info[n]["seconds"] <= 75, f"{n} lasts {info[n]['seconds']:.1f} s")
    expect(info["music_port"]["seconds"] >= 45, "music_port is under 45 s")
    for n in STINGS[:2]:
        expect(4 <= info[n]["seconds"] <= 6.5, f"{n} lasts {info[n]['seconds']:.1f} s")
    expect(12 <= info[CODA]["seconds"] <= 18, "epilogue coda is outside its intended duration")
    expect(abs(info[CODA]["lufs"] - music.LEVEL[CODA]) < 1, "epilogue coda is outside its intended loudness")
    quietest = min(info[f"broadside_{i}"]["loud"] for i in (1, 2, 3))
    rival = max((n for n in ONE_SHOTS if not n.startswith("broadside")), key=lambda n: info[n]["loud"])
    print(f"\nquietest broadside {quietest:.1f} dB over its loudest 0.3 s; next loudest is {rival} at {info[rival]['loud']:.1f} dB")
    expect(quietest > info[rival]["loud"] + 1, f"{rival} is as loud as a broadside")
    for i in (1, 2, 3):
        shots = onsets(sounds[f"broadside_{i}"][0], 1500, 9000, .035, 20)
        print(f"broadside_{i}: {len(shots)} separate reports over {shots[-1]:.2f} s")
        expect(len(shots) >= 3, f"the guns in broadside_{i} run together")
    size = sum(p.stat().st_size for p in AUDIO.glob("*.ogg"))
    print(f"all files together: {size / 1e6:.1f} MB")
    expect(size < MAX_BYTES, "game/audio is over 12 MB")

    check_guns_ready(sounds)
    check_seas(sounds, info)
    print("\nmusic")
    check_phrases()
    for n in score.PIECES:
        check_score(n)
    check_tuning(sounds)
    check_layers(sounds, info)
    horn = pitch_error("brass", HORN_D)
    expect(abs(horn) < 12, "the horn call is out of tune")

    print(f"\n{len(problems)} problem(s)" if problems else "\nAll sounds pass.")
    for p in problems:
        print(" -", p)
    sys.exit(bool(problems))


if __name__ == "__main__":
    main()
