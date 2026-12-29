#!/usr/bin/env python3
"""Draw the interface's engraved ornaments with Storytold's VectorCraft.

Needs vectorcraft-cli (https://github.com/storytold/vectorcraft/releases) on
PATH or named by VECTORCRAFT_CLI. It writes editable .vectorcraft sources to
docs/design/ui/sources/vectors and 2x transparent PNGs to game/art/ui.

    python3 tools/ui/vectors.py divider crest compass_rose corner
"""
import json, math, os, shutil, subprocess, re, sys, tempfile

ROOT=os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BIN=os.environ.get('VECTORCRAFT_CLI') or shutil.which('vectorcraft-cli')
if not BIN:
    raise SystemExit('vectorcraft-cli not found: set VECTORCRAFT_CLI or put it on PATH')
OUT=os.path.join(ROOT,'game','art','ui')
SRC=os.path.join(ROOT,'docs','design','ui','sources','vectors')
os.makedirs(OUT,exist_ok=True); os.makedirs(SRC,exist_ok=True)

INK='#2A1D13'; SEPIA='#6F563A'; RED='#A23422'; GOLD='#B5872F'; PAPER='#F2E3C0'; PAPER_L='#F7ECD0'

def mirror_d(d, cx):
    toks=re.findall(r'[A-Za-z]|-?\d+(?:\.\d+)?', d)
    out=[]; i=0; cmd=None
    while i<len(toks):
        t=toks[i]
        if t.isalpha():
            cmd=t; out.append(t); i+=1
            if cmd in 'Zz': continue
            # numbers follow
            continue
        # process pairs according to cmd
        if cmd in 'MLCSTQ':
            x=float(toks[i])*2*0+0; x=float(toks[i]); y=float(toks[i+1])
            out += [fmt(cx*2-x), fmt(y)]; i+=2
        elif cmd in 'mlcstq':
            # relative: mirror dx
            dx=float(toks[i]); dy=float(toks[i+1])
            out += [fmt(-dx), fmt(dy)]; i+=2
        else:
            raise ValueError(cmd)
    return ' '.join(out)
def fmt(v):
    return ('%.2f'%v).rstrip('0').rstrip('.')

def build(name, w, h, commands, scale=2):
    script=[]
    script.append({'command':'file.new','params':{'name':name,'width':w,'height':h,'units':'Pixels','artboards':1,'colorMode':'rgb'}})
    script += commands
    src=os.path.join(SRC,name+'.vectorcraft'); png=os.path.join(OUT,name+'.png')
    script.append({'command':'file.saveAs','params':{'path':src}})
    script.append({'command':'document.export','params':{'path':png,'format':'png','scale':scale}})
    with tempfile.NamedTemporaryFile('w', suffix='.json', delete=False) as sf:
        json.dump(script, sf, indent=1)
        script_path = sf.name
    try:
        res=subprocess.run([BIN,'run','--commands',script_path,'--background','transparent'],capture_output=True,text=True)
    finally:
        os.unlink(script_path)
    if res.returncode!=0:
        print(res.stdout[-1200:]); print(res.stderr[-1200:]); raise SystemExit('failed '+name)
    print(name,'ok',os.path.getsize(png))

def style(fill=None, stroke=None, weight=2.0, cap='round', join='round', dash=None):
    p={}
    if fill is None: p['fill']={'none':True}
    else: p['fill']={'color':fill}
    if stroke is None: p['stroke']={'none':True}
    else: p['stroke']={'color':stroke}
    p['weight']=weight; p['cap']=cap; p['join']=join
    if dash is not None: p['dash']=dash
    return {'command':'appearance.setNewArt','params':p}

def path(d, closed=False):
    params={'d':d,'closed':closed}
    return {'command':'path.create','params':params}

def ellipse(cx,cy,rx,ry=None,rot=0):
    if ry is None: ry=rx
    p={'x':cx-rx,'y':cy-ry,'width':rx*2,'height':ry*2}
    if rot: p['rotation']=rot
    return {'command':'shape.ellipse','params':p}

