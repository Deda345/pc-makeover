# Draws only the desktop window (wallpaper and icons) into a picture. No clicks, no focus, other windows are not captured.
import ctypes as C, ctypes.wintypes as w, sys
from PIL import Image
u,g=C.windll.user32,C.windll.gdi32; u.SetProcessDpiAwarenessContext(C.c_void_p(-4))
for f in (u.FindWindowW,u.GetDC,g.CreateCompatibleDC,g.CreateCompatibleBitmap,g.SelectObject): f.restype=C.c_void_p
h=C.c_void_p(u.FindWindowW("Progman",None)); r=w.RECT(); u.GetWindowRect(h,C.byref(r)); W,H=r.right-r.left,r.bottom-r.top
s=C.c_void_p(u.GetDC(None)); d=C.c_void_p(g.CreateCompatibleDC(s)); b=C.c_void_p(g.CreateCompatibleBitmap(s,W,H)); g.SelectObject(d,b)
print('ok',u.PrintWindow(h,d,2),r.left,r.top,W,H)
hdr=(C.c_int32*10)(40,W,-H,1|(32<<16),0,0,0,0,0,0); buf=C.create_string_buffer(W*H*4); g.GetDIBits(d,b,0,H,buf,hdr,0)
im=Image.frombuffer('RGB',(W,H),buf,'raw','BGRX',0,1); im.resize((W//2,H//2)).save(sys.argv[1],quality=88)
