# zeichnet das Logo: logo.ico und logo.png (braucht Pillow)
import os
from PIL import Image, ImageDraw, ImageFilter
Z = os.path.dirname(os.path.abspath(__file__)); S = 1024

def zeichne(klein):
    a, b = (37, 99, 235), (124, 58, 237); v = Image.new('RGB', (2, 2)); v.putdata([a, tuple((i + j) // 2 for i, j in zip(a, b)), tuple((i + j) // 2 for i, j in zip(a, b)), b]); v = v.resize((S, S), Image.BILINEAR)
    m = Image.new('L', (S, S), 0); ImageDraw.Draw(m).rounded_rectangle((24, 24, S - 24, S - 24), 230, fill=255)
    bild = Image.new('RGBA', (S, S), (0, 0, 0, 0)); bild.paste(v, (0, 0), m)
    def tacho(d, farbe, dy=0):
        w = 96 if klein else 70; d.arc((190, 230 + dy, 834, 874 + dy), 150, 390, fill=farbe, width=w)
        d.line((512, 552 + dy, 700, 364 + dy), fill=farbe, width=w); r = 92 if klein else 74; d.ellipse((512 - r, 552 - r + dy, 512 + r, 552 + r + dy), fill=farbe); k = w // 2; d.ellipse((700 - k, 364 - k + dy, 700 + k, 364 + k + dy), fill=farbe)
    if not klein:
        s = Image.new('RGBA', (S, S), (0, 0, 0, 0)); tacho(ImageDraw.Draw(s), (0, 10, 50, 110), 20); bild.alpha_composite(s.filter(ImageFilter.GaussianBlur(18)))
    e = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(e); tacho(d, (255, 255, 255, 255))
    if not klein: d.arc((190, 230, 834, 874), 330, 390, fill=(253, 224, 71, 255), width=70)
    bild.alpha_composite(e); return bild

gross, klein = zeichne(False), zeichne(True); g = [256, 128, 96, 64, 48, 40, 32, 24, 20, 16]
teil = [(klein if n <= 40 else gross).resize((n, n), Image.LANCZOS) for n in g]
teil[0].save(os.path.join(Z, 'logo.ico'), sizes=[(n, n) for n in g], append_images=teil[1:]); teil[0].save(os.path.join(Z, 'logo.png'))
print('Logo fertig')
