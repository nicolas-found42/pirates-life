"""Building blocks: noise, resonators, rooms, loudness and Ogg writing.

Anything called "circular" wraps from its end to its start, so a loop made only
from circular parts has no seam to hide.
"""
import struct
import zlib

import numpy as np
import soundfile as sf
from scipy import signal
from scipy.ndimage import minimum_filter1d, uniform_filter1d

SR = 44100
TAU = 2 * np.pi


def rng(name):
    """The same name always gives the same random numbers."""
    return np.random.default_rng(zlib.crc32(name.encode()))


def db(x):
    return 10 ** (np.asarray(x) / 20)


def secs(t):
    return int(round(t * SR))


def times(n):
    return np.arange(n) / SR


# --- Mixing ---------------------------------------------------------------

def add(buf, x, at, gain=1.0, wrap=False):
    """Mix x into buf from sample `at`. buf and x are (n,) or both (2, n)."""
    n = buf.shape[-1]
    at = int(at)
    if wrap:
        at %= n
        done = 0
        while done < x.shape[-1]:
            take = min(n - at, x.shape[-1] - done)
            buf[..., at:at + take] += gain * x[..., done:done + take]
            done += take
            at = 0
        return
    if at < 0:
        x, at = x[..., -at:], 0
    take = min(n - at, x.shape[-1])
    if take > 0:
        buf[..., at:at + take] += gain * x[..., :take]


def pan(x, where):
    """Mono to stereo at equal power: -1 is left, 1 is right."""
    a = (where + 1) * np.pi / 4
    return np.stack([x * np.cos(a), x * np.sin(a)]) * np.sqrt(2)


def fade(x, start=0.0, end=0.0):
    """Raised-cosine fades, in seconds, at either end."""
    x = np.array(x, float)
    a, b = secs(start), secs(end)
    if a:
        x[..., :a] *= 0.5 - 0.5 * np.cos(np.pi * np.arange(a) / a)
    if b:
        x[..., -b:] *= 0.5 + 0.5 * np.cos(np.pi * np.arange(1, b + 1) / b)
    return x


def decay(t, t60):
    """Exponential fall of 60 dB over t60 seconds, silent before 0."""
    return np.where(t >= 0, np.exp(-6.908 * np.maximum(t, 0) / t60), 0.0)


def hump(t, at, rise, fall):
    """A swell that peaks at 1: quick or slow rise, then a longer fall."""
    d = t - at
    return np.where(d < 0, np.exp(-0.5 * (d / rise) ** 2), np.exp(-np.abs(d) / fall))


# --- Filters --------------------------------------------------------------

def lowpass(x, f, order=2):
    return signal.sosfilt(signal.butter(order, f, "low", fs=SR, output="sos"), x)


def highpass(x, f, order=2):
    return signal.sosfilt(signal.butter(order, f, "high", fs=SR, output="sos"), x)


def bandpass(x, lo, hi, order=2):
    return signal.sosfilt(signal.butter(order, [lo, hi], "band", fs=SR, output="sos"), x)


def circular(filt, x, *args):
    """Run a filter around a loop until its start has settled."""
    n = x.shape[-1]
    return filt(np.concatenate([x, x], axis=-1), *args)[..., n:]


def bell_eq(x, f, gain_db, q):
    """Raise or lower the sound around one frequency."""
    a = 10 ** (gain_db / 40)
    w = TAU * f / SR
    al = np.sin(w) / (2 * q)
    b = np.array([1 + al * a, -2 * np.cos(w), 1 - al * a])
    c = np.array([1 + al / a, -2 * np.cos(w), 1 - al / a])
    return signal.lfilter(b / c[0], c / c[0], x)


# --- Noise ----------------------------------------------------------------

