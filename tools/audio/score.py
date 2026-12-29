"""The written music, original to this game. Notes only: music.py plays them.

Everything is in D minor and 6/8, so a bar is six eighths. The calm, chase and
battle pieces are three settings of one 40-bar tune over one set of chords, bar
for bar, so the game can fade between them at any moment.
"""
import re
from collections import namedtuple

from dsp import rng

Note = namedtuple("Note", "voice at dur midi vel")   # at and dur in eighths
Hit = namedtuple("Hit", "drum at vel")

NAMES = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}
CHORDS = {"Dm": (2, 5, 9), "D": (2, 6, 9), "C": (0, 4, 7), "Am": (9, 0, 4), "A": (9, 1, 4), "Bb": (10, 2, 5),
          "F": (5, 9, 0), "Gm": (7, 10, 2)}

# The sea tune. One line is four bars; each note is name, octave and eighths.
TUNE = """
D5:3 A4:2 D5:1 | F5:2 E5:1 D5:3 | E5:3 C5:2 E5:1 | E5:1 D5:1 C5:1 A4:3
D5:2 F5:1 F5:2 D5:1 | C5:3 A4:2 C5:1 | Bb4:2 D5:1 C#5:2 E5:1 | D5:5 r:1
D5:2 E5:1 F5:2 D5:1 | A5:4 G5:1 F5:1 | E5:2 G5:1 E5:2 C5:1 | A4:3 C5:2 E5:1
D5:3 F5:2 D5:1 | C5:2 A4:1 F5:3 | G5:1 F5:1 D5:1 E5:2 C#5:1 | D5:5 r:1
F5:2 G5:1 A5:3 | G5:2 E5:1 C5:3 | F5:2 E5:1 D5:2 A4:1 | Bb4:3 D5:3
C5:2 F5:1 A5:2 C6:1 | G5:3 E5:2 D5:1 | D5:2 G5:1 Bb5:2 G5:1 | A5:3 E5:2 C#5:1
F4:3 A4:3 | G4:2 A4:1 Bb4:3 | A4:4 G4:1 F4:1 | E4:3 A4:3
Bb4:3 D5:3 | C5:2 D5:1 E5:3 | F5:3 C5:2 A4:1 | A4:3 C#5:2 E5:1
D5:2 A4:1 D5:2 F5:1 | A5:3 F5:2 D5:1 | G5:3 E5:2 C5:1 | E5:2 D5:1 C5:2 A4:1
Bb4:1 C5:1 D5:1 F5:3 | A5:2 F5:1 C5:3 | Bb4:2 D5:1 C#5:2 A4:1 | D5:4 r:2
"""
HARMONY = """
Dm Dm C Am Bb F Gm/A Dm
Dm Dm C Am Bb F Gm/A Dm
F C Dm Bb F C Gm A
Dm Gm Dm A Bb C F A
Dm Dm C Am Bb F Gm/A Dm
"""

