"""Brings the high start of a voice clip down, keeping the character of the voice. Everything is pulled towards 62 Hz."""
import parselmouth,subprocess,numpy as np,sys
from parselmouth.praat import call
src,dst,k=sys.argv[1],sys.argv[2],float(sys.argv[3])
s=parselmouth.Sound(np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',src,'-ac','1','-ar','44100','-f','f32le','-'],capture_output=True).stdout,'<f4').astype(float),44100)
m=call(s,'To Manipulation',.01,50,350); t=call(m,'Extract pitch tier'); call(t,'Formula',f'if self > 62 then 62*(self/62)^{k} else self fi'); call([t,m],'Replace pitch tier'); o=call(m,'Get resynthesis (overlap-add)')
o.values[:]*=np.abs(s.values).max()/np.abs(o.values).max(); subprocess.run(['ffmpeg','-y','-v','error','-f','f32le','-ar','44100','-ac','1','-i','-',dst],input=o.values[0].astype('<f4').tobytes())