def rect(x,y,w,h,r=0):
    p={'x':x,'y':y,'width':w,'height':h}
    if r: p['radius']=r
    return {'command':'shape.rectangle','params':p}

def text(x,y,s,font='IM Fell English SC',size=18,color=INK,justify='center'):
    return {'command':'text.create','params':{'x':x,'y':y,'text':s,'font':font,'size':size,'color':color,'justify':justify}}

def arc(cx,cy,r,a0,a1,n=24):
    pts=[]
    for i in range(n+1):
        a=math.radians(a0+(a1-a0)*i/n)
        pts.append((cx+r*math.cos(a), cy+r*math.sin(a)))
    d='M '+' L '.join(f'{fmt(x)} {fmt(y)}' for x,y in pts)
    return d

def star_path(cx,cy,r_out,r_in,n=5,rot=-90):
    pts=[]
    for i in range(2*n):
        r=r_out if i%2==0 else r_in
        a=math.radians(rot+i*180/n)
        pts.append((cx+r*math.cos(a), cy+r*math.sin(a)))
    return 'M '+' L '.join(f'{fmt(x)} {fmt(y)}' for x,y in pts)+' Z'

# ---------------- divider ----------------
def divider():
    c=[]
    c.append(style(stroke=INK, weight=1.7))
    left_rule='M 36 24 C 100 22.8, 166 25.2, 236 24'
    c.append(path(left_rule)); c.append(path(mirror_d(left_rule,320)))
    # scroll cluster left
    left_scroll='M 252 24 C 260 14, 272 9, 284 11 C 296 13, 300 23, 292 28 C 285 32, 278 25, 283 20 C 286 17, 291 19, 290 23'
    c.append(path(left_scroll)); c.append(path(mirror_d(left_scroll,320)))
    left_leaf='M 268 24 C 264 35, 250 40, 238 35 C 230 32, 230 24, 237 22 C 243 20, 248 25, 244 29'
    c.append(path(left_leaf)); c.append(path(mirror_d(left_leaf,320)))
    c.append(style(fill=INK, stroke=None))
    # little leaves
    leaf_top='M 292 18.5 C 294 11, 302 8, 309 9 C 308 15.5, 302 20, 292 18.5 Z'
    leaf_bot='M 292 29.5 C 294 37, 302 40, 309 39 C 308 32.5, 302 28, 292 29.5 Z'
    for d in (leaf_top,leaf_bot):
        c.append(path(d, True)); c.append(path(mirror_d(d,320), True))
    # center diamond
    c.append(style(fill=None, stroke=INK, weight=1.8))
    c.append(path('M 320 7 L 337 24 L 320 41 L 303 24 Z', True))
    c.append(style(fill=INK, stroke=None))
    c.append(path('M 320 15 L 329 24 L 320 33 L 311 24 Z', True))
    # dots
    for (x,y,r) in [(28,24,2.2),(612,24,2.2),(320,46.5,1.5),(292,24,1.5),(348,24,1.5)]:
        c.append(ellipse(x,y,r))
    build('divider',640,52,c)