# The harbour jig.
JIG = """
D5:1 E5:1 F5:1 A5:2 F5:1 | A5:1 G5:1 F5:1 C5:2 C5:1 | D5:1 C5:1 Bb4:1 F5:2 D5:1 | E5:1 D5:1 E5:1 G5:3
F5:1 E5:1 D5:1 A4:2 D5:1 | F5:1 G5:1 A5:1 C6:2 A5:1 | Bb5:1 A5:1 G5:1 E5:1 D5:1 C#5:1 | D5:3 D5:2 r:1
A5:1 F5:1 D5:1 F5:2 D5:1 | C5:1 F5:1 A5:1 C6:2 A5:1 | Bb5:1 A5:1 F5:1 D5:2 F5:1 | E5:1 G5:1 E5:1 C5:3
D5:1 E5:1 F5:1 A5:1 G5:1 F5:1 | C5:1 F5:1 A5:1 A5:2 F5:1 | G5:2 D5:1 E5:1 D5:1 C#5:1 | D5:3 D5:2 r:1
A5:2 C6:1 A5:1 G5:1 F5:1 | G5:2 E5:1 C5:1 D5:1 E5:1 | F5:2 A5:1 F5:1 E5:1 D5:1 | E5:2 C5:1 A4:3
Bb4:1 D5:1 F5:1 Bb5:2 F5:1 | A5:1 F5:1 C5:1 F5:3 | G5:1 F5:1 E5:1 C#5:1 D5:1 E5:1 | D5:3 D5:1 r:2
A5:2 C6:1 A5:1 G5:1 F5:1 | E5:1 G5:1 E5:1 C5:2 G5:1 | A5:1 F5:1 D5:1 F5:2 D5:1 | C5:1 E5:1 C5:1 A4:2 C5:1
D5:1 F5:1 D5:1 Bb4:1 D5:1 F5:1 | A5:1 G5:1 F5:1 C5:3 | E5:1 F5:1 G5:1 E5:1 D5:1 C#5:1 | D5:3 D5:2 r:1
D5:1 E5:1 F5:1 A5:2 F5:1 | A5:1 G5:1 F5:1 C5:2 F5:1 | D5:1 C5:1 Bb4:1 F5:2 D5:1 | E5:1 D5:1 E5:1 G5:3
F5:1 E5:1 D5:1 A4:2 D5:1 | F5:1 G5:1 A5:1 C6:2 A5:1 | Bb5:1 A5:1 G5:1 E5:1 D5:1 C#5:1 | D5:3 A4:1 r:2
"""
JIG_HARMONY = """
Dm F Bb C Dm F Gm/A Dm
Dm F Bb C Dm F Gm/A Dm
F C Dm Am Bb F C/A Dm
F C Dm Am Bb F C/A Dm
Dm F Bb C Dm F Gm/A Dm
"""


def midi(name):
    m = re.fullmatch(r"([A-G])([#b]?)(\d)", name)
    return 12 * (int(m[3]) + 1) + NAMES[m[1]] + {"#": 1, "b": -1, "": 0}[m[2]]


def melody(text):
    """[(at, dur, midi)] and the number of bars."""
    out, bars = [], [b for b in re.split(r"[|\n]", text.strip()) if b.strip()]
    for i, bar in enumerate(bars):
        at = 0
        for token in bar.split():
            name, dur = token.split(":")
            if name != "r":
                out.append((i * 6 + at, int(dur), midi(name)))
            at += int(dur)
        assert at == 6, f"bar {i + 1} has {at} eighths: {bar}"
    return out, len(bars)


def chords(text):
    """The chord for each half bar."""
    out = []
    for c in text.split():
        a, _, b = c.partition("/")
        out += [a, b or a]
    return out


def in_chord(m, chord):
    return m % 12 in CHORDS[chord]


def nearest(chord, target, avoid=()):
    return min((m for m in range(target - 7, target + 8) if in_chord(m, chord) and m not in avoid),
               key=lambda m: (abs(m - target), m))


def root(chord, low):
    """The chord's root, at or above `low`."""
    return low + (CHORDS[chord][0] - low) % 12


def under(m, chord, gap=3):
    """The chord tone sitting a third or more below a tune note."""
    return next(x for x in range(m - gap, m - 13, -1) if in_chord(x, chord))


