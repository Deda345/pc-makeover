import os,json
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageChops
O=os.path.dirname(os.path.abspath(__file__)); N=1024
FONT=next(p for p in ("C:/Windows/Fonts/SegoeIcons.ttf","C:/Windows/Fonts/segmdl2.ttf") if os.path.exists(p))
def rr(b,r):
    m=Image.new("L",(N,N),0); ImageDraw.Draw(m).rounded_rectangle(b,r,fill=255); return m
def tie(d):
    # shirt collar with a necktie, same line weight as the font symbols
    def line(p):
        d.line(p,fill=255,width=36,joint="curve")
        for x,y in p: d.ellipse((x-18,y-18,x+18,y+18),fill=255)
    line([(452,338),(512,300),(572,338),(548,424),(476,424),(452,338)])
    line([(476,424),(424,672),(512,768),(600,672),(548,424)])
    line([(410,256),(300,330),(376,470),(436,418)]); line([(614,256),(724,330),(648,470),(588,418)])
    line([(410,256),(512,300),(614,256)])
def handheld(d):
    # an old handheld console: screen, cross, two buttons, speaker lines
    d.rounded_rectangle((316,216,708,808),64,outline=255,width=36); d.rounded_rectangle((398,298,626,486),26,outline=255,width=32)
    d.rectangle((388,602,504,632),fill=255); d.rectangle((431,559,461,675),fill=255)
    d.ellipse((592,554,640,602),fill=255); d.ellipse((536,622,584,670),fill=255)
    for x in (560,612): d.line((x,752,x+22,716),fill=255,width=16)
def icon(name,cp,c1,c2):
    box=(56,56,968,968); tile=rr(box,220)
    # dark glass with a colored glow rising from the bottom right
    base=Image.new("RGB",(N,N)); px=ImageDraw.Draw(base)
    for y in range(N):
        t=y/N; px.line([(0,y),(N,y)],fill=tuple(int(a+(b-a)*t) for a,b in zip((44,52,72),(17,21,33))))
    for col,(x,y,r),s in ((c1,(860,900,430),.95),(c2,(200,190,330),.55)):
        g=Image.new("L",(N,N),0); ImageDraw.Draw(g).ellipse((x-r,y-r,x+r,y+r),fill=int(255*s)); base.paste(col,(0,0),g.filter(ImageFilter.GaussianBlur(170)))
    im=Image.new("RGBA",(N,N),(0,0,0,0)); im.paste(base,(0,0),tile.point(lambda v:int(v*.93)))
    edge=ImageChops.subtract(tile,rr((66,66,958,958),210)); fade=Image.linear_gradient("L").resize((N,N)).point(lambda v:200-int(v*.55))
    im.paste((255,255,255,255),(0,0),ImageChops.multiply(edge,fade))
    f=ImageFont.truetype(FONT,540); g=Image.new("L",(N,N),0); gd=ImageDraw.Draw(g)
    cp(gd) if callable(cp) else gd.text((512,512),chr(cp),font=f,fill=255,anchor="mm")
    b=g.getbbox(); g=ImageChops.offset(g,512-(b[0]+b[2])//2,512-(b[1]+b[3])//2)
    sh=ImageChops.multiply(ImageChops.offset(g,0,14).filter(ImageFilter.GaussianBlur(22)),tile).point(lambda v:int(v*.55))
    im.alpha_composite(Image.merge("RGBA",(Image.new("L",(N,N),0),)*3+(sh,)))
    im.paste((255,255,255,255),(0,0),g)
    im.resize((256,256),Image.LANCZOS).save(f"{O}/{name}.ico",sizes=[(s,s) for s in (16,20,24,32,40,48,64,96,128,256)])
    return im
L=[("Work stuff",0xE821,(37,99,235),(56,189,248)),("Roblox Games",0xE943,(220,38,38),(251,146,60)),
("Apps",0xF0E2,(13,148,136),(34,211,238)),("Video Editor",0xE8C6,(234,88,12),(250,204,21)),("Videos",0xE768,(225,29,72),(168,85,247)),
("Games",0xE7FC,(124,58,237),(59,130,246)),("Docs",0xE8A5,(14,165,233),(99,102,241)),("Media",0xE8B9,(236,72,153),(251,146,60)),("Old Stuff",0xE7B8,(100,116,139),(71,85,105)),
("Projects",0xEA80,(22,163,74),(163,230,53)),("All Emulators",handheld,(192,38,211),(34,211,238))]
# more folders of your own: private.json next to this file, [["Name", 59259 or "tie", [r,g,b], [r,g,b]], ...]
if os.path.exists(O+"/private.json"): L+=[(n,tie if c=="tie" else c,tuple(a),tuple(b)) for n,c,a,b in json.load(open(O+"/private.json"))]
s=Image.new("RGB",(1200,775),(92,98,112)); f=ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf",22)
for i,(n,c,a,b) in enumerate(L):
    x=icon(n,c,a,b).resize((190,190),Image.LANCZOS); p=(25+i%5*240,15+i//5*255); s.paste(x,p,x); ImageDraw.Draw(s).text((p[0]+95,p[1]+212),n,font=f,fill="white",anchor="mm")
s.save(f"{O}/preview.png")
