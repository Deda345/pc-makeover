"""Makes intro.wav from scratch. The times match src/Curtain.cs."""
import numpy as np, wave, subprocess
from os import environ
from scipy.signal import butter, sosfilt, fftconvolve
SR=48000; N=int(SR*12.2); T=np.arange(N)/SR; rng=np.random.default_rng(7)
RISE,LAND,SWEEP,PULL,HIT,FLY,ARR,B1,B2,OPEN,END=1.9,2.65,2.95,3.9,4.35,4.75,6.85,7.0,7.3,7.6,9.0
out=np.zeros((N,2)); wet=np.zeros((N,2))
def bp(x,lo=None,hi=None,o=2):
    if lo and hi: s=butter(o,[lo,hi],'band',fs=SR,output='sos')
    elif lo: s=butter(o,lo,'high',fs=SR,output='sos')
    else: s=butter(o,hi,'low',fs=SR,output='sos')
    return sosfilt(s,x)
def put(x,at,gain=1,pan=0,send=.3):
    i=int(at*SR); n=min(len(x),N-i); l,r=np.cos((pan+1)*np.pi/4),np.sin((pan+1)*np.pi/4)
    st=np.stack([x[:n]*l,x[:n]*r],1)*gain*1.414; out[i:i+n]+=st; wet[i:i+n]+=st*send
def t(d): return np.arange(int(d*SR))/SR
def ramp(x,pts): return np.interp(x,[p[0] for p in pts],[p[1] for p in pts])
def swept(noise,f0,f1,env,q=.5):
    """Noise through a band that glides, done in short overlapping blocks."""
    n=len(noise); b=2048; h=b//2; w=np.hanning(b); y=np.zeros(n+b)
    fr=np.fft.rfftfreq(b,1/SR)
    for i in range(0,n-b,h):
        c=f0*(f1/f0)**(i/n); y[i:i+b]+=np.fft.irfft(np.fft.rfft(noise[i:i+b]*w)*np.exp(-(np.log2(np.maximum(fr,1)/c)/q)**2))
    return y[:n]*env
# 1. Deep warm drone, a fifth and an octave, swelling until the pull.
d=t(HIT); env=ramp(d,[(0,0),(1.4,.55),(PULL,.8),(HIT-.06,1),(HIT-.02,0),(HIT,0)])
for k,(f,a) in enumerate([(36.7,1),(55,.6),(73.4,.55),(110,.28),(146.8,.16),(220,.07)]):
    for det,pan in ((-.35,-.6),(.35,.6)):
        s=np.sin(2*np.pi*(f+det*(k+1)*.3)*d+k)+.35*np.sin(4*np.pi*(f+det)*d)+.15*np.sin(6*np.pi*f*d)
        put(np.tanh(s*2.0)*env,0,.115*a,pan,.35)
# 2. Glass notes while the letters appear, each a little bell.
for i,(at,f) in enumerate(zip([.22,.36,.5,.66,2.7,2.8],[587.3,880,1174.7,1760,1174.7,2349.3])):
    x=t(2.2); s=sum(a*np.sin(2*np.pi*f*m*x)*np.exp(-x*dec) for m,a,dec in((1,1,2.4),(2.01,.4,3.6),(2.76,.28,5),(5.4,.12,9)))*np.minimum(1,x/.012)
    put(s,at,.075,(-.7,.6,-.35,.75,-.8,.3)[i],1.1)
