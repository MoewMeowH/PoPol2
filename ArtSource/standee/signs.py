"""받침 위 이동 무늬 표, 말 위 배지, 판 위 표시 그림을 만든다.

사용: python signs.py
나오는 것: Game/Assets/View/Standee/Move<말 이름>.png · Badge<이름>.png · Game/Assets/View/Board/Mark<이름>.png
필요한 것: Python 3, Pillow
"""
from pathlib import Path

from PIL import Image, ImageDraw

VIEW = Path(__file__).resolve().parents[2] / "Game/Assets/View"
INK, PAPER, CENTER = (62, 48, 38, 255), (255, 253, 246, 255), (200, 140, 60, 255)
NOW, DANGER, OWN, FOE, SHIELD, TEXT = "#FFC53D", "#B3247E", "#2662BE", "#C43A30", "#0E8C88", "#3E342C"
WHITE = (255, 255, 255, 255)

STRAIGHT = [(1, 0), (-1, 0), (0, 1), (0, -1)]
DIAGONAL = [(1, 1), (1, -1), (-1, 1), (-1, -1)]
LEAPS = [(sx * x, sy * y) for x, y in ((2, 1), (1, 2)) for sx in (1, -1) for sy in (1, -1)]
# 말마다 (그림에 담는 칸 반지름, 끝까지 가는 방향, 그 칸으로만 가는 칸)
MOVES = {
    "Pawn": (1.9, [], [(0, 1), (1, 1), (-1, 1)]),
    "Knight": (3, [], LEAPS),
    "Bishop": (2, DIAGONAL, []),
    "Rook": (2, STRAIGHT, []),
    "Queen": (2, STRAIGHT + DIAGONAL, []),
    "King": (1.45, [], STRAIGHT + DIAGONAL),
}


def move_sign(kind):
    size = 512
    radius, lines, dots = MOVES[kind]
    image = Image.new("RGBA", (size, size))
    draw = ImageDraw.Draw(image)
    draw.ellipse([4, 4, size - 4, size - 4], fill=PAPER)
    unit = size / 2 * .7 / radius
    middle_y = size / 2 + (size * .13 if kind == "Pawn" else 0)
    width = size * .075

    def at(x, y):
        return size / 2 + x * unit, middle_y - y * unit

    def dot(center, r):
        draw.ellipse([center[0] - r, center[1] - r, center[0] + r, center[1] + r], fill=INK)

    for x, y in lines:
        n = radius / (x * x + y * y) ** .5
        draw.line([at(0, 0), at(x * n, y * n)], fill=INK, width=int(width))
        dot(at(x * n, y * n), width / 2)
    for x, y in dots:
        dot(at(x, y), size * (.1 if kind == "Pawn" else .075))
    cx, cy = at(0, 0)
    r = size * .085
    draw.rectangle([cx - r, cy - r, cx + r, cy + r], fill=CENTER)
    return image


def color(hex_color, alpha=255):
    return tuple(int(hex_color[i:i + 2], 16) for i in (1, 3, 5)) + (alpha,)


def badge(fill, with_shield):
    size = 512
    image = Image.new("RGBA", (size, size))
    draw = ImageDraw.Draw(image)
    draw.ellipse([4, 4, size - 5, size - 5], fill=WHITE)
    draw.ellipse([42, 42, size - 43, size - 43], fill=color(fill))
    if with_shield:
        # 24칸 모눈에 그린 방패: 위 꼭짓점에서 왼쪽 아래로, 아래쪽은 곡선.
        def curve(a, b, c, d):
            return [tuple((1 - t) ** 3 * a[i] + 3 * (1 - t) ** 2 * t * b[i] + 3 * (1 - t) * t * t * c[i] + t ** 3 * d[i]
                          for i in (0, 1)) for t in (k / 16 for k in range(17))]
        points = [(12, 2), (20, 5)] + curve((20, 11), (20, 16.5), (16.5, 20), (12, 22)) \
            + curve((12, 22), (7.5, 20), (4, 16.5), (4, 11)) + [(4, 5)]
        scale = size * .56 / 24
        draw.polygon([(size / 2 + (x - 12) * scale, size / 2 + (y - 12) * scale) for x, y in points], fill=WHITE)
    return image.resize((128, 128), Image.LANCZOS)


def cell(draw_on, width=1, height=1):
    """한 칸이 256픽셀인 투명 그림."""
    image = Image.new("RGBA", (256 * width, 256 * height))
    draw_on(ImageDraw.Draw(image))
    return image


def box(inset):
    return [inset, inset, 255 - inset, 255 - inset]


def danger():
    inner = Image.new("RGBA", (240, 240), color(DANGER, 40))
    draw = ImageDraw.Draw(inner)
    for t in range(-256, 256, 44):
        draw.line([(t, 256), (t + 256, 0)], fill=color(DANGER, 180), width=12)
    draw.rectangle([0, 0, 239, 239], outline=color(DANGER), width=9)
    image = Image.new("RGBA", (256, 256))
    image.paste(inner, (8, 8))
    return image


def move_dot(draw):
    draw.ellipse(box(82), fill=WHITE)
    draw.ellipse(box(94), fill=color(TEXT))


def capture(draw):
    draw.rectangle(box(8), outline=WHITE, width=20)
    draw.rectangle(box(12), outline=color(TEXT), width=12)


MARKS = {
    "Move": lambda: cell(move_dot),
    "Capture": lambda: cell(capture),
    "Danger": danger,
    "Turn": lambda: cell(lambda d: d.rectangle(box(4), fill=color(NOW), outline=WHITE, width=8)),
    "Origin": lambda: cell(lambda d: d.rectangle(box(18), outline=color(NOW), width=14)),
    "Trail": lambda: cell(lambda d: d.ellipse(box(8), fill=color(NOW), outline=color(TEXT), width=20)),
    "Drop": lambda: cell(lambda d: d.rectangle(box(8), fill=(255, 255, 255, 110), outline=WHITE, width=14)),
    "KingShield": lambda: cell(lambda d: d.rectangle(box(8), fill=color(OWN, 95), outline=color(OWN, 210), width=5)),
    "Home": lambda: cell(lambda d: d.rectangle([4, 4, 2043, 507], outline=color(OWN), width=16), 8, 2),
}

if __name__ == "__main__":
    for name in MOVES:
        move_sign(name).resize((256, 256), Image.LANCZOS).save(VIEW / f"Standee/Move{name}.png")
    badge(SHIELD, True).save(VIEW / "Standee/BadgeShield.png")
    badge(FOE, False).save(VIEW / "Standee/BadgeCapture.png")
    for name, make in MARKS.items():
        make().save(VIEW / f"Board/Mark{name}.png")
