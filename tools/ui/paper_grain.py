#!/usr/bin/env python3
"""Draw a seamless 1024 px paper grain map for MaterialCraft to colour.

    python3 tools/ui/paper_grain.py

The result, paper-grain.png, is imported as the Bitmap in parchment.mcmat.
"""
from PIL import Image, ImageDraw, ImageFilter
import numpy as np

def fft_noise(n, beta, seed):
    rng = np.random.default_rng(seed)
    white = rng.normal(size=(n, n))
    f = np.fft.fft2(white)
    fy = np.fft.fftfreq(n)[:, None]
    fx = np.fft.fftfreq(n)[None, :]
    r = np.sqrt(fx * fx + fy * fy)
    r[0, 0] = 1
    # periodic power spectrum, plus low-pass rolloff at very high freq to avoid pixel grain
    filt = 1.0 / (r ** beta)
    filt[0, 0] = 0
    out = np.real(np.fft.ifft2(f * filt))
    out -= out.mean()
    out /= out.std() + 1e-9
    return out

def fibred(n, seed, count=1700, length=70):
    rng = np.random.default_rng(seed)
    img = Image.new('L', (n, n), 128)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        x, y = rng.random(2) * n
        ang = rng.normal(0, 0.28) + (np.pi/2 if rng.random() < 0.25 else 0)
        L = rng.uniform(length*0.4, length*1.4)
        bend = rng.normal(0, 10)
        pts = []
        for t in np.linspace(0, 1, 7):
            px = x + np.cos(ang)*L*t - np.sin(ang)*np.sin(t*np.pi)*bend
            py = y + np.sin(ang)*L*t + np.cos(ang)*np.sin(t*np.pi)*bend
            pts.append((px, py))
        val = int(128 + rng.choice([-1,1]) * rng.uniform(10, 34))
        w = 1 if rng.random() < 0.75 else 2
        for ox in (-n, 0, n):
            for oy in (-n, 0, n):
                d.line([(px+ox, py+oy) for px, py in pts], fill=val, width=w)
    img = img.filter(ImageFilter.GaussianBlur(0.6))
    return (np.asarray(img).astype(np.float64) - 128.0) / 30.0

def specks(n, seed, count=120):
    rng = np.random.default_rng(seed)
    img = Image.new('L', (n, n), 0)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        x, y = rng.random(2) * n
        r = rng.uniform(0.6, 2.2)
        v = int(rng.uniform(40, 130))
        for ox in (-n, 0, n):
            for oy in (-n, 0, n):
                d.ellipse((x+ox-r, y+oy-r, x+ox+r, y+oy+r), fill=v)
    img = img.filter(ImageFilter.GaussianBlur(0.45))
    return np.asarray(img).astype(np.float64) / 100.0

from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'docs' / 'design' / 'ui' / 'sources' / 'paper-grain.png'
OUT.parent.mkdir(parents=True, exist_ok=True)
n = 1024
mottle = fft_noise(n, 2.35, 11)
tooth = fft_noise(n, 0.85, 12)
mid = fft_noise(n, 1.55, 13)
fib = fibred(n, 21)
spk = specks(n, 22)
field = 0.5 + 0.048*mottle + 0.04*mid + 0.055*tooth + 0.06*fib - 0.05*np.clip(spk, 0, 1.5)
field = np.clip(field, 0, 1)
Image.fromarray((field*255).astype('uint8')).save(OUT)
print(f'wrote {OUT}')