# ---------------- corner ----------------
def corner():
    c=[]
    c.append(style(stroke=INK, weight=2.2))
    c.append(path('M 11 128 L 11 34 Q 11 11 34 11 L 128 11'))
    c.append(style(stroke=SEPIA, weight=1.0))
    c.append(path('M 19.5 122 L 19.5 39 Q 19.5 19.5 39 19.5 L 122 19.5'))
    c.append(style(stroke=INK, weight=2.0))
    leaf='M 32 88 C 32 62, 44 40, 72 32 C 62 43, 58 56, 64 65 C 70 74, 85 75, 89 63 C 92 53, 83 46, 75 51 C 70 54, 71 62, 78 62'
    c.append(path(leaf)); c.append(path('M 32 88 C 44 86, 58 92, 62 106 C 52 103, 42 104, 34 112 C 35 102, 34 95, 32 88 Z', True))
    # diagonal mirrored leaf
    def swap_d(d):
        toks=re.findall(r'[A-Za-z]|-?\d+(?:\.\d+)?', d)
        out=[]; i=0; cmd=None
        while i<len(toks):
            t=toks[i]
            if t.isalpha(): cmd=t; out.append(t); i+=1; continue
            x=float(toks[i]); y=float(toks[i+1]); out += [fmt(y),fmt(x)]; i+=2
        return ' '.join(out)
    c.append(path(swap_d(leaf))); c.append(path(swap_d('M 32 88 C 44 86, 58 92, 62 106 C 52 103, 42 104, 34 112 C 35 102, 34 95, 32 88 Z'), True))
    c.append(style(fill=INK, stroke=None))
    c.append(path('M 40 37 C 48 26, 60 22, 72 23 C 64 30, 54 38, 40 37 Z', True))
    c.append(path(swap_d('M 40 37 C 48 26, 60 22, 72 23 C 64 30, 54 38, 40 37 Z'), True))
    c.append(ellipse(27,27,3.0))
    # small dots near corner ends
    c.append(ellipse(36,108,1.7)); c.append(ellipse(108,36,1.7))
    build('corner',140,140,c)

# ---------------- crest ----------------
def crest():
    W,H=380,236
    cx,cy=190,104
    c=[]
    # outer rings
    c.append(style(stroke=INK, weight=2.4))
    c.append(ellipse(cx,cy,73)); c.append(style(stroke=SEPIA, weight=1.0)); c.append(ellipse(cx,cy,66))
    # compass ticks inside ring
    c.append(style(stroke=INK, weight=1.5))
    for k in range(24):
        if k%3==0: continue
        a=math.radians(k*15)
        r1,r2=59,65
        c.append(path(f'M {fmt(cx+r1*math.cos(a))} {fmt(cy+r1*math.sin(a))} L {fmt(cx+r2*math.cos(a))} {fmt(cy+r2*math.sin(a))}'))
    for k in range(4):
        a=math.radians(k*90-45)
        c.append(path(f'M {fmt(cx+55*math.cos(a))} {fmt(cy+55*math.sin(a))} L {fmt(cx+65*math.cos(a))} {fmt(cy+65*math.sin(a))}'))
    # hourglass bars
    c.append(style(stroke=INK, weight=4.4))
    c.append(path('M 160 68 L 220 68')); c.append(path('M 160 140 L 220 140'))
    c.append(style(stroke=INK, weight=2.6))
    c.append(path('M 164 72 C 165 87, 178 95, 179.5 105 L 180.5 105 C 182 95, 195 87, 196 72'))
    c.append(path('M 164 136 C 165 121, 178 113, 179.5 104 L 180.5 104 C 182 113, 195 121, 196 136'))
    # sand (filled)
    c.append(style(fill=INK, stroke=None))
    c.append(path('M 170 86 C 175 90, 185 90, 190 86 L 183.5 100 C 182.5 102, 177.5 102, 176.5 100 Z', True))
    c.append(path('M 170 133 C 175 125, 185 125, 190 133 Z', True))
    c.append(style(stroke=INK, weight=2.0))
    c.append(path('M 180 101 L 180 126'))
    # finials
    c.append(style(fill=INK, stroke=None))
    for (x,y) in [(156,68),(224,68),(156,140),(224,140)]: c.append(ellipse(x,y,2.8))
    # side flourishes
    c.append(style(stroke=INK, weight=2.1))
    fl='M 14 104 C 36 94, 56 104, 70 94 C 80 86, 76 74, 64 76 C 56 78, 56 88, 64 90'
    c.append(path(fl)); c.append(path(mirror_d(fl,cx)))
    c.append(style(stroke=SEPIA, weight=1.5))
    fl2='M 28 118 C 46 122, 60 112, 74 118 C 82 122, 88 116, 86 110'
    c.append(path(fl2)); c.append(path(mirror_d(fl2,cx)))
    c.append(style(fill=INK, stroke=None))
    leaf='M 44 95 C 40 84, 30 80, 20 82 C 23 91, 32 98, 44 95 Z'
    c.append(path(leaf, True)); c.append(path(mirror_d(leaf,cx), True))
    # wave base
    c.append(style(stroke=INK, weight=2.2))
    waves=[
      'M 78 178 C 96 168, 112 188, 132 178 C 150 169, 166 188, 188 178 C 210 168, 226 188, 246 178 C 264 169, 280 188, 302 178',
      'M 112 196 C 130 186, 146 206, 166 196 C 184 187, 200 206, 222 196 C 240 187, 256 206, 276 196',
    ]
    for wv in waves: c.append(path(wv))
    c.append(style(fill=RED, stroke=None))
    c.append(path('M 190 12 L 198 22 L 190 32 L 182 22 Z', True))
    c.append(style(fill=INK, stroke=None))
    c.append(ellipse(190,200,2.2)); c.append(ellipse(104,202,1.5)); c.append(ellipse(276,202,1.5))
    build('crest',W,H,c)

