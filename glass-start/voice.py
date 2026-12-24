import asyncio,edge_tts,subprocess
V={'christopher':('en-US-ChristopherNeural','-14Hz','-14%'),'ryan':('en-GB-RyanNeural','-16Hz','-14%'),'andrew':('en-US-AndrewNeural','-18Hz','-14%')}
async def go():
    for k,(v,p,r) in V.items():
        for n,t in (('a','This is...'),('b','Customization.')): await edge_tts.Communicate(t,v,pitch=p,rate=r,volume='+0%').save(f'voice/{k}_{n}.mp3')
asyncio.run(go())
import numpy as np
for k in V:
    for n in 'ab':
        x=np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',f'voice/{k}_{n}.mp3','-ac','1','-ar','48000','-f','f32le','-'],capture_output=True).stdout,'<f4')
        e=np.sqrt(np.convolve(x**2,np.ones(960)/960,'same')); i=np.where(e>.012)[0]; y=x[i[0]:i[-1]]; f=np.fft.rfft(y*np.hanning(len(y))); 
        c=np.fft.irfft(np.abs(np.fft.rfft(y,2*len(y)))**2)[:len(y)]; l=np.argmax(c[300:960])+300; print(k,n,'speech %.2f-%.2fs length %.2f pitch ~%dHz'%(i[0]/48000,i[-1]/48000,len(y)/48000,48000/l))
