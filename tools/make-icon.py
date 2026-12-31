# SPDX-License-Identifier: GPL-3.0-or-later
# Draws the application icon. Run from the repository root: python tools/make-icon.py (needs Pillow).
from PIL import Image, ImageDraw

S = 1024
OUT = "src/OpenUSBStudio.App/"


def draw(detailed):
    ramp = Image.new("RGB", (1, S))
    top, bottom = (38, 132, 255), (84, 56, 214)
    for y in range(S):
        ramp.putpixel((0, y), tuple(round(a + (b - a) * y / (S - 1)) for a, b in zip(top, bottom)))
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle((32, 32, S - 32, S - 32), radius=220, fill=255)
    icon = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    icon.paste(ramp.resize((S, S)), (0, 0), mask)

    d = ImageDraw.Draw(icon)
    white, dark, green = (255, 255, 255, 255), (38, 46, 110, 255), (94, 234, 170, 255)
    if detailed:
        d.rounded_rectangle((340, 130, 684, 420), radius=28, fill=white)       # metal shell
        d.rounded_rectangle((414, 214, 478, 308), radius=10, fill=dark)        # contact holes
        d.rounded_rectangle((546, 214, 610, 308), radius=10, fill=dark)
        d.rounded_rectangle((270, 388, 754, 712), radius=72, fill=white)       # body
        d.rounded_rectangle((462, 690, 562, 900), radius=50, fill=white)       # cable
        trace = [(322, 560), (420, 560), (468, 468), (548, 652), (598, 560), (702, 560)]
        d.line(trace, fill=dark, width=54, joint="curve")
        d.line(trace, fill=green, width=26, joint="curve")
        for x, y in (trace[0], trace[-1]):
            d.ellipse((x - 27, y - 27, x + 27, y + 27), fill=dark)
            d.ellipse((x - 13, y - 13, x + 13, y + 13), fill=green)
    else:  # 16-24 px: fewer, thicker shapes
        d.rounded_rectangle((312, 120, 712, 450), radius=24, fill=white)
        d.rectangle((394, 216, 476, 330), fill=dark)
        d.rectangle((548, 216, 630, 330), fill=dark)
        d.rounded_rectangle((216, 420, 808, 780), radius=80, fill=white)
        d.rectangle((446, 740, 578, 930), fill=white)
        d.rounded_rectangle((300, 560, 724, 648), radius=44, fill=green)
    return icon


full, small = draw(True), draw(False)
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
frames = [(small if n <= 24 else full).resize((n, n), Image.LANCZOS) for n in sizes]
frames[-1].save(OUT + "app.ico", sizes=[(n, n) for n in sizes], append_images=frames[:-1])
frames[-1].save(OUT + "icon.png")
