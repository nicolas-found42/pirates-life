#!/usr/bin/env python3
"""Lay out the two-page interface field guide as a DesignCraft script.

Needs Storytold's designcraft-cli (https://github.com/storytold/designcraft):

    python3 tools/ui/field_guide.py /tmp/field-guide.json
    designcraft-cli script /tmp/field-guide.json \\
        --save docs/design/ui/field-guide.designcraft \\
        --export docs/design/ui/field-guide.pdf
"""
import json, sys
from pathlib import Path
REPO=str(Path(__file__).resolve().parents[2])
steps=[]
def add(cmd,params): steps.append({'command':cmd,'params':params}); return len(steps)-1
def swatch(name,color): add('swatch.create',{'name':name,'color':color})
def rect(spread, x0,y0,x1,y1, fill=None, stroke=None, weight=0.75):
    add('frame.create',{'spread':spread,'rect':[x0,y0,x1,y1],'content':'unassigned'})
    if fill: add('object.fill',{'swatch':fill})
    if stroke: add('object.stroke',{'swatch':stroke,'weight':weight})
def txt(spread, x,y,w,h, text, family, style, size, color, leading=None, align=None, tracking=None):
    idx=add('frame.create',{'spread':spread,'rect':[x,y,x+w,y+h],'content':'text','text':text})
    nbytes=len(text.encode('utf-8'))
    add('text.select',{'story':f'${idx}.story','anchor':0,'focus':nbytes})
    attrs={'fontFamily':family,'fontStyle':style,'size':size,'fill':color}
    if leading is not None: attrs['leading']={'kind':'points','value':leading}
    if tracking is not None: attrs['tracking']=tracking
    add('type.char',{'attrs':attrs})
    if align: add('type.para',{'attrs':{'align':align}})
def img(spread,path,x,y,w):
    add('file.place',{'spread':spread,'path':path,'embed':True,'x':x,'y':y,'width':w})

add('file.new',{'width':1190.55,'height':841.89,'pages':2,'facingPages':False,'units':'points'})
for n,c in [('Paper','#f2e3c0'),('Ink','#2a1d13'),('Vermilion','#a23422'),('Sea','#2e676a'),('Gold','#a97b2d'),('Green','#436a4a'),('Faded','#69553f'),('Soft','#574231')]:
    swatch(n,c)
# ---------------- Page 0 ----------------
rect(0,0,0,1190.55,841.89,'Paper')
rect(0,64,44,1126.55,45.5,'Ink')
txt(0,64,56,920,24,'ON THE ACCOUNT   ·   INTERFACE FIELD GUIDE','IM Fell English SC','Regular',14,'Vermilion',tracking=70)
txt(0,64,84,820,74,'Paper, ink and red wax','IM Fell English','Regular',56,'Ink')
txt(0,64,174,650,100,
    "The screen is a captain’s ledger, not a dashboard. Paper has a deckle edge, the rules are inked by hand, and the chosen entry carries a vermilion ribbon. One crimson action is pinned to the foot of the page.",
    'EB Garamond','Regular',21,'Ink',leading=26)
img(0,REPO+'/game/art/ui/crest.png',846,62,246)
img(0,REPO+'/game/art/ui/seal.png',1044,68,84)
rect(0,64,288,1126.55,289,'Ink')
txt(0,64,300,300,20,'PALETTE','IM Fell English SC','Regular',14,'Vermilion',tracking=80)
palette=[('Paper','#f2e3c0'),('Ink','#2a1d13'),('Vermilion','#a23422'),('Sea','#2e676a'),('Gold','#a97b2d'),('Green','#436a4a')]
for i,(name,hexv) in enumerate(palette):
    x=64+i*122
    rect(0,x,330,x+112,394,name,'Ink' if name=='Paper' else None)
    txt(0,x,401,112,20,name,'EB Garamond','SemiBold',16,'Ink')
    txt(0,x,421,112,18,hexv.upper(),'EB Garamond','Regular',13,'Faded')
