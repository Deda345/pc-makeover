# Builds a plain (right screen) and a boxed (left screen) version of every photo in photos\<category>.
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps
ROOT=os.path.dirname(os.path.abspath(__file__))
S,W,H=2,1920,1080
BOXES=[(62,"Work"),(670,"Games"),(1278,"Other")]
BW,Y0,Y1,R=560,415,1012,26
def mask(b,w=0):
    m=Image.new("L",(W*S,H*S),0); d=ImageDraw.Draw(m); c=[v*S for v in b]
    if w: d.rounded_rectangle(c,R*S,outline=255,width=w*S)
    else: d.rounded_rectangle(c,R*S,fill=255)
    return m.resize((W,H),Image.LANCZOS)
F=ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf",32)
M=[(x,t,mask((x,Y0,x+BW,Y1)),mask((x,Y0,x+BW,Y1),1).point(lambda v:int(v*.45)),mask((x,Y0+8,x+BW,Y1+8)).filter(ImageFilter.GaussianBlur(18)).point(lambda v:int(v*.22))) for x,t in BOXES]
def panel(b): return (0,None,mask(b),mask(b,1).point(lambda v:int(v*.45)),mask((b[0],b[1]+8,b[2],b[3]+8)).filter(ImageFilter.GaussianBlur(18)).point(lambda v:int(v*.22)))
M.append(panel((62,307,1838,391)))  # clock and PC stats bar
def boxed(im):
    im=im.copy(); blur=im.filter(ImageFilter.GaussianBlur(9))
    # brighter photos get slightly more tint so white icon names stay readable
    lum=blur.crop((62,307,1838,Y1)).convert("L").resize((1,1),Image.BOX).getpixel((0,0))
    tint=min(.38,.10+max(0,lum-110)/110*.28)
    glass=Image.blend(blur,Image.new("RGB",(W,H),(18,24,40)),tint)
    cl=im.crop((660,40,1260,290)).convert("L").resize((1,1),Image.BOX).getpixel((0,0)); k=min(.45,.20+max(0,cl-110)/110*.25)
    sh=Image.new("L",(W,H),0); ImageDraw.Draw(sh).ellipse((560,20,1360,290),fill=int(255*k)); im.paste((0,0,0),(0,0),sh.filter(ImageFilter.GaussianBlur(70)))
    for x,t,fill,edge,shadow in M:
        im.paste((0,0,0),(0,0),shadow); im.paste(glass,(0,0),fill); im.paste((255,255,255),(0,0),edge)
        if t is None: continue
        ts=Image.new("L",(W,H),0); ImageDraw.Draw(ts).text((x+BW//2,Y0+47),t,font=F,fill=170,anchor="mm")
        im.paste((0,0,0),(0,0),ts.filter(ImageFilter.GaussianBlur(4)))
        ImageDraw.Draw(im).text((x+BW//2,Y0+46),t,font=F,fill=(255,255,255),anchor="mm")
    return im
P=os.path.join(ROOT,"photos")
for cat in sorted(os.listdir(P)):
    for f in sorted(os.listdir(os.path.join(P,cat))):
        n,e=os.path.splitext(f)
        if e.lower() not in(".jpg",".jpeg",".png",".webp"): continue
        l=os.path.join(ROOT,"ready",cat,"left",n+".jpg"); r=os.path.join(ROOT,"ready",cat,"right",n+".jpg")
        if os.path.exists(l) and os.path.exists(r): continue
        for q in(l,r): os.makedirs(os.path.dirname(q),exist_ok=True)
        im=ImageOps.fit(ImageOps.exif_transpose(Image.open(os.path.join(P,cat,f))).convert("RGB"),(W,H),Image.LANCZOS)
        im.save(r,quality=96,subsampling=0); boxed(im).save(l,quality=96,subsampling=0); print("built",cat,n)