# 3. Air under the text and the light sweeping from left to right.
x=t(1.3); s=swept(rng.normal(size=len(x)),900,6500,np.sin(np.pi*x/1.3)**2.2)
i=int((SWEEP-.2)*SR); pan=np.linspace(0,1,len(x)); st=np.stack([s*np.cos(pan*np.pi/2),s*np.sin(pan*np.pi/2)],1)*1.0; out[i:i+len(x)]+=st; wet[i:i+len(x)]+=st*.6
# 4. Riser into the hit: noise and a tone sliding up, cut dead just before.
x=t(1.25); e=(x/1.25)**3*(x<1.2); put(swept(rng.normal(size=len(x)),250,9000,e,.8),HIT-1.25,1.3,0,.25)
f=110*(8**((x/1.25)**1.6)); ph=2*np.pi*np.cumsum(f)/SR; put((np.sin(ph)+.5*np.sin(ph*1.5))*e,HIT-1.25,.1,0,.4)
rev=t(.9); put((rng.normal(size=len(rev))*np.exp(-(.9-rev)*7))*(rev<.87),HIT-.9,.05,0,.2)
def boom(at,g,f0=120,f1=34,dec=2.0,click=1,length=3):
    x=t(length); f=f1+(f0-f1)*np.exp(-x*16); s=np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-x*dec)
    y=np.tanh(s*3.2); put(y*np.minimum(1,x/.002),at,.42*g,0,.16); put(bp(np.tanh(s*9)*np.exp(-x*3),85,900),at,.55*g,0,.35)
    c=bp(rng.normal(size=len(x)),60,2200)*np.exp(-x*17); put(c,at,1.5*g*click,0,.7)
def brass(at,g,root=36.7,length=2.6):
    """The big film horn: many slightly detuned saws, bright at first, closing down."""
    x=t(length); s=np.zeros(len(x))
    for m,a in((1,1),(2,.9),(3,.45),(4,.5)):
        for dt in(-.006,-.002,.003,.007): s+=a*(2*((root*m*(1+dt)*x+rng.random())%1)-1)
    b=bp(s,None,260); m=bp(s,None,1100); q=np.exp(-x*2.6); y=np.tanh((b*(1-q)+m*q)*.35)*np.exp(-x*1.25)*np.minimum(1,x/.03)*np.clip((length-x)/.5,0,1); put(y+.6*bp(y,300,3000),at,.62*g,0,.5)
# The word shoots up from below: a rush, then the landing.
x=t(LAND-RISE+.05); e=(x/x[-1])**2.4; put(swept(rng.normal(size=len(x)),120,3800,e,.9),RISE,1.5,0,.3)
# 5. The hit.
boom(LAND,.45,105,41,2.4,.8,2.4); brass(LAND,.25,36.7,2.0)
boom(HIT,.6,length=1.6); brass(HIT,.4,length=1.0); x=t(1.8); put(bp(rng.normal(size=len(x)),5000,14000)*np.exp(-x*4.5),HIT,.2,-.3,.9)
# The flight: rushes of air that follow the dot. Same path as src/Flight.cs, so it is heard where it is seen.
def bend(a,b,c,d,q): q=np.asarray(q)[:,None]; u=1-q; return u**3*np.array(a)+3*u*u*q*np.array(b)+3*u*q*q*np.array(c)+q**3*np.array(d)
c=(2822.4,540.); lo=(c[0],810.); w_=np.pi/2+np.arange(400)/400*2*np.pi; far=lo[0]-960
path=np.concatenate([bend((3890,-50),(3582.8,619.6),(lo[0]+460.8,810),lo,np.arange(300)/300),np.stack([c[0]+270*np.cos(w_),c[1]+270*np.sin(w_)],1),bend(lo,(lo[0]-far*.42,810),(960+far*.3,86.4),(960,540),np.arange(501)/500)])
dist=np.concatenate([[0],np.cumsum(np.hypot(*np.diff(path,axis=0).T))]); D=ARR-FLY; x=t(D+.5); q=np.clip(x/D,0,1); kk=.62; vv=1/(kk+(1-kk)/2.6)
along=np.where(q<kk,q*vv,kk*vv+(1-kk)*vv/2.6*(1-(1-np.clip((q-kk)/(1-kk),0,1))**2.6)); px=np.interp(along*dist[-1],dist,path[:,0]); py=np.interp(along*dist[-1],dist,path[:,1])
p01=np.clip(px/3840,0,1); cross=x[np.argmax(px<1920)]; swoop=.5
# Only moving air, no notes: a real recorded whoosh for the loop and a deeper, longer one for the flight across, over a soft low wind. Each swells and fades away.
def hump(at,up,down): return np.where(x<at,np.exp(-((x-at)/up)**2),np.exp(-((x-at)/down)**2))
body=.55*hump(swoop,.26,.32)+hump(cross,.34,.42); wind=bp(rng.normal(size=len(x)),110,650,1)*body; wind/=np.abs(wind).max()
raw=np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i','voice/el/fx_fly2.mp3','-ac','1','-ar','48000','-f','f32le','-'],capture_output=True).stdout,'<f4').astype(float); fly=.28*wind
for at,rate,g in((swoop,1.0,.6),(cross,.8,1.0)):
    v=np.interp(np.arange(0,len(raw)-1,rate),np.arange(len(raw)),raw); v/=np.abs(v).max(); top=np.argmax(np.convolve(v**2,np.ones(4800),'same')); a=int(at*SR)-top; v=v[max(0,-a):]; a=max(0,a); n=min(len(v),len(x)-a); fly[a:a+n]+=v[:n]*g
