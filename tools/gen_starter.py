"""Generates the TermIdentity starter pack (original artwork) and the app icon.

Run:  python tools/gen_starter.py
Out:  assets/starter/icons/*.svg, assets/starter/stickers/*.svg|.gif|.json, src/TermIdentity.App/appicon.png|.ico
"""
import json
import math
import os
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ICONS = ROOT / "assets" / "starter" / "icons"
STICKERS = ROOT / "assets" / "starter" / "stickers"
APP = ROOT / "src" / "TermIdentity.App"

# ---------------------------------------------------------------- icons
# Glyphs drawn on a 24x24 grid, white strokes, placed on a coloured rounded tile.
GLYPHS = {
    "rocket":   ("#6C5CE7", '<path d="M12 2c3 2 5 6 5 10l-2 4H9l-2-4c0-4 2-8 5-10z"/><circle cx="12" cy="9" r="1.6"/><path d="M9 16l-2 4 3-1M15 16l2 4-3-1"/>'),
    "database": ("#0984E3", '<ellipse cx="12" cy="5.5" rx="7" ry="2.8"/><path d="M5 5.5v13c0 1.5 3 2.8 7 2.8s7-1.3 7-2.8v-13M5 12c0 1.5 3 2.8 7 2.8s7-1.3 7-2.8"/>'),
    "hammer":   ("#E17055", '<path d="M4 7l5-4 4 3-2 2 9 9-2 2-9-9-2 2z"/>'),
    "branch":   ("#00B894", '<circle cx="6" cy="5" r="2"/><circle cx="6" cy="19" r="2"/><circle cx="18" cy="8" r="2"/><path d="M6 7v10M18 10c0 4-6 3-11 8"/>'),
    "flame":    ("#D63031", '<path d="M12 2c1 4 6 6 6 12a6 6 0 0 1-12 0c0-3 2-5 3-6 0 2 1 3 2 3 0-4 0-6 1-9z"/>'),
    "terminal": ("#2D3436", '<rect x="2.5" y="4" width="19" height="16" rx="2"/><path d="M6.5 9l3 3-3 3M12 15h5"/>'),
    "cloud":    ("#74B9FF", '<path d="M7 18h10a4 4 0 0 0 0-8 6 6 0 0 0-11.5 1.5A3.3 3.3 0 0 0 7 18z"/>'),
    "server":   ("#636E72", '<rect x="3" y="3.5" width="18" height="7" rx="1.5"/><rect x="3" y="13.5" width="18" height="7" rx="1.5"/><path d="M7 7h.01M7 17h.01"/>'),
    "bug":      ("#00A86B", '<rect x="7.5" y="7" width="9" height="12" rx="4.5"/><path d="M12 7v12M7.5 11H3M21 11h-4.5M7.5 16H4M20 16h-3.5M9 7L7 4M15 7l2-3"/>'),
    "gear":     ("#B2BEC3", '<circle cx="12" cy="12" r="3"/><path d="M12 2v3M12 19v3M2 12h3M19 12h3M4.9 4.9L7 7M17 17l2.1 2.1M4.9 19.1L7 17M17 7l2.1-2.1"/>'),
    "lock":     ("#FDCB6E", '<rect x="5" y="10.5" width="14" height="10" rx="2"/><path d="M8 10.5V7a4 4 0 0 1 8 0v3.5M12 14.5v2"/>'),
    "key":      ("#E1B12C", '<circle cx="8" cy="14" r="4"/><path d="M11 11l9-9M16 6l3 3M14 8l2 2"/>'),
    "globe":    ("#0097E6", '<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c3 3 3 15 0 18M12 3c-3 3-3 15 0 18"/>'),
    "package":  ("#A0522D", '<path d="M3 7.5L12 3l9 4.5v9L12 21l-9-4.5z"/><path d="M3 7.5L12 12l9-4.5M12 12v9"/>'),
    "bolt":     ("#F9CA24", '<path d="M13 2L4 14h7l-1 8 9-12h-7z"/>'),
    "beaker":   ("#9B59B6", '<path d="M9 3v6l-5 9a2 2 0 0 0 2 3h12a2 2 0 0 0 2-3l-5-9V3M8 3h8M7 15h10"/>'),
    "leaf":     ("#27AE60", '<path d="M5 19c0-9 6-14 15-14 0 9-5 15-14 15M5 19l8-8"/>'),
    "heart":    ("#E84393", '<path d="M12 20s-8-5-8-11a4.5 4.5 0 0 1 8-2.5A4.5 4.5 0 0 1 20 9c0 6-8 11-8 11z"/>'),
    "star":     ("#F39C12", '<path d="M12 3l2.7 5.6 6.1.8-4.5 4.2 1.1 6L12 16.7 6.6 19.6l1.1-6L3.2 9.4l6.1-.8z"/>'),
    "moon":     ("#34495E", '<path d="M20 14A8 8 0 1 1 10 4a6.5 6.5 0 0 0 10 10z"/>'),
    "sun":      ("#F1C40F", '<circle cx="12" cy="12" r="4"/><path d="M12 2v2.5M12 19.5V22M2 12h2.5M19.5 12H22M5 5l1.8 1.8M17.2 17.2L19 19M5 19l1.8-1.8M17.2 6.8L19 5"/>'),
    "coffee":   ("#6D4C41", '<path d="M4 9h12v6a5 5 0 0 1-5 5H9a5 5 0 0 1-5-5zM16 11h1.5a2.5 2.5 0 0 1 0 5H16M8 3v3M12 3v3"/>'),
    "music":    ("#FD79A8", '<path d="M9 18V5l11-2v13"/><circle cx="6.5" cy="18" r="2.5"/><circle cx="17.5" cy="16" r="2.5"/>'),
    "chart":    ("#00CEC9", '<path d="M3 20h18M6 16v-5M11 16V7M16 16v-8M20 16V4"/>'),
    "shield":   ("#2980B9", '<path d="M12 2l8 3v6c0 5-3.5 9-8 11-4.5-2-8-6-8-11V5z"/><path d="M8.5 12l2.5 2.5 4.5-5"/>'),
    "bell":     ("#E67E22", '<path d="M6 16V11a6 6 0 0 1 12 0v5l2 2H4zM10 20.5a2 2 0 0 0 4 0"/>'),
}