def smooth_random(n, r, rate, circ=True):
    """Slow random movement, about -2..2, changing about `rate` times a second."""
    k = max(2, int(round(n / SR * rate)))
    spec = np.zeros(n // 2 + 1, complex)
    m = min(k + 1, len(spec))
    spec[1:m] = r.normal(size=m - 1) + 1j * r.normal(size=m - 1)
    x = np.fft.irfft(spec, n)
    return x / x.std()


HOP = 64


def noise(n, r, gain, lo=30, hi=16000, per_octave=3):
    """Circular noise with a loudness for every band at every moment.

    gain(f, t) gives the level of each band (f in Hz, t in seconds, already
    shaped to broadcast). A constant gain is pink noise.
    """
    k = int(np.ceil(np.log2(hi / lo) * per_octave)) + 1
    centres = lo * 2 ** (np.arange(k) / per_octave)
    ctl_t = np.arange(0, n + HOP, HOP) / SR
    g = np.broadcast_to(gain(centres[:, None], ctl_t[None, :]), (k, len(ctl_t)))
    freqs = np.fft.rfftfreq(n, 1 / SR)
    pos = np.log2(np.maximum(freqs, 1) / lo) * per_octave
    out = np.zeros(n)
    t = np.arange(n) / SR
    for i in range(k):
        near = np.flatnonzero(np.abs(pos - i) < 1)
        if len(near) == 0 or g[i].max() < 1e-6:
            continue
        spec = np.zeros(len(freqs), complex)
        spec[near] = np.cos((pos[near] - i) * np.pi / 2) * np.exp(1j * r.uniform(0, TAU, len(near)))
        band = np.fft.irfft(spec, n)
        out += band / (band.std() + 1e-12) * np.interp(t, ctl_t, g[i])
    return out


def tilt(f, corner, slope):
    """Level that falls `slope` dB per octave above `corner`."""
    return db(-slope * np.log2(np.maximum(f / corner, 1)))


def rise(f, corner, slope):
    """Level that falls `slope` dB per octave below `corner`."""
    return db(-slope * np.log2(np.maximum(corner / f, 1)))


def around(f, centre, octaves):
    """A band of noise `octaves` wide on each side."""
    return np.exp(-0.5 * (np.log2(f / centre) / octaves) ** 2)


def impulses(n, at, amps):
    x = np.zeros(n)
    np.add.at(x, np.asarray(at, int) % n, amps)
    return x


def ring(x, ir, wrap=False):
    """Convolve, keeping the length of x; circular if asked."""
    y = signal.fftconvolve(x, ir)
    out = y[:len(x)].copy()
    if wrap:
        rest = y[len(x):]
        out[:len(rest)] += rest
    return out


# --- Struck things --------------------------------------------------------

def modes(dur, freqs, t60s, amps, r=None, attack=0.0004):
    """A struck object: decaying sine waves, one for each way it can ring."""
    n = secs(dur)
    t = times(n)
    out = np.zeros(n)
    for f, d, a in zip(freqs, t60s, amps):
        if f < SR * 0.45:
            phase = r.uniform(0, TAU) if r is not None else 0
            m = min(n, secs(d * 1.3) + 1)
            out[:m] += a * np.exp(-6.908 * t[:m] / d) * np.sin(TAU * f * t[:m] + phase)
    return out * np.minimum(1, t / attack)


def wood(r, dur, low, ring_time=0.12, bright=0.7, count=14):
    """A timber knock: many short, uneven modes above `low`."""
    f = low * np.cumprod(np.concatenate([[1], r.uniform(1.12, 1.55, count - 1)]))
    a = bright ** np.arange(count) * r.uniform(0.6, 1.2, count)
    return modes(dur, f, ring_time * (low / f) ** 0.45, a, r)


def metal(r, dur, low, ring_time=0.6, bright=0.85, count=16, spread=(1.13, 1.5)):
    """Struck iron or steel: long, uneven, bright modes in close pairs."""
    f = low * np.cumprod(np.concatenate([[1], r.uniform(*spread, count - 1)]))
    f = np.concatenate([f, f * r.uniform(1.002, 1.007, count)])
    a = bright ** np.arange(count) * r.uniform(0.4, 1.2, count)
    a = np.concatenate([a, a * 0.7])
    return modes(dur, f, ring_time * (low / f) ** 0.3, a, r)


def bubble(f, dur, climb=0.35):
    """One bubble: a short sine that slides up as it reaches the surface."""
    t = times(secs(dur))
    return np.sin(TAU * f * (t + climb * t * t / dur / 2)) * decay(t, dur) * np.minimum(1, t / 0.002)


# --- Rooms ----------------------------------------------------------------

def room(name, t60, damp=4000, early=((0.011, .5), (0.017, .4), (0.029, .3)), predelay=0.0, lo=80):
    """A made-up room: a few early echoes, then noise that dies away, the
    treble first. Two unlike sides. Energy is 1 per side."""
    r = rng("room " + name)
    n = secs(t60 * 1.1 + predelay)
    sides = []
    for _ in range(2):
        start = secs(predelay)
        x = noise(n, r, lambda f, t: rise(f, lo * 2, 9) * db(4 * np.log2(f / 1000) * 0.6)
                  * decay(t - predelay, t60 / (1 + (f / damp) ** 1.2)), lo=lo, hi=12000)
        x[:start] = 0
        x *= 1 - np.exp(-np.maximum(times(n) - predelay, 0) / 0.012)
        x /= np.sqrt((x ** 2).sum())
        for d, a in early:
            x[start + secs(d * r.uniform(0.85, 1.15))] += a * r.choice([-1, 1])
        x[-secs(0.02):] *= np.linspace(1, 0, secs(0.02))
        sides.append(x / np.sqrt((x ** 2).sum()))
    return np.stack(sides)


def reverb(x, ir, wrap=False):
    """x is (n,) with one side of a room, or (2, n) with both."""
    if x.ndim == 1:
        return ring(x, ir if ir.ndim == 1 else ir[0], wrap)
    return np.stack([ring(x[i], ir[i], wrap) for i in range(2)])


# --- Level ----------------------------------------------------------------

def _k_weight(x):
    k, vh = np.tan(np.pi * 1681.974450955533 / SR), 10 ** (3.999843853973347 / 20)
    q, vb = 0.7071752369554196, vh ** 0.4996667741545416
    d = 1 + k / q + k * k
    x = signal.lfilter([(vh + vb * k / q + k * k) / d, 2 * (k * k - vh) / d, (vh - vb * k / q + k * k) / d],
                       [1, 2 * (k * k - 1) / d, (1 - k / q + k * k) / d], x)
    k, q = np.tan(np.pi * 38.13547087602444 / SR), 0.5003270373238773
    d = 1 + k / q + k * k
    return signal.lfilter([1, -2, 1], [1, 2 * (k * k - 1) / d, (1 - k / q + k * k) / d], x)


def lufs(x):
    """Integrated loudness (ITU-R BS.1770)."""
    x = np.atleast_2d(x)
    y = np.cumsum(np.pad(_k_weight(x) ** 2, ((0, 0), (1, 0))), axis=1)
    size, step = secs(0.4), secs(0.1)
    starts = np.arange(0, max(1, x.shape[1] - size + 1), step)
    ends = np.minimum(starts + size, x.shape[1])
    power = ((y[:, ends] - y[:, starts]) / size).sum(axis=0) + 1e-15
    loud = -0.691 + 10 * np.log10(power)
    keep = power[loud > -70]
    if len(keep) == 0:
        return -70.0
    gate = -0.691 + 10 * np.log10(keep.mean()) - 10
    return float(-0.691 + 10 * np.log10(keep[-0.691 + 10 * np.log10(keep) > gate].mean()))


def limit(x, ceiling_db, wrap=False, window=0.006):
    """Turn down only the peaks above the ceiling, smoothly."""
    x = np.atleast_2d(x)
    peak = signal.resample_poly(np.concatenate([x, x[:, :64]], axis=1), 2, 1, axis=1)
    peak = np.abs(peak[:, :2 * x.shape[1]]).reshape(x.shape[0], -1, 2).max(axis=(0, 2))
    peak = np.maximum(peak, np.abs(x).max(axis=0))
    gain = np.minimum(1, db(ceiling_db) / np.maximum(peak, 1e-9))
    mode = "wrap" if wrap else "nearest"
    w = secs(window) | 1
    gain = minimum_filter1d(gain, 2 * w + 1, mode=mode)
    for _ in range(2):
        gain = uniform_filter1d(gain, w, mode=mode)
    return x * gain


def to_lufs(x, target, ceiling_db=-3.0, wrap=True):
    for _ in range(4):
        x = limit(x * db(target - lufs(x)), ceiling_db, wrap)
    return x


def to_peak(x, peak_db):
    return x * db(peak_db) / np.abs(x).max()


# --- Files ----------------------------------------------------------------

def _ogg_crc_table():
    table = []
    for i in range(256):
        c = i << 24
        for _ in range(8):
            c = ((c << 1) ^ 0x04C11DB7) if c & 0x80000000 else c << 1
        table.append(c & 0xFFFFFFFF)
    return table


_CRC = _ogg_crc_table()


def write_ogg(path, x, quality):
    """Ogg Vorbis, with the stream number fixed: the encoder picks a random one,
    which would change every file on every build."""
    x = np.atleast_2d(x)
    with sf.SoundFile(path, "w", SR, x.shape[0], format="OGG", subtype="VORBIS",
                      compression_level=1 - quality) as f:
        for i in range(0, x.shape[1], 4096):
            f.write(x[:, i:i + 4096].T)
    data = bytearray(open(path, "rb").read())
    at = 0
    while at < len(data):
        assert data[at:at + 4] == b"OggS"
        segments = data[at + 26]
        size = 27 + segments + sum(data[at + 27:at + 27 + segments])
        struct.pack_into("<I", data, at + 14, 1690)
        struct.pack_into("<I", data, at + 22, 0)
        crc = 0
        for b in data[at:at + size]:
            crc = ((crc << 8) & 0xFFFFFFFF) ^ _CRC[(crc >> 24) ^ b]
        struct.pack_into("<I", data, at + 22, crc)
        at += size
    open(path, "wb").write(data)
