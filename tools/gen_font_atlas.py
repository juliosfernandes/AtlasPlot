"""Generates src/AtlasPlot.OpenGL/FontAtlas.bin: the signed distance field atlas of Liberation Sans used by the OpenGL
backend to draw text (FontAtlas.cs reads it).

Glyphs are rendered at 4x their atlas size with Pillow, their signed distance to the outline is computed with SciPy,
then averaged down to 40 px/em. A value of 0.5 is the outline, higher inside; the distance range is +-SPREAD pixels.

Format (deflate-compressed, raw deflate): "P3DF", int32 version, int32 em (px), float spread (px), int32 width,
int32 height, int32 count, then per glyph int32 code point, int16 x, y, w, h (atlas px), float left, top (px from the
pen on the baseline to the top-left corner of the box, y up), then width * height bytes of distance.

Usage: python tools/gen_font_atlas.py
"""
import os
import struct
import zlib

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT = os.path.join(ROOT, 'src', 'AtlasPlot', 'LiberationSans-Regular.ttf')
OUT = os.path.join(ROOT, 'src', 'AtlasPlot.OpenGL', 'FontAtlas.bin')

EM = 40          # atlas pixels per em
SPREAD = 4       # distance range, atlas pixels each side of the outline
SCALE = 4        # supersampling of the glyph rendering
WIDTH = 1024     # atlas width

# printable ASCII, Latin-1, Greek, and the symbols that show up in scientific labels
CODES = (list(range(0x20, 0x7F)) + list(range(0xA0, 0x100)) + list(range(0x391, 0x3AA)) + list(range(0x3B1, 0x3CA))
         + [0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2026, 0x2030, 0x2032, 0x2033, 0x2070, 0x2074,
            0x2075, 0x2076, 0x2077, 0x2078, 0x2079, 0x207A, 0x207B, 0x2080, 0x2081, 0x2082, 0x2083, 0x2084, 0x2085,
            0x2086, 0x2087, 0x2088, 0x2089, 0x20AC, 0x2122, 0x2190, 0x2191, 0x2192, 0x2193, 0x2194, 0x2202, 0x2206,
            0x2207, 0x220F, 0x2211, 0x2212, 0x221A, 0x221E, 0x222B, 0x2248, 0x2260, 0x2261, 0x2264, 0x2265, 0x22C5])


def glyph_field(font, ch):
    """Distance field of one glyph at atlas resolution, and its left/top in atlas pixels (y up), or None if blank."""
    x0, y0, x1, y1 = font.getbbox(ch, anchor='ls')
    if x1 <= x0 or y1 <= y0:
        return None
    pad = SPREAD * SCALE
    # box in supersampled pixels, padded, a multiple of SCALE so it averages down exactly
    left = (x0 // SCALE) * SCALE - pad
    top = (y0 // SCALE) * SCALE - pad
    w = -(-(x1 - left + pad) // SCALE) * SCALE
    h = -(-(y1 - top + pad) // SCALE) * SCALE
    image = Image.new('L', (w, h), 0)
    ImageDraw.Draw(image).text((-left, -top), ch, font=font, fill=255, anchor='ls')
    inside = np.asarray(image) >= 128
    if not inside.any():
        return None
    outside_distance = distance_transform_edt(~inside)
    inside_distance = distance_transform_edt(inside)
    signed = (inside_distance - outside_distance) / SCALE          # atlas pixels, positive inside
    small = signed.reshape(h // SCALE, SCALE, w // SCALE, SCALE).mean(axis=(1, 3))
    value = np.clip(0.5 + small / (2 * SPREAD), 0, 1)
    return (value * 255 + 0.5).astype(np.uint8), left / SCALE, -top / SCALE


def main():
    font = ImageFont.truetype(FONT, EM * SCALE)
    missing = bytes(font.getmask('\uE000'))   # the "no glyph" box, for characters the font lacks
    glyphs = []
    for code in CODES:
        ch = chr(code)
        if font.getmask(ch).getbbox() is None or bytes(font.getmask(ch)) == missing:
            continue
        field = glyph_field(font, ch)
        if field is not None:
            glyphs.append((code,) + field)

    # shelf packing, tallest first
    order = sorted(glyphs, key=lambda g: -g[1].shape[0])
    placed, x, y, shelf = [], 1, 1, 0
    for code, field, left, top in order:
        h, w = field.shape
        if x + w + 1 > WIDTH:
            x, y, shelf = 1, y + shelf + 1, 0
        placed.append((code, x, y, w, h, left, top, field))
        x += w + 1
        shelf = max(shelf, h)
    height = y + shelf + 1
    atlas = np.zeros((height, WIDTH), np.uint8)
    for code, x, y, w, h, left, top, field in placed:
        atlas[y:y + h, x:x + w] = field

    data = bytearray(b'P3DF')
    data += struct.pack('<iifiii', 1, EM, float(SPREAD), WIDTH, height, len(placed))
    for code, x, y, w, h, left, top, field in sorted(placed):
        data += struct.pack('<ihhhhff', code, x, y, w, h, float(left), float(top))
    data += atlas.tobytes()
    compressor = zlib.compressobj(9, zlib.DEFLATED, -15)   # raw deflate, as DeflateStream reads it
    with open(OUT, 'wb') as f:
        f.write(compressor.compress(bytes(data)) + compressor.flush())
    print('%d glyphs, atlas %d x %d, %s' % (len(placed), WIDTH, height, os.path.relpath(OUT, ROOT)))


if __name__ == '__main__':
    main()
