"""make_icon.py : draws the studio's icon in code (dusk sky, half-set sun, a clock tower whose clock is the E-Dustries cog) -> assets/twilight-stud-e-o.ico"""
import math, os
from PIL import Image, ImageDraw
H = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); N = 1024
def mix(a, b, t): return tuple(round(x + (y - x) * t) for x, y in zip(a, b))
sky = Image.new("RGB", (N, N)); d = ImageDraw.Draw(sky); stops = [(0, (30, 32, 72)), (.42, (108, 58, 122)), (.72, (232, 118, 76)), (1, (255, 196, 92))]
for y in range(N):
    t = y / N; i = max(k for k, s in enumerate(stops) if s[0] <= t); a, b = stops[i], stops[min(i + 1, 3)]; d.line((0, y, N, y), fill=mix(a[1], b[1], (t - a[0]) / max(1e-6, b[0] - a[0])))
d.ellipse((90, 560, 610, 1080), fill=(255, 226, 140)); INK = (24, 22, 48); GOLD = (222, 180, 78)
d.rectangle((0, 868, N, N), fill=INK); d.polygon([(0, 868), (150, 806), (330, 868)], fill=INK)
d.rectangle((560, 400, 880, N), fill=INK); d.polygon([(524, 404), (720, 96), (916, 404)], fill=INK); d.rectangle((536, 392, 904, 430), fill=INK)
cx, cy, r = 720, 560, 118
for k in range(8):
    a = math.radians(k * 45 + 22.5); u, v = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
    d.polygon([(cx + u[0] * p + v[0] * q, cy + u[1] * p + v[1] * q) for p, q in ((r - 8, -34), (r + 34, -26), (r + 34, 26), (r - 8, 34))], fill=GOLD)
d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=GOLD); d.ellipse((cx - 82, cy - 82, cx + 82, cy + 82), fill=(255, 247, 232))
d.line((cx, cy, cx, cy - 62), fill=INK, width=20); d.line((cx, cy, cx + 44, cy + 26), fill=INK, width=20); d.ellipse((cx - 14, cy - 14, cx + 14, cy + 14), fill=INK)
m = Image.new("L", (N, N)); ImageDraw.Draw(m).rounded_rectangle((16, 16, N - 16, N - 16), 190, fill=255); out = Image.new("RGBA", (N, N)); out.paste(sky, (0, 0), m)
os.makedirs(H + "/assets", exist_ok=True); out.resize((256, 256), Image.LANCZOS).save(H + "/assets/twilight-stud-e-o.ico", sizes=[(s, s) for s in (16, 24, 32, 48, 64, 128, 256)])
p = Image.new("RGB", (560, 280), (240, 240, 240)); q = out.resize((256, 256), Image.LANCZOS); p.paste(q, (10, 12), q); x = 290
for s in (64, 48, 32, 16): q = out.resize((s, s), Image.LANCZOS); p.paste(q, (x, 40), q); x += s + 16
import sys
if len(sys.argv) > 1: p.save(sys.argv[1])
