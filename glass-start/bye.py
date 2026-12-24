"""Makes bye.wav (or OUT). The times match src/Goodbye.cs. Only air, soft booms, bells and a warm chord: no buzzing notes."""
import numpy as np,wave,subprocess
from os import environ
from scipy.signal import butter,sosfilt,fftconvolve
SR=48000; LEN=4.6; N=int(SR*LEN); T=np.arange(N)/SR; rng=np.random.default_rng(3)
SHUT,BYE,NAME,LAND,OUT_,DARK=.75,.8,1.7,2.3,3.35,3.85
out=np.zeros((N,2)); wet=np.zeros((N,2)); vox=np.zeros((N,2)); duck=np.zeros(N)
t=lambda d:np.arange(int(d*SR))/SR
def bp(x,lo=None,hi=None,o=2): return sosfilt(butter(o,[lo,hi] if lo and hi else lo or hi,'band' if lo and hi else 'high' if lo else 'low',fs=SR,output='sos'),x)
def load(f,af='anull'): return np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',f,'-af',af,'-ac','1','-ar','48000','-f','f32le','-'],capture_output=True).stdout,'<f4').astype(float)
def put(x,at,g=1,pan=0,send=.3):
    i=int(at*SR); x=x[max(0,-i):]; i=max(0,i); n=min(len(x),N-i); a=(pan+1)*np.pi/4; st=np.stack([x[:n]*np.cos(a),x[:n]*np.sin(a)],1)*g*1.414; out[i:i+n]+=st; wet[i:i+n]+=st*send
# the desktop is drawn in: a whoosh that swells and stops with the dot. The same recording as the flight in the welcome.
fly=load('voice/el/fx_fly2.mp3'); fly/=np.abs(fly).max(); top=int(np.argmax(np.convolve(fly**2,np.ones(4800),'same')))
def whoosh(at,g,rate=1,pan=0):
    v=np.interp(np.arange(0,len(fly)-1,rate),np.arange(len(fly)),fly); put(bp(v,70,5200,1),at-top/rate/SR,g,pan,.3)
whoosh(SHUT-.12,1.0,.9); whoosh(LAND-.1,.6,1.15); whoosh(DARK-.1,.55,.75)
def boom(at,g,f0=100,f1=36,dec=2.6): x=t(2.2); f=f1+(f0-f1)*np.exp(-x*16); put(np.tanh(np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-x*dec)*2)*np.minimum(1,x/.003),at,g,0,.2); put(bp(rng.normal(size=len(x)),60,900)*np.exp(-x*15),at,g*.9,0,.6)
boom(SHUT,.38); boom(LAND,.5); boom(DARK+.05,.3,70,32,5)
# a warm chord that comes in with the words and sinks at the end, and bells that step down
x=t(3.4); e=np.interp(x,[0,.7,2.3,3.0,3.4],[0,1,.85,.12,0]); bend=np.interp(x,[0,2.55,3.1,3.4],[1,1,.89,.84])
for j,f in enumerate((73.4,110,146.8,185,220,293.7)):
    for det,pan in((-.4,-.7),(.4,.7)): put(np.sin(2*np.pi*np.cumsum((f+det)*bend)/SR)*e,SHUT,.05/(1+j*.18),pan,.7)
for at,f,p in((.82,1174.7,-.6),(.98,880,.6),(1.14,740,-.3),(LAND+.05,587.3,.4)): x=t(1.8); put(sum(a*np.sin(2*np.pi*f*m*x)*np.exp(-x*d) for m,a,d in((1,1,2.8),(2.01,.3,4.5),(2.76,.15,7)))*np.minimum(1,x/.012),at,.06,p,1.1)
r=t(1.8); hall=np.stack([bp(rng.normal(size=len(r)),160,6000)*np.exp(-r*3)*np.minimum(1,r/.02) for _ in(0,1)],1); hall/=np.sqrt((hall**2).sum(0))
echo=lambda z:np.stack([fftconvolve(z[:,c],hall[:,c])[:N] for c in(0,1)],1)
def voice(f,at,g,slow=.95):     # the same treatment as in sound.py
    v=load(f,f'aresample=48000,asetrate=48000*{slow},aresample=48000'); e=np.sqrt(np.convolve(v**2,np.ones(960)/960,'same')); k=np.where(e>.012)[0]; v=v[max(0,k[0]-480):k[-1]+4800]; v/=np.abs(v).max()
    v=bp(v,70)+bp(v,None,170)*1.1+.22*bp(v,2500,6000); v=np.tanh(v*2.1); v/=np.abs(v).max(); v[-2400:]*=np.linspace(1,0,2400); i=int(at*SR); vox[i:i+len(v)]+=np.stack([v,v],1)*g; duck[i:i+len(v)]=np.maximum(duck[i:i+len(v)],np.minimum(1,np.convolve(np.abs(v),np.ones(4800)/4800,'same')*4)); print(f'{f}: {at:.2f} to {at+len(v)/SR:.2f}s')
voice('voice/el/goodbye1.mp3',BYE,.95)
if environ.get('VOICE_B')!='off': voice('voice/el/dexter1.mp3',1.95,1.05)
y=out+echo(wet)*.5; y=np.stack([bp(y[:,c],24) for c in(0,1)],1); y/=np.percentile(np.abs(y),99.9); y=np.tanh((y*.8*(1-.55*duck[:,None])+vox*.78+echo(vox*.5)*.3)*1.5)
y*=np.interp(T,[0,.03,4.0,4.5,LEN],[0,1,1,0,0])[:,None]; y*=.62/np.abs(y).max()
w=wave.open(environ.get('OUT','bye.wav'),'wb'); w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((y*32767).astype('<i2').tobytes()); w.close(); print('peak',np.abs(y).max())
