"""Draws photopicker.ico: two screens, one with a mountain."""
import os
from PIL import Image, ImageDraw
s = 1024
im = Image.new("RGBA", (s, s), 0)
d = ImageDraw.Draw(im)
d.rounded_rectangle((40, 40, 984, 984), 210, fill="#4F7FB5")
d.rounded_rectangle((330, 210, 880, 600), 50, fill="#24405F")
m = Image.new("L", (s, s), 0)
ImageDraw.Draw(m).rounded_rectangle((144, 370, 744, 810), 50, fill=255)
p = Image.new("RGBA", (s, s), "#DCEBFA")
q = ImageDraw.Draw(p)
q.ellipse((560, 430, 660, 530), fill="#F6C667")
q.polygon([(100, 830), (350, 500), (600, 830)], fill="#3A6494")
q.polygon([(400, 830), (590, 620), (800, 830)], fill="#24405F")
d.rounded_rectangle((114, 340, 774, 840), 76, fill="#4F7FB5")
im.paste(p, (0, 0), m)
im.save(os.path.join(os.path.dirname(os.path.abspath(__file__)), "photopicker.ico"), sizes=[(n, n) for n in (16, 20, 24, 32, 48, 64, 256)])