DOTS = {
    "red": "#E74C3C", "orange": "#E67E22", "yellow": "#F1C40F", "green": "#2ECC71", "teal": "#1ABC9C", "blue": "#3498DB",
    "indigo": "#5B5FC7", "purple": "#9B59B6", "pink": "#FD79A8", "brown": "#8D6E63", "grey": "#95A5A6", "black": "#2D3436",
}

BADGES = {  # text badges
    "num-1": ("1", "#3498DB"), "num-2": ("2", "#2ECC71"), "num-3": ("3", "#E67E22"), "num-4": ("4", "#9B59B6"),
    "num-5": ("5", "#E74C3C"), "num-6": ("6", "#1ABC9C"), "num-7": ("7", "#F1C40F"), "num-8": ("8", "#34495E"),
    "num-9": ("9", "#E84393"), "tag-dev": ("DEV", "#27AE60"), "tag-test": ("QA", "#F39C12"), "tag-prod": ("PRD", "#C0392B"),
}


def tile(color, inner):
    return (
        '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">'
        f'<rect x="2" y="2" width="60" height="60" rx="14" fill="{color}"/>'
        '<rect x="2" y="2" width="60" height="30" rx="14" fill="#fff" opacity=".10"/>'
        f'{inner}</svg>'
    )


def write_icons():
    ICONS.mkdir(parents=True, exist_ok=True)
    for name, (color, glyph) in GLYPHS.items():
        g = ('<g transform="translate(12 12) scale(1.6667)" fill="none" stroke="#fff" stroke-width="1.9" '
             f'stroke-linecap="round" stroke-linejoin="round">{glyph}</g>')
        (ICONS / f"{name}.svg").write_text(tile(color, g), encoding="utf-8")
    for name, color in DOTS.items():
        svg = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">'
               f'<circle cx="32" cy="32" r="28" fill="{color}"/><circle cx="32" cy="32" r="28" fill="none" stroke="#fff" stroke-width="4" opacity=".9"/>'
               '<ellipse cx="25" cy="22" rx="10" ry="6" fill="#fff" opacity=".25"/></svg>')
        (ICONS / f"dot-{name}.svg").write_text(svg, encoding="utf-8")
    for name, (text, color) in BADGES.items():
        size = 36 if len(text) == 1 else 22
        t = (f'<text x="32" y="{32 + size * 0.36:.1f}" text-anchor="middle" font-family="Segoe UI, Helvetica, Arial, sans-serif" '
             f'font-weight="800" font-size="{size}" fill="#fff">{text}</text>')
        (ICONS / f"{name}.svg").write_text(tile(color, t), encoding="utf-8")


