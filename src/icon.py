# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Draws icon.ico again (python3 icon.py [preview.png], needs Pillow). Small sizes have fewer details
import io, struct, sys
from PIL import Image, ImageDraw, ImageFilter

def picture(n):
    k = 8 if n <= 64 else 4; g = n * k; u = g / 256; small = n <= 24
    P = lambda *v: tuple(int(x * u) for x in v)
    gradient = Image.new('RGB', (1, 256)); [gradient.putpixel((0, y), tuple(int(a + (b - a) * y / 255) for a, b in zip((74, 138, 245), (27, 78, 178)))) for y in range(256)]
    mask = Image.new('L', (g, g)); ImageDraw.Draw(mask).rounded_rectangle(P(6, 6, 250, 250), int(54 * u), fill=255)
    b = Image.new('RGBA', (g, g)); b.paste(gradient.resize((g, g)), (0, 0), mask)
    l, o, r, t, e = (60, 34, 196, 222, 44) if small else (66, 38, 190, 218, 40)   # sheet with a dog-ear
    sheet = [(l, o), (r - e, o), (r, o + e), (r, t), (l, t)]
    if not small:
        s = Image.new('RGBA', (g, g)); ImageDraw.Draw(s).polygon([P(x, y + 7) for x, y in sheet], fill=(8, 28, 80, 110)); b = Image.alpha_composite(b, s.filter(ImageFilter.GaussianBlur(7 * u)))
    d = ImageDraw.Draw(b); d.polygon([P(x, y) for x, y in sheet], fill='white'); d.polygon([P(r - e, o), P(r - e, o + e), P(r, o + e)], fill=(176, 200, 240))
    if not small:
        for y, w in ((78, 48), (100, 88), (172, 88), (194, 62)): d.rounded_rectangle(P(l + 18, y, l + 18 + w, y + 10), int(5 * u), fill=(164, 178, 200))
    y, h = (134, 26) if small else (139, 16)   # scan line
    if not small:
        s = Image.new('RGBA', (g, g)); ImageDraw.Draw(s).rectangle(P(l - 24, y - 10, r + 24, y + h + 10), fill=(255, 140, 40, 150)); b = Image.alpha_composite(b, s.filter(ImageFilter.GaussianBlur(6 * u))); d = ImageDraw.Draw(b)
    d.rounded_rectangle(P(32, y, 224, y + h), int(h / 2 * u), fill=(255, 122, 26))
    return b.resize((n, n), Image.LANCZOS)

sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]; data = []
for n in sizes: f = io.BytesIO(); picture(n).save(f, 'PNG'); data.append(f.getvalue())
offset = 6 + 16 * len(sizes); header = struct.pack('<HHH', 0, 1, len(sizes))
for n, x in zip(sizes, data): header += struct.pack('<BBBBHHII', n % 256, n % 256, 0, 0, 1, 32, len(x), offset); offset += len(x)
open('icon.ico', 'wb').write(header + b''.join(data))
if len(sys.argv) > 1:   # preview: light and dark, small sizes enlarged as well
    v = Image.new('RGB', (900, 420), (243, 244, 246)); v.paste((32, 34, 40), (0, 300, 900, 420)); x = 20
    for n in (256, 128, 64, 48, 32, 24, 16): i = picture(n); v.paste(i, (x, 20), i); x += n + 16
    x = 20
    for n in (48, 32, 24, 16): i = picture(n); v.paste(i, (x, 340), i); x += n + 24
    for n in (32, 24, 16): i = picture(n).resize((96, 96), Image.NEAREST); v.paste(i, (x + 20, 312), i); x += 116
    v.save(sys.argv[1])
