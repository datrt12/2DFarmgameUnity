"""Rebuild calendar sprites and FarmPixel.ttf from the two supplied PNGs.

Run from the project root with Pillow and fontTools installed.
"""
from collections import defaultdict
from pathlib import Path
import string
import unicodedata

from PIL import Image, ImageDraw, ImageFont
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen


art = Path("Assets/Titemap")
theme = Path("Assets/UI/FarmTheme")
board = Image.open(art / "Billboard..png").convert("RGBA")
paper = board.getpixel((50, 252))
# Erase only baked lettering and rules. Preserve the torn edges, nails and posters.
ImageDraw.Draw(board).rectangle((37, 231, 261, 375), fill=paper)
ImageDraw.Draw(board).rectangle((112, 30, 230, 60), fill=paper)
board.crop((0, 198, 301, 397)).save(theme / "MonthBoard.png")
board.crop((0, 0, 338, 198)).save(theme / "NoticeBoard.png")

# The inventory draws selection above item artwork. Keep only the starter rim.
rim = Image.open(art / "CocotasFarm_Starter/png/hotbar_slot_selected.png").convert("RGBA")
fill = rim.getpixel((32, 32))
for y in range(rim.height):
    for x in range(rim.width):
        if rim.getpixel((x, y)) == fill:
            rim.putpixel((x, y), (0, 0, 0, 0))
rim.save(theme / "SelectedSlot.png")

sheet = Image.open(art / "font.png").convert("RGBA").getchannel("A")
glyphs = {}


def read_cell(char, x, y, height=14):
    mask = sheet.crop((x, y, x + 8, y + height))
    left = mask.getbbox()[0]
    glyphs[char] = {(i - left, 7 - j) for i in range(8) for j in range(height)
                    if mask.getpixel((i, j)) > 127}


for i, lower in enumerate(string.ascii_lowercase):
    x, y = (i % 13) * 16, (i // 13) * 16
    read_cell(lower.upper(), x, y)
    read_cell(lower, x + 8, y)
for i, char in enumerate(string.digits):
    x = 216 + (i % 3) * 8 if i < 9 else 224
    read_cell(char, x, (i // 3) * 8, 8)
for i, char in enumerate(".,!¡?¿#_-▼:;'"):
    read_cell(char, i * 8, 32)
glyphs['"'] = {(x + delta, y) for x, y in glyphs["'"] for delta in (0, 3)}

# Supplemental punctuation uses the project's existing OFL font as a pixel stencil.
stencil = ImageFont.truetype("Assets/TextMesh Pro/Fonts/LiberationSans.ttf", 12)
for char in string.punctuation + "→←↑↓×−–—·•…“”‘’₫ ":
    if char in glyphs:
        continue
    mask = Image.new("L", (20, 18))
    ImageDraw.Draw(mask).text((2, 12), char, font=stencil, anchor="ls", fill=255)
    pixels = {(x, 11-y) for x in range(20) for y in range(18) if mask.getpixel((x, y)) >= 72}
    if pixels:
        left = min(x for x, y in pixels)
        glyphs[char] = {(x-left, y) for x, y in pixels}

# Place marks above the *drawn* letter, including its vowel modifier. The dot
# below and horn are independent so combinations such as ợ keep both marks.
marks = {"\u0300": ("##.", ".##"), "\u0301": (".##", "##."),
         "\u0309": ("###", "..#", ".#."), "\u0303": (".##.#", "#.##."),
         "\u0302": (".##.", "#..#"), "\u0306": ("#..#", ".##.")}
for code in range(0xc0, 0x1efa):
    char = chr(code)
    base, *accents = unicodedata.normalize("NFD", char)
    if not accents or base not in glyphs or any(a not in marks and a not in "̛̣" for a in accents):
        continue
    pixels = glyphs[base].copy()
    if base == "i":
        pixels = {(x, y) for x, y in pixels if y < 4}
    width = max(x for x, y in pixels) + 1
    for accent in sorted(accents, key=lambda a: a not in "̛̣̂̆"):
        top = max(y for x, y in pixels) + 1
        if accent == "\u0323":
            pixels.update({(width//2-1, -2), (width//2, -2)})
        elif accent == "\u031b":
            pixels.update({(width-1, top-1), (width, top), (width, top+1)})
        else:
            rows = marks[accent]
            x0 = (width - len(rows[0])) // 2
            pixels.update((x0+x, top+len(rows)-y) for y, row in enumerate(rows)
                          for x, value in enumerate(row) if value == "#")
    glyphs[char] = pixels
for char, base in (("Đ", "D"), ("đ", "d")):
    pixels = glyphs[base].copy()
    if base == "D":
        pixels.update((x, 4) for x in range(-1, 4))
    else:
        pixels.update((x, 5) for x in range(2, 7))
    glyphs[char] = pixels
glyphs[" "] = glyphs[" "] = set()


def outline(pixels):
    """Trace clockwise outer contours and counterclockwise holes, in font coordinates."""
    edges = defaultdict(set)
    for x, y in sorted(pixels):
        corners = [(x, y), (x, y+1), (x+1, y+1), (x+1, y)]
        for a, b in zip(corners, corners[1:] + corners[:1]):
            if a in edges[b]:
                edges[b].remove(a)
            else:
                edges[a].add(b)
    pen = TTGlyphPen(None)
    for start in sorted(edges):
        while edges[start]:
            point = start
            pen.moveTo(tuple(v * 64 for v in point))
            while edges[point]:
                nxt = min(edges[point])
                edges[point].remove(nxt)
                point = nxt
                if point == start:
                    break
                pen.lineTo(tuple(v * 64 for v in point))
            pen.closePath()
    return pen.glyph()


font = FontBuilder(768, isTTF=True)
cmap = {ord(c): f"uni{ord(c):04X}" for c in sorted(glyphs)}
shapes = {".notdef": glyphs["?"]}
shapes.update((cmap[ord(c)], glyphs[c]) for c in sorted(glyphs))
font.setupGlyphOrder(list(shapes))
font.setupCharacterMap(cmap)
font.setupGlyf({name: outline(pixels) for name, pixels in shapes.items()})
font.setupHorizontalMetrics({name: ((max((x for x, y in pixels), default=2)+2)*64,
                                   min((x for x, y in pixels), default=0)*64)
                            for name, pixels in shapes.items()})
font.setupHorizontalHeader(ascent=640, descent=-192)
font.setupNameTable({"familyName": "Farm Pixel", "styleName": "Regular",
                     "uniqueFontIdentifier": "FarmPixel-Regular-1", "fullName": "Farm Pixel",
                     "psName": "FarmPixel-Regular"})
font.setupOS2(sTypoAscender=640, sTypoDescender=-192, usWinAscent=1024,
              usWinDescent=320, sCapHeight=512, sxHeight=320)
font.setupPost()
font.setupMaxp()
font.save("Assets/Resources/FarmPixel.ttf")