# ---------------------------------------------------------------- stickers
# Six original characters x five moods. Sticker look = thick white outline + soft shadow.
CHARACTERS = {
    #          body colour   cheek       eye y   eye dx
    "cat":    ("#F0932B", "#FF7675", 112, 24),
    "dog":    ("#D4A373", "#E17055", 112, 24),
    "robot":  ("#74B9FF", "#A29BFE", 108, 26),
    "ghost":  ("#DCD6F7", "#FD79A8", 100, 22),
    "blob":   ("#55E6C1", "#FF7675", 112, 24),
    "frog":   ("#78E08F", "#FF7675", 76, 34),
}
MOODS = ["happy", "calm", "focused", "alert", "sleepy"]


def body(kind, c):
    if kind == "cat":
        return (f'<path d="M48 70 L56 26 L86 52 Z M152 70 L144 26 L114 52 Z" fill="{c}"/>'
                f'<circle cx="100" cy="112" r="62" fill="{c}"/>'
                '<path d="M56 38 L62 58 L76 52 Z M144 38 L138 58 L124 52 Z" fill="#fff" opacity=".35"/>')
    if kind == "dog":
        return (f'<circle cx="100" cy="112" r="60" fill="{c}"/>'
                f'<ellipse cx="44" cy="100" rx="18" ry="36" fill="#8D6E63" transform="rotate(18 44 100)"/>'
                f'<ellipse cx="156" cy="100" rx="18" ry="36" fill="#8D6E63" transform="rotate(-18 156 100)"/>'
                '<ellipse cx="100" cy="138" rx="26" ry="18" fill="#fff" opacity=".55"/>'
                '<ellipse cx="100" cy="128" rx="9" ry="6" fill="#3d3d3d"/>')
    if kind == "robot":
        return (f'<line x1="100" y1="44" x2="100" y2="24" stroke="#636E72" stroke-width="6"/><circle cx="100" cy="20" r="9" fill="#FF7675"/>'
                f'<rect x="40" y="44" width="120" height="120" rx="28" fill="{c}"/>'
                '<rect x="54" y="80" width="92" height="56" rx="16" fill="#2D3436" opacity=".85"/>'
                f'<rect x="30" y="92" width="12" height="32" rx="5" fill="#636E72"/><rect x="158" y="92" width="12" height="32" rx="5" fill="#636E72"/>')
    if kind == "ghost":
        return (f'<path d="M42 170 V100 a58 58 0 0 1 116 0 V170 l-19 -14 -19 14 -20 -14 -19 14 -20 -14 z" fill="{c}"/>')
    if kind == "blob":
        return (f'<path d="M100 48 C146 44 170 82 166 118 C162 154 136 170 100 168 C60 166 34 150 34 114 C34 78 58 50 100 48 Z" fill="{c}"/>'
                '<ellipse cx="74" cy="76" rx="16" ry="9" fill="#fff" opacity=".45" transform="rotate(-25 74 76)"/>')
    if kind == "frog":
        return (f'<circle cx="66" cy="78" r="26" fill="{c}"/><circle cx="134" cy="78" r="26" fill="{c}"/>'
                f'<ellipse cx="100" cy="124" rx="72" ry="50" fill="{c}"/>'
                '<circle cx="66" cy="78" r="16" fill="#fff"/><circle cx="134" cy="78" r="16" fill="#fff"/>')
    raise ValueError(kind)