txt(0,64,458,300,20,'TYPE','IM Fell English SC','Regular',14,'Vermilion',tracking=80)
# left type specimens
txt(0,64,482,520,58,'On the Account','IM Fell English','Regular',44,'Ink')
txt(0,64,542,520,22,'IM Fell English · page titles and headings','EB Garamond','Italic',15,'Faded')
txt(0,64,582,520,30,'ASHORE  ·  SHIP & CREW  ·  CHARTS & CHRONICLE','IM Fell English SC','Regular',19,'Vermilion',tracking=20)
txt(0,64,612,520,22,'IM Fell English Small Capitals · running heads, sections and footers','EB Garamond','Italic',15,'Faded')
# right type specimens
txt(0,642,482,480,28,'Buy and sell cargo, provisions and cannon.','EB Garamond','Regular',21,'Ink')
txt(0,642,516,480,28,'Repairs, fittings and prizes.  Crew and officers looking for a ship.','EB Garamond','Italic',19,'Soft')
txt(0,642,550,480,22,'EB Garamond · reading text, labels, descriptions and figures','EB Garamond','Italic',15,'Faded')
txt(0,642,592,486,110,
    "01   Paper first. Ink and wax sit on rag stock, never on flat fill.\n02   One ribbon. The chosen row is marked, not every row boxed.\n03   Rule with intent. Ornament belongs to structure, not decoration.",
    'EB Garamond','Regular',18,'Ink',leading=25)
rect(0,64,788,1126.55,789,'Ink')
txt(0,64,800,520,20,'ON THE ACCOUNT  ·  UI FIELD GUIDE','IM Fell English SC','Regular',12,'Faded',tracking=60)
txt(0,666,800,460.55,22,'Set in IM Fell English and EB Garamond  ·  2026','EB Garamond','Italic',14,'Faded',align='right')
# ---------------- Page 1 ----------------
rect(1,0,0,1190.55,841.89,'Paper')
rect(1,64,44,1126.55,45.5,'Ink')
txt(1,64,56,920,24,'THE LEDGER IN USE','IM Fell English SC','Regular',14,'Vermilion',tracking=80)
txt(1,64,84,850,58,'Three pages from the game','IM Fell English','Regular',42,'Ink')
txt(1,64,142,900,26,'Rendered in Godot at 1440 × 900 from the same assets drawn in the design tools.','EB Garamond','Italic',18,'Soft')
img(1,REPO+'/docs/design/ui/screens/port.jpg',64,184,332)
img(1,REPO+'/docs/design/ui/screens/title.jpg',436,184,332)
img(1,REPO+'/docs/design/ui/screens/sea.jpg',808,184,332)
txt(1,64,398,332,22,'Port · Tortuga','EB Garamond','Italic',15,'Faded')
txt(1,436,398,332,22,'Title page','EB Garamond','Italic',15,'Faded')
txt(1,808,398,332,22,'Sailing · the navigator’s dial','EB Garamond','Italic',15,'Faded')
rect(1,64,432,1126.55,433,'Ink')
txt(1,64,448,300,20,'WHAT CHANGED','IM Fell English SC','Regular',14,'Vermilion',tracking=80)
txt(1,64,478,530,210,
    "•  A single printed skin for every sheet: deckled rag paper, ink rules and a wax-red focus ribbon.\n•  Port actions grouped Ashore / Ship & crew / Charts & chronicle, with Make sail pinned to the foot.\n•  HUD cards trimmed to instrument size; the wind dial redrawn as a compass card.\n•  Chart and log pages keep their drawn surveys, now set in the new type and mounted on paper.",
    'EB Garamond','Regular',18,'Ink',leading=25)
txt(1,642,448,300,20,'TOOLS','IM Fell English SC','Regular',14,'Vermilion',tracking=80)
txt(1,642,478,486,230,
    "MaterialCraft — procedural parchment from a drawn grain map\nLightCraft — tone, clarity and film grain on the paper\nVectorCraft — fleuron, hourglass crest and compass rose\nFigCraft — title and port mock-ups rendered at 1×\nDesignCraft — this field guide and its PDF\ncraft-fonts — Noto Sans Symbols 2 for a few marks\ntools/ui — wax seal, painted buttons and paper tiles",
    'EB Garamond','Regular',17,'Ink',leading=24)
txt(1,642,718,486,48,'No image was generated by AI. Every mark was drawn, mapped, toned or set in software.', 'EB Garamond','Italic',18,'Vermilion',leading=24)
rect(1,64,788,1126.55,789,'Ink')
txt(1,64,800,520,20,'ON THE ACCOUNT  ·  UI FIELD GUIDE','IM Fell English SC','Regular',12,'Faded',tracking=60)
txt(1,666,800,460.55,22,'DesignCraft  ·  On the Account','EB Garamond','Italic',14,'Faded',align='right')
out = Path(sys.argv[1] if len(sys.argv) > 1 else '/tmp/field-guide.json')
out.write_text(json.dumps(steps, indent=1))
print(f'wrote {out} ({len(steps)} commands)')