fly=bp(fly,70,5200,1)*np.minimum(1,x/.06)*np.clip((x[-1]-x)/.3,0,1); fly/=np.abs(fly).max(); st=np.stack([fly*np.cos(p01*np.pi/2),fly*np.sin(p01*np.pi/2)],1)*float(environ.get('FLY_GAIN','1.6')); i=int(FLY*SR); out[i:i+len(x)]+=st; wet[i:i+len(x)]+=st*.3
print(f'loop whoosh {FLY+swoop:.2f}s, crossing whoosh {FLY+cross:.2f}s')
for f,a in((1174.7,1),(1760,.6),(2349.3,.4)): x=t(1.6); put(np.sin(2*np.pi*f*x)*np.exp(-x*4)*np.minimum(1,x/.004),ARR,.06*a,-.5,1.0)
# 6. Two heartbeats.
for at,g in((B1,.62),(B1+.13,.36),(B2,.85)): 
    x=t(.5); f=38+52*np.exp(-x*30); put(np.tanh(np.sin(2*np.pi*np.cumsum(f)/SR)*4)*np.exp(-x*11)*np.minimum(1,x/.004),at,.75*g,0,.25)
# 7. The dot opens: a rush outward, a second boom and a bright chord that rings out over the desktop.
x=t(1.7); e=np.where(x<.55,(x/.55)**2.2,np.exp(-(x-.55)*3.2)); L=swept(rng.normal(size=len(x)),300,5200,e,.9); R=swept(rng.normal(size=len(x)),260,5600,e,.9)
i=int(OPEN*SR); st=np.stack([L,R],1)*1.15; out[i:i+len(x)]+=st; wet[i:i+len(x)]+=st*.35
boom(OPEN+.42,.6,95,36.7,1.7,.6,3.2); brass(OPEN+.42,.4,36.7,2.6)
for j,f in enumerate((146.8,220,293.7,370,440,587.3,880)):
    for det,pan in((-.7,-.8),(.7,.8)):
        x=t(3.6); s=(np.sin(2*np.pi*(f+det)*x)+.3*np.sin(4*np.pi*(f+det)*x))*ramp(x,[(0,0),(.4,1),(1.2,.7),(3.5,0),(3.6,0)]); put(s,OPEN+.25,.036/(1+j*.12),pan,.9)
# Recorded-style hits from ElevenLabs on top of the synthetic layers. peak = the moment inside the clip that lands on 'at'.
import subprocess
def clip(f,at,g,peak=0,send=.12):
    v=np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',f'voice/el/fx_{f}.mp3','-ac','2','-ar','48000','-f','f32le','-'],capture_output=True).stdout,'<f4').reshape(-1,2).astype(float)
    v=v/np.abs(v).max()
    if f in('land','hit'): v=np.stack([bp(.55*np.tanh(v[:,c]*2)+.9*bp(np.tanh(v[:,c]*9),90,2600),36) for c in(0,1)],1); v/=np.abs(v).max()
    if f=='hit': v*=ramp(np.arange(len(v))/SR,[(0,1),(.3,1),(.65,.3),(1.1,.04),(1.6,0)])[:,None]     # the horn is gone before the dot flies
    v[-4800:]*=np.linspace(1,0,4800)[:,None]; i=int((at-peak)*SR); n=min(len(v),N-i); out[i:i+n]+=v[:n]*g; wet[i:i+n]+=v[:n]*g*send