def face(kind, mood, cheek, ey, dx):
    lx, rx = 100 - dx, 100 + dx
    ink = "#F5F6FA" if kind == "robot" else "#2D3436"
    mouth_y = ey + 26 if kind != "frog" else 132
    if kind == "robot":
        mouth_y = ey + 18
    s = f'stroke="{ink}" stroke-width="5" stroke-linecap="round" fill="none"'
    out = []
    if mood == "happy":
        out += [f'<path d="M{lx-9} {ey+3} q9 -12 18 0" {s}/>', f'<path d="M{rx-9} {ey+3} q9 -12 18 0" {s}/>',
                f'<path d="M{100-16} {mouth_y-4} q16 18 32 0" {s}/>']
    elif mood == "calm":
        out += [f'<circle cx="{lx}" cy="{ey}" r="6" fill="{ink}"/>', f'<circle cx="{rx}" cy="{ey}" r="6" fill="{ink}"/>',
                f'<path d="M{100-9} {mouth_y} q9 7 18 0" {s}/>']
    elif mood == "focused":
        out += [f'<path d="M{lx-8} {ey} a8 8 0 0 0 16 0 z" fill="{ink}"/>', f'<path d="M{rx-8} {ey} a8 8 0 0 0 16 0 z" fill="{ink}"/>',
                f'<path d="M{lx-10} {ey-8} l18 4 M{rx+10} {ey-8} l-18 4" {s}/>', f'<path d="M{100-10} {mouth_y} h20" {s}/>']
    elif mood == "alert":
        out += [f'<circle cx="{lx}" cy="{ey}" r="10" fill="{ink}"/>', f'<circle cx="{rx}" cy="{ey}" r="10" fill="{ink}"/>',
                f'<circle cx="{lx+3}" cy="{ey-3}" r="3.5" fill="#fff"/>', f'<circle cx="{rx+3}" cy="{ey-3}" r="3.5" fill="#fff"/>',
                f'<ellipse cx="100" cy="{mouth_y+2}" rx="7" ry="9" fill="{ink}"/>',
                '<g transform="translate(168 20)"><circle r="17" fill="#E74C3C" stroke="#fff" stroke-width="5"/>'
                '<path d="M0 -8 v9" stroke="#fff" stroke-width="5" stroke-linecap="round"/><circle cy="8" r="3" fill="#fff"/></g>']
    elif mood == "sleepy":
        out += [f'<path d="M{lx-9} {ey} h18" {s}/>', f'<path d="M{rx-9} {ey} h18" {s}/>',
                f'<ellipse cx="100" cy="{mouth_y}" rx="5" ry="4" fill="{ink}"/>',
                '<text x="150" y="44" font-family="Segoe UI, Arial, sans-serif" font-weight="800" font-size="30" fill="#74B9FF" stroke="#fff" stroke-width="2">z</text>'
                '<text x="170" y="22" font-family="Segoe UI, Arial, sans-serif" font-weight="800" font-size="20" fill="#74B9FF" stroke="#fff" stroke-width="2">z</text>']
    if kind != "robot" and mood in ("happy", "calm", "sleepy"):
        out += [f'<ellipse cx="{lx-14}" cy="{ey+16}" rx="10" ry="6" fill="{cheek}" opacity=".55"/>',
                f'<ellipse cx="{rx+14}" cy="{ey+16}" rx="10" ry="6" fill="{cheek}" opacity=".55"/>']
    return "".join(out)


def sticker_svg(kind, mood):
    color, cheek, ey, dx = CHARACTERS[kind]
    b = body(kind, color)
    return ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 200">'
            '<ellipse cx="100" cy="186" rx="62" ry="9" fill="#000" opacity=".18"/>'
            # sticker border: the body again, fat white stroke, underneath
            f'<g stroke="#fff" stroke-width="14" stroke-linejoin="round" fill="#fff">{b}</g>'
            f'{b}{face(kind, mood, cheek, ey, dx)}</svg>')


def write_stickers():
    STICKERS.mkdir(parents=True, exist_ok=True)
    for kind in CHARACTERS:
        for mood in MOODS:
            (STICKERS / f"{kind}-{mood}.svg").write_text(sticker_svg(kind, mood), encoding="utf-8")