class Part:
    def __init__(self, name, tune, harmony):
        self.r = rng("score " + name)
        self.tune, self.bars = melody(tune)
        self.chords = chords(harmony)
        assert len(self.chords) == self.bars * 2
        self.notes, self.hits = [], []

    def note(self, voice, at, dur, m, vel):
        self.notes.append(Note(voice, at, dur, m, vel))

    def hit(self, drum, at, vel):
        self.hits.append(Hit(drum, at, vel))

    def chord(self, bar, half=0):
        return self.chords[bar * 2 + half]

    def play_tune(self, voice, first, last, vel, shift=0, graces=0.0, detached=False):
        """Bars first..last (from 1) of the tune, phrased in fours, with an
        occasional quick grace note leaning on the beat."""
        for at, dur, m in self.tune:
            bar = at // 6 + 1
            if first <= bar <= last:
                arc = ((at - (first - 1) * 6) % 24) / 24
                v = vel * (.88 + .16 * (1 - abs(arc - .55) / .55)) * (1.06 if at % 3 == 0 else .92)
                if graces and at % 3 == 0 and dur >= 2 and self.r.random() < graces:
                    step = 2 if in_scale(m + 2) else 1
                    self.note(voice, at - .22, .2, m + step + shift, v * .6)
                self.note(voice, at, dur * (.8 if detached and dur < 3 else .97), m + shift, v)

    def play_under(self, voice, first, last, vel, shift=0):
        """A second voice on the beats, in chord tones below the tune."""
        for at, dur, m in self.tune:
            if first <= at // 6 + 1 <= last and at % 3 == 0:
                c = self.chords[at // 3]
                self.note(voice, at, 2.9, under(m, c) + shift, vel)

    def pad(self, voice, first, last, vel, targets, gap=.1):
        """Held chords whose notes move as little as they can."""
        now = list(targets)
        half = (first - 1) * 2
        while half < last * 2:
            c = self.chords[half]
            long = half % 2 == 0 and self.chords[half + 1] == c
            used = []
            for i, x in enumerate(now):
                used.append(nearest(c, round((x + targets[i]) / 2), used))
                self.note(voice, half * 3, (6 if long else 3) - gap, used[-1], vel)
            now = used
            half += 2 if long else 1


def in_scale(m):
    return m % 12 in (0, 2, 4, 5, 7, 9, 10)


def music_calm():
    p = Part("calm", TUNE, HARMONY)
    shapes = [(0, 2, 3, 4, 3, 2), (0, None, 2, 3, None, 2), (0, 2, 4, 3, None, 1), (0, None, 3, 4, 2, None),
              (0, 1, 2, 4, None, 3)]
    for bar in range(p.bars):
        part = bar // 8
        thin = part == 3
        shape = shapes[p.r.integers(len(shapes))] if not thin else (0, None, 2, None, 3, None)
        if bar % 8 == 7:
            shape = (0, None, 2, 3, None, 1)            # let the phrase end
        for i, step in enumerate(shape):
            if step is None:
                continue
            c = p.chord(bar, i // 3)
            low = root(c, 41 if part != 2 else 45)
            stack = [m for m in range(low, low + 30) if in_chord(m, c)]
            ring = 5 if i == 0 else 3.2                 # damp the string when the chord moves on
            for half in (bar * 2 + i // 3 + 1, bar * 2 + i // 3 + 2):
                if p.chords[half % len(p.chords)] != c:
                    ring = min(ring, half * 3 - bar * 6 - i)
            p.note("lute", bar * 6 + i, ring, stack[step], (.62 if i == 0 else .4) * p.r.uniform(.85, 1.1))
        if bar % 2 == 0 or p.chord(bar) != p.chord(bar - 1):
            p.note("bass", bar * 6, 5.5, root(p.chord(bar), 36), .5)
        if p.chord(bar, 1) != p.chord(bar):
            p.note("bass", bar * 6 + 3, 2.8, root(p.chord(bar, 1), 36), .45)
    p.play_tune("reed", 1, 8, .5, graces=.12)
    p.play_tune("cittern", 9, 16, .6, graces=.2)
    p.pad("reed_low", 9, 15, .26, (57, 62, 65))
    p.play_tune("reed", 17, 24, .56, graces=.15)
    p.play_under("cello", 17, 24, .42, -12)
    p.play_tune("cello", 25, 32, .55)
    p.pad("reed_low", 29, 32, .22, (57, 64))
    p.play_tune("fiddle", 33, 40, .5, graces=.15)
    p.play_under("reed_low", 33, 39, .3)
    return p


def music_chase():
    p = Part("chase", TUNE, HARMONY)
    for bar in range(p.bars):
        part, at = bar // 8, bar * 6
        thin = part == 3 and bar % 8 < 4
        for i in range(6):                              # low strings: running eighths
            c = p.chord(bar, i // 3)
            low = root(c, 36)
            fifth = nearest(c, low + 7)
            m = (low, low, fifth, low, low + 12, fifth)[i] if bar % 2 else (low, low, low + 12, low, fifth, low)[i]
            if not (thin and i in (1, 4)):
                p.note("low_strings", at + i, .7, m, (.85 if i % 3 == 0 else .55) * p.r.uniform(.92, 1.06) * (.8 if thin else 1))
        for i, v in ((0, 1), (3, .8)):
            p.hit("dum", at + i, v)
        for i, v in ((1, .4), (2, .6), (4, .4), (5, .7)):
            if not thin or i in (2, 5):
                p.hit("tek", at + i, v * p.r.uniform(.85, 1.1))
        for i in p.r.choice([.5, 1.5, 2.5, 3.5, 4.5, 5.5], 2 if not thin else 0, replace=False):
            p.hit("ka", at + i, p.r.uniform(.35, .6))
        if not thin:
            for i in range(6):
                p.hit("shaker", at + i, .8 if i % 3 == 2 else .4)
        if bar % 8 == 7:                                # turn the corner into each section
            for i in (3.5, 4, 4.5, 5, 5.5):
                p.hit("tek", at + i, .45 + i / 12)
        for i in ((2, 5) if part in (1, 2, 4) else ()):  # off-beat chords
            c = p.chord(bar, i // 3)
            a = nearest(c, 60)
            b = nearest(c, 64, (a,))
            for m in (a, b):
                p.note("cittern_low", at + i, .8, m, .5)
    p.play_tune("fiddle", 1, 16, .72, graces=.3, detached=True)
    p.play_tune("cittern", 9, 16, .6)
    p.play_tune("fiddle", 17, 24, .8, graces=.3, detached=True)
    p.play_under("fiddle_two", 17, 24, .55)
    p.play_tune("cello", 25, 32, .75)
    p.pad("fiddles_soft", 29, 32, .4, (62, 69))
    p.play_tune("fiddle", 33, 40, .85, graces=.35, detached=True)
    p.play_tune("reed", 33, 40, .6)
    p.play_under("fiddle_two", 33, 39, .55)
    return p


def music_battle():
    p = Part("battle", TUNE, HARMONY)
    for bar in range(p.bars):
        part, at = bar // 8, bar * 6
        thin = part == 3 and bar % 8 < 4
        for i in range(12):                             # low strings: driving sixteenths
            c = p.chord(bar, i // 6)
            low = root(c, 36)
            m = low + (12 if i in (4, 10) and bar % 2 else 0)
            p.note("low_strings", at + i / 2, .4, m, (.95 if i % 6 == 0 else .72 if i % 2 == 0 else .5) * p.r.uniform(.93, 1.05))
        beats = ((0, 1), (3, .8), (5, .6)) if bar % 2 else ((0, 1), (2, .5), (3, .9))
        for i, v in beats:
            p.hit("great", at + i, v)
        if not thin:
            line = ((0, .5), (1, .3), (1.5, .3), (2, .7), (3, .55), (4, .35), (5, .8), (5.5, .4)) if bar % 2 else \
                   ((0, .5), (2, .75), (2.5, .35), (3, .5), (4, .3), (4.5, .3), (5, .75))
            for i, v in line:
                p.hit("snare", at + i, v * p.r.uniform(.88, 1.08))
        if bar % 8 == 7 or bar in (27, 31):             # rolls into the next section
            for k in range(12):
                p.hit("snare", at + 3 + k / 4, .2 + .055 * k)
        if part in (0, 1, 4) and bar % 2 == 0:          # brass stabs under the tune
            for i in (0, 1.5):
                c = p.chord(bar)
                a = nearest(c, 53)
                for m in (a, nearest(c, 58, (a,))):
                    p.note("brass_low", at + i, .9, m, .7 if i == 0 else .55)
    p.play_tune("brass", 1, 16, .72, -12)
    p.play_tune("fiddles", 1, 24, .68, detached=True)
    p.play_under("brass", 17, 24, .66, -12)
    p.pad("brass_low", 17, 24, .5, (50, 57))
    p.play_tune("brass", 25, 32, .7, -12)
    p.pad("fiddles_soft", 25, 32, .55, (62, 69, 74))
    p.pad("brass_low", 29, 32, .55, (50, 57))
    p.play_tune("brass", 33, 40, .86, -12)
    p.play_tune("fiddles", 33, 40, .8)
    p.play_under("fiddles_soft", 33, 40, .5)
    return p


def music_port():
    p = Part("port", JIG, JIG_HARMONY)
    for bar in range(p.bars):
        part, at = bar // 8, bar * 6
        last = bar % 8 == 7
        for half in (0, 1):                             # boom-chick
            c = p.chord(bar, half)
            low = root(c, 38)
            p.note("bass", at + half * 3, 2, low if half == 0 or p.chord(bar) != c else nearest(c, low - 5), .7)
            if last and half:
                continue
            a = nearest(c, 57)
            b = nearest(c, 61, (a,))
            for k, m in enumerate((a, b, nearest(c, 66, (a, b)))):
                p.note("cittern_low", at + half * 3 + 2 + k * .045, .9, m, .55 * p.r.uniform(.85, 1.1))
                if part in (1, 3, 4) and p.r.random() < .5:
                    p.note("cittern_low", at + half * 3 + 1 + k * .045, .8, m, .3)
        if part >= 1:
            for i, v in ((0, .8), (3, .65)):
                p.hit("stomp", at + i, v)
            for i, v in ((2, .5), (5, .7)):
                p.hit("jingle", at + i, v * p.r.uniform(.8, 1.1))
        if part in (2, 3, 4):
            for i, v in ((0, .7), (2, .4), (3, .6), (5, .5)):
                p.hit("tek" if i % 3 else "dum", at + i, v * p.r.uniform(.85, 1.1))
    p.play_tune("reed", 1, 8, .62, graces=.35)
    p.play_tune("fiddle", 9, 16, .7, graces=.4, detached=True)
    p.pad("reed_low", 9, 16, .28, (57, 62, 65), .5)
    p.play_tune("reed", 17, 24, .68, graces=.3)
    p.play_under("fiddle_two", 17, 24, .45)
    p.play_tune("fiddle", 25, 32, .75, graces=.4, detached=True)
    p.play_tune("cittern", 25, 32, .55)
    p.play_tune("reed", 33, 40, .7, graces=.3)
    p.play_tune("fiddle", 33, 40, .7, graces=.4, detached=True)
    return p


# Re-seat the players of the shipyard's original port jig without changing its
# tempo, bar count or lead line. The five performances share a playback clock.
ROOMS = {
    "music_tavern": ({"reed": "fiddle", "reed_low": "fiddle_two"}, {"stomp", "jingle"}),
    "music_governor": ({"reed": "fiddles", "fiddle": "fiddles", "cittern_low": "lute", "bass": "cello_low"}, set()),
    "music_merchant": ({"reed": "cittern", "fiddle": "lute", "fiddle_two": "cittern_low"}, {"tek", "jingle"}),
    "music_shipwright": ({"fiddle": "reed", "cittern": "lute", "bass": "low_strings"}, {"dum", "stomp", "tek"}),
}


def service(name):
    players, drums = ROOMS[name]
    p = music_port()
    p.notes = [note._replace(voice=players.get(note.voice, note.voice)) for note in p.notes]
    p.hits = [hit for hit in p.hits if hit.drum in drums]
    return p


def short(name, tune, harmony, build):
    p = Part(name, tune, harmony)
    build(p)
    return p


def sting_victory():
    """The tune's opening call, turned to the major."""
    def build(p):
        p.play_tune("brass", 1, 3, .85, -12)
        p.play_tune("fiddles", 1, 3, .75)
        p.pad("brass_low", 1, 3, .6, (50, 57, 62))
        for at, m in ((0, 38), (3, 38), (6, 43), (9, 45), (12, 38)):
            p.note("low_strings", at, 1.5 if at < 12 else .9, m, .8)
            p.hit("great", at, .9)
        for k in range(12):
            p.hit("snare", 9 + k / 4, .25 + .05 * k)
        p.hit("snare", 12, .9)
        p.note("cello", 12, 5.5, 38, .7)
    return short("victory", "D5:2 A4:1 D5:2 F#5:1 | G5:2 G5:1 A5:2 C#5:1 | D5:6", "D Gmaj/A D", build)


def sting_defeat():
    """The same call, sinking."""
    def build(p):
        p.play_tune("cello", 1, 3, .7, -12)
        p.play_tune("reed", 1, 3, .4)
        p.pad("cello_low", 1, 3, .5, (50, 53))
        for at, m in ((0, 38), (6, 43), (9, 45), (12, 38)):
            p.note("bass", at, 5, m, .7)
        for at, v in ((0, .5), (6, .45), (12, .6)):
            p.hit("great", at, v)
    return short("defeat", "D5:3 A4:2 F4:1 | G4:2 F4:1 E4:3 | D4:6", "Dm Gm/A Dm", build)


def sting_divide():
    """Counting out the shares: bright, quick and pleased with itself."""
    def build(p):
        p.play_tune("cittern", 1, 4, .75, graces=.3)
        p.play_tune("reed", 1, 4, .55)
        for bar in range(4):
            for half in (0, 1):
                c = p.chord(bar, half)
                p.note("bass", bar * 6 + half * 3, 2.5, root(c, 38), .7)
                if bar < 3:
                    a = nearest(c, 57)
                    for m in (a, nearest(c, 62, (a,))):
                        p.note("cittern_low", bar * 6 + half * 3 + 2, .9, m, .5)
                    p.hit("jingle", bar * 6 + half * 3 + 2, .6)
                    p.hit("stomp", bar * 6 + half * 3, .7)
        p.hit("stomp", 18, .8)
        p.hit("jingle", 18, .8)
    return short("divide", "D5:1 E5:1 F5:1 A5:2 F5:1 | C5:1 F5:1 A5:1 C6:2 A5:1 | "
                 "Bb5:1 A5:1 G5:1 E5:1 D5:1 C#5:1 | D5:3 D5:3", "Dm F Gm/A D5th", build)


def coda_epilogue():
    """The opening sea call, carried by a single fiddle into a quiet major close."""
    def build(p):
        p.play_tune("fiddle", 1, 8, .62)
        p.pad("cello_low", 1, 7, .46, (45, 50))
        p.note("cello_low", 42, 5.6, 38, .4)
        for bar in range(8):
            at = bar * 6
            chord = p.chord(bar)
            p.note("lute", at, 2.6, root(chord, 36), .54)
            if bar < 7:
                p.note("lute", at + 2, 2.0, nearest(chord, 57), .4)
                p.note("cittern_low", at + 4, 1.8, nearest(p.chord(bar, 1), 62), .36)
        p.note("cittern_low", 42, 5, 54, .43)

    return short("epilogue", """
        D5:3 A4:2 D5:1 | F5:2 E5:1 D5:3 | E5:3 G5:1 F5:1 E5:1 | E5:3 C#5:2 A4:1
        Bb4:2 D5:1 G5:3 | F5:2 E5:1 D5:3 | G4:2 Bb4:1 A4:2 C#5:1 | D5:6
        """, "Dm Dm C A Gm Dm Gm/A D", build)


CHORDS["Gmaj"] = (7, 11, 2)
CHORDS["D5th"] = (2, 9)
PIECES = {f.__name__: f for f in (music_calm, music_chase, music_battle, music_port, sting_victory, sting_defeat, sting_divide, coda_epilogue)}
PIECES.update({name: lambda key=name: service(key) for name in ROOMS})