clip('rise',LAND-.05,1.0,.64); clip('land',LAND,1.15,.03); clip('hit',HIT,1.5,.03); clip('open',OPEN+.4,1.25,.6)
# Large hall.
r=t(3.2); hall=np.stack([bp(rng.normal(size=len(r)),160,7000)*np.exp(-r*2.1)*np.minimum(1,r/.02) for _ in(0,1)],1); hall/=np.sqrt((hall**2).sum(0))
rv=np.stack([fftconvolve(wet[:,c],hall[:,c])[:N] for c in(0,1)],1)
gate=ramp(T,[(0,1),(HIT-.045,1),(HIT-.03,.15),(HIT-.004,.15),(HIT,1),(12.2,1)])[:,None]     # a breath of silence before the hit
# The voice: lowered further, with an octave underneath, close and dry over a big hall. The music ducks under it.
import subprocess
def voice(f,at,g,slow):
    global duck
    v=np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',f,'-af',f'aresample=48000,asetrate=48000*{slow},aresample=48000','-ac','1','-f','f32le','-'],capture_output=True).stdout,'<f4').astype(float)
    e=np.sqrt(np.convolve(v**2,np.ones(960)/960,'same')); k=np.where(e>.012)[0]; v=v[max(0,k[0]-480):k[-1]+4800]; v/=np.abs(v).max()
    n=np.arange(len(v)); low=bp(v,None,170)*1.1; v=bp(v,70)+low+.22*bp(v,2500,6000); v=np.tanh(v*2.1); v/=np.abs(v).max(); v[-2400:]*=np.linspace(1,0,2400)
    i=int(at*SR); st=np.stack([v,v],1)*g; vox[i:i+len(v)]+=st; w=np.concatenate([np.convolve(np.abs(v),np.ones(4800)/4800,'same'),np.zeros(1)])[:-1]; duck[i:i+len(v)]=np.maximum(duck[i:i+len(v)],np.minimum(1,w*4)); print(f'{f}: {at:.2f} to {at+len(v)/SR:.2f}s')
vox=np.zeros((N,2)); duck=np.zeros(N)
from os import environ
A,B=environ.get('VOICE_A','voice/el/welcome3.mp3'),environ.get('VOICE_B','voice/el/dexter1.mp3'); k=float(environ.get('VOICE_SPEED','.95'))
if environ.get('VOICE')!='off': 
    voice(A,.42,.95,k)
    if B!='off': voice(B,1.98,1.1,k)     # other people only hear "Welcome"

vr=np.stack([fftconvolve(vox[:,c]*.5,hall[:,c])[:N] for c in(0,1)],1)
y=(out+rv*.55)*gate; y=np.stack([bp(y[:,c],24) for c in(0,1)],1)
y/=np.percentile(np.abs(y),99.9); y=y*(1-.62*duck[:,None])+vox*.78+vr*.3*gate; y=np.tanh(y*1.5); y*=ramp(T,[(0,0),(.05,1),(10.4,1),(12,0),(12.2,0)])[:,None]; y*=.62/np.abs(y).max()
w=wave.open(environ.get('OUT','intro.wav'),'wb'); w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((y*32767).astype('<i2').tobytes()); w.close()
m=y.mean(1); e=[20*np.log10(np.sqrt((m[int(a*SR):int((a+.1)*SR)]**2).mean())+1e-9) for a in np.arange(0,8.9,.1)]
for a,b in((0,.4),(.45,1.3),(1.4,1.9),(1.98,2.6),(2.65,3.1),(3.2,3.8),(4.35,4.6),(4.75,5.4),(5.4,6.1),(6.1,6.8),(6.85,7),(7.0,7.2),(7.3,7.5),(8,8.4),(9.2,10)): print(f'{a:4}-{b:4}s {20*np.log10(np.sqrt((m[int(a*SR):int(b*SR)]**2).mean())+1e-9):6.1f} dB')
sp=np.abs(np.fft.rfft(m[int(HIT*SR):int((HIT+1)*SR)]))**2; f=np.fft.rfftfreq(SR,1/SR); print('hit energy <60Hz %.0f%%, 60-250 %.0f%%, >250 %.0f%%'%tuple(100*sp[(f>=a)&(f<b)].sum()/sp.sum() for a,b in((0,60),(60,250),(250,24000)))); print('peak',np.abs(y).max(),'clipped',(np.abs(y)>.99).sum())