def write_animated():
    """Bouncing blob GIF (PIL) + pulsing heart Lottie, samples for the animated formats."""
    from PIL import Image, ImageDraw
    frames = []
    n = 24
    for i in range(n):
        t = i / n
        bounce = abs(math.sin(t * math.pi))
        squash = 1 + 0.18 * (1 - bounce)
        im = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        cy = 170 - 80 * bounce
        rx, ry = 70 * squash, 70 / squash
        d.ellipse((128 - 50 * (1 - 0.4 * bounce), 236, 128 + 50 * (1 - 0.4 * bounce), 248), fill=(0, 0, 0, 50))
        d.ellipse((128 - rx - 8, cy - ry - 8, 128 + rx + 8, cy + ry + 8), fill=(255, 255, 255, 255))
        d.ellipse((128 - rx, cy - ry, 128 + rx, cy + ry), fill=(85, 230, 193, 255))
        for ex in (-24, 24):
            d.ellipse((128 + ex - 7, cy - 14, 128 + ex + 7, cy), fill=(45, 52, 54, 255))
        d.arc((128 - 16, cy - 2, 128 + 16, cy + 22), 20, 160, fill=(45, 52, 54, 255), width=5)
        frames.append(im)
    frames[0].save(STICKERS / "blob-bounce.gif", save_all=True, append_images=frames[1:], duration=45, loop=0, disposal=2)

    # Minimal Lottie: heart shape scaling 100→115→100 over 1s, 30 fps
    # vertices: bottom tip, left lobe, top dip, right lobe. i/o = tangent handles relative to vertex.
    heart = {"ty": "sh", "ks": {"a": 0, "k": {"c": True,
        "v": [[0, 60], [-60, -10], [0, -35], [60, -10]],
        "i": [[0, 0], [0, 35], [-25, -35], [0, -45]],
        "o": [[0, 0], [0, -45], [25, -35], [0, 35]]}}}
    lottie = {
        "v": "5.7.0", "fr": 30, "ip": 0, "op": 30, "w": 200, "h": 200, "nm": "heart-pulse", "ddd": 0, "assets": [],
        "layers": [{
            "ddd": 0, "ind": 1, "ty": 4, "nm": "heart", "sr": 1, "ip": 0, "op": 30, "st": 0, "bm": 0,
            "ks": {
                "o": {"a": 0, "k": 100}, "r": {"a": 0, "k": 0}, "p": {"a": 0, "k": [100, 105, 0]}, "a": {"a": 0, "k": [0, 0, 0]},
                "s": {"a": 1, "k": [
                    {"t": 0, "s": [100, 100, 100], "i": {"x": [0.5], "y": [1]}, "o": {"x": [0.5], "y": [0]}},
                    {"t": 10, "s": [118, 118, 100], "i": {"x": [0.5], "y": [1]}, "o": {"x": [0.5], "y": [0]}},
                    {"t": 30, "s": [100, 100, 100]}]},
            },
            "shapes": [{"ty": "gr", "nm": "g", "it": [
                heart,
                {"ty": "st", "c": {"a": 0, "k": [1, 1, 1, 1]}, "o": {"a": 0, "k": 100}, "w": {"a": 0, "k": 14}, "lc": 2, "lj": 2},
                {"ty": "fl", "c": {"a": 0, "k": [0.91, 0.26, 0.58, 1]}, "o": {"a": 0, "k": 100}, "r": 1},
                {"ty": "tr", "p": {"a": 0, "k": [0, 0]}, "a": {"a": 0, "k": [0, 0]}, "s": {"a": 0, "k": [100, 100]}, "r": {"a": 0, "k": 0}, "o": {"a": 0, "k": 100}},
            ]}],
        }],
    }
    (STICKERS / "heart-pulse.json").write_text(json.dumps(lottie), encoding="utf-8")


def write_app_icon():
    from PIL import Image, ImageDraw
    S = 1024
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((64, 120, 900, 900), radius=150, fill=(45, 52, 54, 255))
    d.rounded_rectangle((64, 120, 900, 300), radius=150, fill=(99, 110, 114, 255))
    d.rectangle((64, 230, 900, 300), fill=(45, 52, 54, 255))
    for i, c in enumerate([(255, 118, 117), (253, 203, 110), (85, 239, 196)]):
        d.ellipse((150 + i * 90, 175, 200 + i * 90, 225), fill=c + (255,))
    w = 52
    d.line([(200, 450), (340, 560), (200, 670)], fill=(85, 239, 196, 255), width=w, joint="curve")
    d.line([(400, 680), (600, 680)], fill=(223, 230, 233, 255), width=w)
    # sticker star, top-right, with white border
    cx, cy, R, r = 790, 300, 210, 95
    pts = []
    for k in range(10):
        a = -math.pi / 2 + k * math.pi / 5
        rad = R if k % 2 == 0 else r
        pts.append((cx + rad * math.cos(a), cy + rad * math.sin(a)))
    d.polygon(pts, fill=(255, 255, 255, 255))
    pts2 = [(cx + (p[0] - cx) * 0.8, cy + (p[1] - cy) * 0.8) for p in pts]
    d.polygon(pts2, fill=(253, 203, 110, 255))
    im = im.resize((256, 256), Image.LANCZOS)
    im.save(APP / "appicon.png")
    im.save(APP / "appicon.ico", sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])


if __name__ == "__main__":
    write_icons()
    write_stickers()
    write_animated()
    write_app_icon()
    print(f"icons: {len(list(ICONS.iterdir()))}  stickers: {len(list(STICKERS.iterdir()))}")