# ---------------- compass rose ----------------
def compass_rose():
    W=H=300; cx=cy=150
    c=[]
    # rings
    c.append(style(stroke=INK, weight=2.2))
    c.append(ellipse(cx,cy,128)); 
    c.append(style(stroke=INK, weight=1.0))
    c.append(ellipse(cx,cy,119))
    # ticks
    c.append(style(stroke=INK, weight=1.3))
    for deg in range(0,360,5):
        if deg%90==0: continue
        a=math.radians(deg-90)
        r1=120; r2=127 if deg%15==0 else 124
        c.append(path(f'M {fmt(cx+r1*math.cos(a))} {fmt(cy+r1*math.sin(a))} L {fmt(cx+r2*math.cos(a))} {fmt(cy+r2*math.sin(a))}'))
    # star points: draw from minor to cardinal
    # through ordering: fill halves
    def point(deg, R, halfw=11.25, base=0.20):
        a=math.radians(deg-90)
        def P(r,off):
            aa=a+math.radians(off)
            return (cx+r*math.cos(aa), cy+r*math.sin(aa))
        tip=P(R,0)
        # base point not center: at r=R*0.10? shoulders at R*base
        l=P(R*base,-halfw); r=P(R*base,halfw)
        back=P(R*0.08,0)
        return (l,tip,back),(tip,r,back)
    dirs=[]
    for k in range(16):
        deg=k*22.5
        if k%4==0: R=94
        elif k%2==0: R=72
        else: R=44
        dirs.append((deg,R))
    dirs.sort(key=lambda t:t[1])
    for deg,R in dirs:
        left,right=point(deg,R,halfw=10.5 if R>60 else 8.5)
        # left half ink, right half sepia/gold
        c.append(style(fill=INK, stroke=None))
        c.append(path('M '+' L '.join(f'{fmt(x)} {fmt(y)}' for x,y in left)+' Z', True))
        c.append(style(fill=SEPIA if R<90 else RED, stroke=None))
        c.append(path('M '+' L '.join(f'{fmt(x)} {fmt(y)}' for x,y in right)+' Z', True))
    # re-outline cardinals slightly
    c.append(style(fill=PAPER, stroke=INK, weight=2.0))
    c.append(ellipse(cx,cy,15))
    c.append(style(fill=RED, stroke=INK, weight=1.4))
    c.append(ellipse(cx,cy,6.5))
    # cardinal letters
    c.append(style(fill=INK, stroke=None))
    c.append(text(cx,cy-84,'N','IM Fell English SC',21,INK))
    c.append(text(cx+87,cy+7,'E','IM Fell English SC',19,INK))
    c.append(text(cx,cy+101,'S','IM Fell English SC',19,INK))
    c.append(text(cx-88,cy+7,'W','IM Fell English SC',19,INK))
    build('compass_rose',W,H,c)

if __name__=='__main__':
    which=sys.argv[1:] or ['divider','corner','crest','compass_rose']
    for w in which:
        globals()[w]()
