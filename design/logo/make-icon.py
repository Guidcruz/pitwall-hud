"""Gera src/PitWall.App/app.ico: o logo (quadrado na cor principal com três linhas), o mesmo desenho do ícone da bandeja.

Cada tamanho é desenhado à parte (4x maior e reduzido), para o 16 px não ficar borrado. Precisa do Pillow.
Uso: python design/logo/make-icon.py
"""
import os
from PIL import Image, ImageDraw

ACC = (0xFF, 0x6A, 0x2B, 255)  # tokens.json: accents.amber.acc
INK = (0x2B, 0x0E, 0x04, 255)  # accents.amber.accOn
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]


def render(size):
    s = size * 4
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    margin = round(s * 0.03)
    d.rounded_rectangle([margin, margin, s - 1 - margin, s - 1 - margin], radius=round(s * 0.22), fill=ACC)
    width = max(4, round(s * 0.1))
    for y, x2 in ((0.3125, 0.75), (0.5, 0.5625), (0.6875, 0.75)):
        y_px = s * y
        x1_px, x2_px = s * 0.25, s * x2
        d.line([(x1_px, y_px), (x2_px, y_px)], fill=INK, width=width)
        r = width / 2
        for x in (x1_px, x2_px):
            d.ellipse([x - r, y_px - r, x + r, y_px + r], fill=INK)
    return img.resize((size, size), Image.LANCZOS)


root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
images = [render(size) for size in SIZES]
out = os.path.join(root, "src", "PitWall.App", "app.ico")
images[-1].save(out, format="ICO", sizes=[(i.width, i.height) for i in images], append_images=images[:-1])
images[-1].save(os.path.join(root, "design", "logo", "app-256.png"))
print(out)
