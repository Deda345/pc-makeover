"""Looks at the vowel right before the z in "customization". "eye" is long, opens wide (F1 high) and then glides up (F2 rises). A short "i" does neither."""
import parselmouth,subprocess,numpy as np,sys,os
def look(f):
    x=np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',f,'-ac','1','-ar','24000','-f','f32le','-'],capture_output=True).stdout,'<f4').astype(float); sr=24000
    h=240; n=(len(x)-960)//h; hf=[]; en=[]
    fr=np.fft.rfftfreq(960,1/sr)
    for i in range(n): s=np.abs(np.fft.rfft(x[i*h:i*h+960]*np.hanning(960)))**2; hf.append(s[fr>3500].sum()/(s.sum()+1e-12)); en.append(s.sum())
    hf=np.array(hf); en=np.array(en); ok=en>en.max()*1e-4; fric=(hf>.35)&ok; runs=[]; i=0
    while i<n:
        if fric[i]:
            j=i
            while j<n and fric[j]: j+=1
            if j-i>=3: runs.append((i*.01+.02,j*.01+.02))
            i=j
        else: i+=1
    fm=parselmouth.Sound(x,sr).to_formant_burg(time_step=.01,max_number_of_formants=5,maximum_formant=5000)
    print('\n'+os.path.basename(f),'hiss at',[(round(a,2),round(b,2)) for a,b in runs])
    for a,b in runs[1:]:
        ts=np.arange(a-.26,a-.01,.03); print('   before %.2f  F1'%a,[int(np.nan_to_num(fm.get_value_at_time(1,t))) for t in ts],' F2',[int(np.nan_to_num(fm.get_value_at_time(2,t))) for t in ts])
for f in sys.argv[1:]: look(f)
