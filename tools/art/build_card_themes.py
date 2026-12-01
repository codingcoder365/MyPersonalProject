"""Prepare/deploy original Moonshine and Gilded SVG card themes. Rasterize with render_card_themes.ps1.

Faces derive from the licensed CC0 Classic deck; ranks/suits and mirrored courts remain unchanged.
The symmetric patterned backs and restrained margin ornaments are original project artwork.
"""
from pathlib import Path
import hashlib, json, re, shutil, struct, sys, uuid

PROJECT = Path(__file__).resolve().parents[2]
SOURCE = PROJECT / 'ArtSource/ClassicCards'
WORK = Path(sys.argv[2]) if len(sys.argv) > 2 else PROJECT / 'work/card-themes'
NAMES = [r+s for s in 'CDHS' for r in ['A','2','3','4','5','6','7','8','9','10','J','Q','K']] + ['Joker','Back']
THEMES = {
    'Moonshine': dict(paper='#e8edf0', ink='#182636', red='#a03948', accent='#91a9bf', blue='#2b4d73', gold='#a5b6c1', dark='#142536'),
    'Gilded': dict(paper='#efe3cd', ink='#292424', red='#942d37', accent='#b2975c', blue='#3c3637', gold='#b18b48', dark='#222020'),
}

def back_svg(name, t):
    p, a, dark = t['paper'], t['accent'], t['dark']
    stars = ''.join(f'<path d="M{x} {y-5}l1.3 3.7L{x+5} {y}l-3.7 1.3L{x} {y+5}l-1.3-3.7L{x-5} {y}l3.7-1.3Z"/>' for x,y in [(112,128),(400,128),(112,584),(400,584),(88,356),(424,356)])
    if name == 'Moonshine':
        texture = '<pattern id="weave" width="36" height="36" patternUnits="userSpaceOnUse"><path d="M0 18L18 0 36 18 18 36Z" fill="none" stroke="#91a9bf" stroke-width=".65" opacity=".23"/><circle cx="18" cy="18" r="1.3" fill="#91a9bf" opacity=".4"/></pattern>'
        medallion = f'<ellipse cx="256" cy="356" rx="140" ry="209" fill="{dark}" stroke="{a}" stroke-width="2"/><ellipse cx="256" cy="356" rx="130" ry="197" fill="none" stroke="{a}" stroke-width=".7"/>'
        motif = f'<g fill="none" stroke="{a}"><circle cx="256" cy="295" r="58" stroke-width="2"/><path d="M276 241A58 58 0 1 0 276 349A49 49 0 0 1 276 241Z" fill="{a}" stroke-width="0"/><path d="M210 213L256 170 302 213M227 213L256 185 285 213" stroke-width="1.2"/><path d="M191 343Q256 391 321 343" stroke-width="1.2"/></g>'
        center = '<path d="M256 330L264 348 285 356 264 364 256 382 248 364 227 356 248 348Z" fill="#91a9bf"/><circle cx="256" cy="356" r="7" fill="#142536"/>'
    else:
        texture = '<pattern id="weave" width="40" height="40" patternUnits="userSpaceOnUse"><path d="M0 40L40 0M-20 40L20 0M20 40L60 0M0 0L40 40" stroke="#b2975c" stroke-width=".55" opacity=".24"/><circle cx="20" cy="20" r="1" fill="#b2975c" opacity=".5"/></pattern>'
        medallion = f'<path d="M256 128L390 236V476L256 584 122 476V236Z" fill="{dark}" stroke="{a}" stroke-width="2"/><path d="M256 142L379 242V470L256 570 133 470V242Z" fill="none" stroke="{a}" stroke-width=".7"/>'
        rays=''.join(f'<path d="M256 315L{x} {205+abs(256-x)*.22:.1f}"/>' for x in range(172,341,14))
        motif=f'<g fill="none" stroke="{a}" stroke-width="1">{rays}<path d="M168 258L256 180 344 258M181 266L256 198 331 266"/><path d="M256 249C238 272 209 286 221 306C231 321 248 312 251 306L247 329H265L261 306C264 312 281 321 291 306C303 286 274 272 256 249Z" fill="{a}"/><path d="M168 323L209 340M344 323L303 340"/></g>'
        center=f'<path d="M256 326L286 356 256 386 226 356Z" fill="{dark}" stroke="{a}" stroke-width="2"/><path d="M256 340L272 356 256 372 240 356Z" fill="{a}"/>'
    corner = f'<path d="M50 125V50H125M58 113V58H113M72 96V72H96" fill="none" stroke="{a}" stroke-width="1.6"/>'
    corners = corner + f'<g transform="translate(512 0) scale(-1 1)">{corner}</g><g transform="translate(0 712) scale(1 -1)">{corner}</g><g transform="translate(512 712) scale(-1 -1)">{corner}</g>'
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="512" height="712" viewBox="0 0 512 712"><defs>{texture}</defs>
    <rect x="1" y="1" width="510" height="710" rx="25" fill="{p}" stroke="{dark}" stroke-width="1"/>
    <rect x="16" y="16" width="480" height="680" rx="16" fill="{dark}"/>
    <rect x="25" y="25" width="462" height="662" rx="12" fill="url(#weave)" stroke="{a}" stroke-width="1.5"/>
    <rect x="34" y="34" width="444" height="644" rx="7" fill="none" stroke="{a}" stroke-width=".6"/>
    {corners}<g fill="{a}">{stars}</g>{medallion}{motif}<g transform="rotate(180 256 356)">{motif}</g>{center}</svg>'''

def themed_face(name, theme, t):
    svg=(SOURCE/'render-svg'/(name+'.svg')).read_text(encoding='utf8')
    for old,new in [('#f8f2e6',t['paper']),('#F6F3EC',t['paper']),('#243b67',t['blue']),('#b12732',t['red']),('#d4a746',t['gold'])]:svg=svg.replace(old,new)
    svg=svg.replace('="black"','="'+t['ink']+'"')
    # A fine inset perimeter and two small corner ornaments stay outside the printed ranks/pips.
    if name!='Joker':
        star = '<path d="M101-151l1.5 4 4 1.5-4 1.5-1.5 4-1.5-4-4-1.5 4-1.5Z"/>' if theme=='Moonshine' else '<path d="M96-153h10v10h-2v-8h-8ZM96-148h5v5h-2v-3h-3Z"/>'
        detail=f'<rect x="-116.5" y="-164.5" width="233" height="329" rx="9.5" fill="none" stroke="{t["accent"]}" stroke-width=".55" opacity=".75"/><g fill="{t["accent"]}" opacity=".75">{star}<g transform="rotate(180)">{star}</g></g>'
        svg=svg.rsplit('</svg>',1)[0]+detail+'</svg>'
    return svg

def prepare():
    for theme,t in THEMES.items():
        folder=PROJECT/'ArtSource'/('Cards'+theme);folder.mkdir(parents=True,exist_ok=True)
        paths=[]
        for name in NAMES:
            path=folder/(name+'.svg');path.write_text(back_svg(theme,t) if name=='Back' else themed_face(name,theme,t),encoding='utf8');paths.append(path)
        html='<!doctype html><meta charset="utf-8"><style>*{box-sizing:border-box}html,body{margin:0;background:transparent}body{display:grid;grid-template-columns:repeat(8,512px);grid-auto-rows:712px}img{width:512px;height:712px;display:block}</style>'+''.join('<img src="'+p.as_uri()+'">' for p in paths)
        WORK.mkdir(parents=True,exist_ok=True);(WORK/(theme+'.html')).write_text(html,encoding='utf8')
    (WORK/'mapping.json').write_text(json.dumps(NAMES),encoding='utf8')
    print('Prepared two 54-card themes and 4096 x 4984 atlases at',WORK)

def deploy():
    template=(PROJECT/'Assets/LiarsDen/Resources/Cards/Classic/KS.png.meta').read_text()
    for theme in THEMES:
        unity=PROJECT/'Assets/LiarsDen/Resources/Cards'/theme
        phone=PROJECT/'Assets/StreamingAssets/phone/art/cards'/theme.lower()
        source=PROJECT/'ArtSource'/('Cards'+theme)
        for target in [unity,phone]:target.mkdir(parents=True,exist_ok=True)
        for name in NAMES:
            p=WORK/theme/(name+'.png');data=p.read_bytes()
            assert struct.unpack('>IIBB',data[16:26])==(512,712,8,6),(theme,name,'invalid PNG')
            for target in [unity,phone]:shutil.copy2(p,target/p.name)
            meta=unity/(p.name+'.meta')
            if not meta.exists():meta.write_text(re.sub(r'guid: [a-f0-9]+','guid: '+uuid.uuid4().hex,template),encoding='utf8')
        notice=(SOURCE/'SOURCE.txt').read_text(encoding='utf8')+'\n'+theme+' adaptations: original symmetric patterned back and margin ornament; '+('cool ivory, silver, midnight blue' if theme=='Moonshine' else 'warm parchment, tarnished gold, charcoal')+' palette. Underlying ranks, French suits and mirrored courts unchanged. New project ornament/back artwork dedicated to CC0.\n'
        manifest={'pack':theme,'size':[512,712],'cards':NAMES,'license':'CC0-1.0 / public domain','source_document':'SOURCE.txt','sha256':{n:hashlib.sha256((unity/(n+'.png')).read_bytes()).hexdigest() for n in NAMES}}
        for target in [unity,phone,source]:
            (target/'SOURCE.txt').write_text(notice,encoding='utf8');shutil.copy2(SOURCE/'LICENSE.txt',target/'LICENSE.txt');(target/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
    for theme in ['Classic',*THEMES]:
        for path in (PROJECT/'Assets/LiarsDen/Resources/Cards'/theme).glob('*.png.meta'):
            text=path.read_text();text=text.replace('nPOTScale: 1','nPOTScale: 0').replace('alphaIsTransparency: 0','alphaIsTransparency: 1')
            text=re.sub(r'wrap([UVW]): 0',r'wrap\1: 1',text).replace('textureCompression: 1','textureCompression: 0')
            path.write_text(text,encoding='utf8')
    print('Deployed 108 verified RGBA assets to Unity and phone; corrected NPOT/aspect and alpha import for all three traditional decks.')

if __name__=='__main__':
    deploy() if len(sys.argv)>1 and sys.argv[1]=='deploy' else prepare()
