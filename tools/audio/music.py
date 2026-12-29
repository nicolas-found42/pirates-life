"""Plays the score: players, placing, room and balance."""
import numpy as np

import instruments as band
from score import ROOMS
from dsp import SR, add, highpass, circular, db, lufs, pan, reverb, rng, room, secs, to_lufs

# Samples in one eighth note. Whole numbers, so every bar starts on a sample.
# 10500 is 84 beats (dotted quarters) a minute; 8820 is 100.
EIGHTH = {"music_calm": 10500, "music_chase": 10500, "music_battle": 10500, "music_port": 8820,
          "sting_victory": 9000, "sting_defeat": 11500, "sting_divide": 8400, "coda_epilogue": 12600}
LEVEL = {"music_calm": -21, "music_chase": -20, "music_battle": -19, "music_port": -20.5,
         "sting_victory": -18, "sting_defeat": -20, "sting_divide": -19, "coda_epilogue": -22}

# voice: player, body, place (left -1 to right 1), share of the room
VOICES = {
    "reed": (band.reed, None, -.15, .25), "reed_low": (band.reed, None, .3, .35),
    "lute": (band.pluck, band.lute_body, .3, .22), "bass": (band.pluck, band.lute_body, -.05, .12),
    "cittern": (band.cittern, band.lute_body, .2, .25), "cittern_low": (band.cittern, band.lute_body, .45, .2),
    "fiddle": (band.fiddle, band.fiddle_body, -.3, .3), "fiddle_two": (band.fiddle, band.fiddle_body, .4, .35),
    "fiddles": (band.fiddles, band.fiddle_body, -.35, .35), "fiddles_soft": (band.fiddles, band.fiddle_body, .35, .5),
    "cello": (band.cello, band.cello_body, .15, .3), "cello_low": (band.cello, band.cello_body, -.2, .35),
    "low_strings": (band.low_strings, band.cello_body, .1, .15),
    "brass": (band.brass, band.brass_body, .1, .35), "brass_low": (band.brass, band.brass_body, .35, .4),
}
DRUM_PLACE = {"dum": 0, "tek": -.12, "ka": .15, "great": 0, "snare": -.25, "shaker": .5, "jingle": .4, "stomp": -.1}

# How loud each part is against the others, in LUFS before the final level.
MIX = {
    "music_calm": {"reed": 0, "cittern": 0, "fiddle": 0, "cello": -1, "lute": -5, "bass": -7, "reed_low": -9},
    "music_chase": {"fiddle": 0, "cittern": -4, "cello": 0, "reed": -5, "fiddle_two": -5, "fiddles_soft": -8,
                    "low_strings": -4, "cittern_low": -9, "dum": -5, "tek": -9, "ka": -15, "shaker": -17},
    "music_battle": {"brass": 0, "fiddles": -1.5, "low_strings": -4, "brass_low": -6, "fiddles_soft": -7,
                     "great": -3, "snare": -8},
    "music_port": {"reed": 0, "fiddle": 0, "cittern": -4, "fiddle_two": -6, "reed_low": -9, "cittern_low": -7, "bass": -6,
                   "stomp": -9, "jingle": -15, "dum": -9, "tek": -13},
    "sting_victory": {"brass": 0, "fiddles": -2, "brass_low": -5, "low_strings": -6, "great": -4, "snare": -8, "cello": -7},
    "sting_defeat": {"cello": 0, "reed": -6, "cello_low": -6, "bass": -5, "great": -7},
    "sting_divide": {"cittern": 0, "reed": -3, "cittern_low": -6, "bass": -5, "stomp": -9, "jingle": -13},
    "coda_epilogue": {"fiddle": 0, "cello_low": -6, "lute": -4, "cittern_low": -8},
}


for service, (players, _) in ROOMS.items():
    EIGHTH[service] = EIGHTH["music_port"]
    LEVEL[service] = LEVEL["music_port"]
    MIX[service] = {}
    for voice, gain in MIX["music_port"].items():
        desk = players.get(voice, voice)
        MIX[service][desk] = max(gain, MIX[service].get(desk, -100))


def lilt(at):
    """The sway of 6/8: the middle note of each three lands a shade late."""
    return {1: .05, 2: .03}.get(int(at) % 3, 0) if at == int(at) else 0


def stems(name, part):
    """One stereo track per voice, dry and unbalanced."""
    r = rng("play " + name)
    eighth = EIGHTH[name]
    loop = name.startswith("music")
    n = part.bars * 6 * eighth + (0 if loop else secs(1.6))
    tracks = {}
    for note in part.notes:
        play = VOICES[note.voice][0]
        dur = note.dur * eighth / SR
        x = play(note.midi, dur, float(np.clip(note.vel * r.normal(1, .05), .05, 1)), r)
        jitter = float(np.clip(r.normal(0, .0045), -.011, .011))
        at = round((note.at + lilt(note.at)) * eighth + jitter * SR)
        add(tracks.setdefault(note.voice, np.zeros(n)), x, at, wrap=loop)
    takes = {}
    for hit in part.hits:
        if hit.drum not in takes:
            takes[hit.drum] = [band.DRUMS[hit.drum](r) for _ in range(5)]
        kit = takes[hit.drum]
        x = kit[r.integers(5)] * hit.vel * r.normal(1, .05)
        at = round((hit.at + lilt(hit.at)) * eighth + float(np.clip(r.normal(0, .003), -.008, .008)) * SR)
        add(tracks.setdefault(hit.drum, np.zeros(n)), x, at, wrap=loop)
    return tracks


def perform(name, part):
    loop = name.startswith("music")
    halls = {"music_port": ("tavern", .7, 3500, ((.009, .5), (.016, .45), (.024, .35)), .004),
             "sting_divide": ("tavern", .7, 3500, ((.009, .5), (.016, .45), (.024, .35)), .004)}
    hall = room(*halls.get(name, ("cabin hall", 1.5, 3200, ((.013, .4), (.023, .35), (.037, .25)), .012)))
    mix, wet = 0, 0
    for voice, x in stems(name, part).items():
        _, body, place, send = VOICES.get(voice, (0, None, DRUM_PLACE.get(voice), .12))
        if body:
            x = circular(body, x) if loop else body(x)
        x = x * db(-20 + MIX[name][voice] - lufs(x))
        mix = mix + pan(x, place)
        wet = wet + pan(x, place * .6) * send
    y = mix + reverb(wet, hall, loop)
    y = circular(highpass, y, 32) if loop else highpass(y, 32)
    if not loop:
        y[:, -secs(.5):] *= np.linspace(1, 0, secs(.5)) ** 2
    return to_lufs(y, LEVEL[name], -3.5, wrap=loop)
