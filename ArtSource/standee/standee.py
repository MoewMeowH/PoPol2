"""단색 배경의 말 그림 하나를 게임에 넣을 파일 셋으로 만든다.

사용: python standee.py <원본 그림> <말 이름> [--brown]
  말 이름: Pawn · Knight · Bishop · Rook · Queen · King
  --brown: 몸의 붉은 주황을 갈색으로 낮춘다 (적의 빨간 천과 헷갈리지 않게. 지금은 나이트만)

나오는 것 (Game/Assets/View/Standee/):
  <이름>.png       종이 테두리를 두른 그림 (내 편)
  <이름>Enemy.png  파란 천만 빨강으로 바꾼 그림 (적)
  <이름>.json      오린 외곽선과 삼각형 (높이 1, 밑동 가운데가 원점)
다음은 Unity 메뉴 [ChessRogue > 말 그림 굽기].

그림 조건: 배경은 말에 없는 한 가지 색, 말마다 파란 천이 있고 그 밖에는 파랑이 없을 것.
필요한 것: Python 3, opencv-python, numpy
"""
import argparse
import json
from pathlib import Path

import cv2
import numpy as np

OUT = Path(__file__).resolve().parents[2] / "Game/Assets/View/Standee"
KINDS = ["Pawn", "Knight", "Bishop", "Rook", "Queen", "King"]
SIZE = 1024
MARGIN = 48
BORDER = 20  # 종이 테두리 폭 (1254px 그림 기준)
BACKGROUND_TOLERANCE = 20
PAPER = np.array([232, 245, 250], np.uint8)  # BGR
ENEMY_HUE = 3


def cut(image):
    """배경을 걷어 종이색으로 채운 그림, 외곽선(픽셀), 밑동 가운데 x를 돌려준다."""
    lab = cv2.cvtColor(image.astype(np.float32) / 255, cv2.COLOR_BGR2LAB)
    edge = np.concatenate([lab[:4].reshape(-1, 3), lab[:, :4].reshape(-1, 3), lab[:, -4:].reshape(-1, 3)])
    diff = lab - np.median(edge, 0)
    # 바닥 그림자(밝기 차)는 배경으로 치려고 밝기를 덜 본다.
    near = (np.sqrt((diff[..., 0] * .5) ** 2 + diff[..., 1] ** 2 + diff[..., 2] ** 2) < BACKGROUND_TOLERANCE).astype(np.uint8)

    _, labels = cv2.connectedComponents(near, connectivity=4)
    outside = np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1]]))
    body = (~np.isin(labels, outside[outside > 0])).astype(np.uint8)
    body = cv2.morphologyEx(body, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    _, labels, stats, _ = cv2.connectedComponentsWithStats(body)
    areas = stats[1:, 4]
    lost = sorted(int(a) for a in np.sort(areas)[:-1] if a > 400)
    if lost:
        print(f"[주의] 몸과 떨어져 버려진 조각 {len(lost)}개: {lost}px")
    body = (labels == 1 + np.argmax(areas)).astype(np.uint8)

    # 배경색이 섞인 가장자리는 안쪽의 가장 가까운 색으로 덮는다.
    hole = near.astype(bool) & (body > 0)
    core = cv2.erode(body & (~hole).astype(np.uint8), np.ones((5, 5), np.uint8))
    _, nearest = cv2.distanceTransformWithLabels(1 - core, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
    ys, xs = np.nonzero(core)
    source = np.zeros((nearest.max() + 1, 2), int)
    source[nearest[ys, xs]] = np.c_[ys, xs]
    source = source[nearest]
    art = image[source[..., 0], source[..., 1]]
    art[core > 0] = image[core > 0]
    alpha = cv2.GaussianBlur(((body > 0) & ~hole).astype(np.float32), (0, 0), 1.0)[..., None]
    art = (art * alpha + PAPER * (1 - alpha)).astype(np.uint8)

    shape = cv2.dilate(body, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * BORDER + 1,) * 2))
    foot_y = np.nonzero(body.any(1))[0].max()
    foot = np.nonzero(body[foot_y - 15:foot_y + 1].any(0))[0]
    # 받침에 꽂는 밑동
    shape[foot_y - 10:foot_y + 30, foot.min():foot.max() + 1] = 1
    shape[foot_y + 30:] = 0
    shape = (cv2.GaussianBlur(shape.astype(np.float32), (0, 0), 5) > .5).astype(np.uint8)
    contours, _ = cv2.findContours(shape, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    outline = cv2.approxPolyDP(max(contours, key=cv2.contourArea), 1.2, True)[:, 0].astype(float)
    x, y = outline[:, 0], outline[:, 1]
    if np.sum(x * np.roll(y, -1) - np.roll(x, -1) * y) < 0:
        outline = outline[::-1]
    return art, outline, (foot.min() + foot.max()) / 2


def triangulate(points):
    """귀 자르기. 외곽선이 수백 점이라 느린 방법으로도 충분하다."""
    def cross(a, b, c):
        return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])

    left, triangles = list(range(len(points))), []
    while len(left) > 3:
        corners = [(left[k - 1], left[k], left[(k + 1) % len(left)]) for k in range(len(left))]
        for k, (i, j, l) in enumerate(corners):
            a, b, c = points[i], points[j], points[l]
            if cross(a, b, c) <= 1e-9:
                continue
            if any(cross(a, b, points[q]) >= 0 and cross(b, c, points[q]) >= 0 and cross(c, a, points[q]) >= 0
                   for q in left if q not in (i, j, l)):
                continue
            triangles += [i, j, l]
            left.pop(k)
            break
        else:
            # 거의 한 줄로 선 점만 남으면 가장 납작한 점을 버린다.
            left.pop(int(np.argmin([abs(cross(points[i], points[j], points[l])) for i, j, l in corners])))
    return triangles + left


def lower_red(hsv):
    hsv = hsv.astype(np.float32)
    mask = ((hsv[..., 0] < 17) & (hsv[..., 1] > 125)).astype(np.float32)
    mask = cv2.GaussianBlur(mask, (0, 0), 1)
    hsv[..., 0] += 3 * mask
    hsv[..., 1] *= 1 - .27 * mask
    hsv[..., 2] *= 1 - .10 * mask
    return hsv.clip(0, 255).astype(np.uint8)


def save(path, image):
    image = cv2.resize(image, (SIZE, SIZE), interpolation=cv2.INTER_AREA)
    cv2.imencode(".png", image)[1].tofile(path)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("source")
    parser.add_argument("kind", choices=KINDS)
    parser.add_argument("--brown", action="store_true")
    parser.add_argument("--out", type=Path, default=OUT)
    args = parser.parse_args()

    # imread는 한글 경로를 못 연다.
    image = cv2.imdecode(np.fromfile(args.source, np.uint8), cv2.IMREAD_COLOR)
    height, width = image.shape[:2]
    if height != width:
        parser.error(f"정사각형 그림이어야 합니다: {width}x{height}")
    image = cv2.copyMakeBorder(image, *[MARGIN] * 4, cv2.BORDER_REPLICATE)
    side = image.shape[0]
    art, outline, foot_x = cut(image)

    if args.brown:
        art = cv2.cvtColor(lower_red(cv2.cvtColor(art, cv2.COLOR_BGR2HSV)), cv2.COLOR_HSV2BGR)
    save(args.out / f"{args.kind}.png", art)

    hsv = cv2.cvtColor(art, cv2.COLOR_BGR2HSV)
    cloth = (hsv[..., 0] > 95) & (hsv[..., 0] < 130) & (hsv[..., 1] > 90)
    hsv[..., 0][cloth] = ENEMY_HUE
    save(args.out / f"{args.kind}Enemy.png", cv2.cvtColor(hsv, cv2.COLOR_HSV2BGR))

    top, bottom = outline[:, 1].min(), outline[:, 1].max()
    tall = bottom - top
    json.dump(dict(
        xy=[round(float(v), 5) for x, y in outline for v in ((x - foot_x) / tall, (bottom - y) / tall)],
        uv=[round(float(v), 5) for x, y in outline for v in (x / side, 1 - y / side)],
        tri=triangulate(outline)), open(args.out / f"{args.kind}.json", "w"))
    print(f"{args.kind}: 꼭짓점 {len(outline)}, 천 {cloth.sum()}px")
    if cloth.sum() < 10000:
        print("[주의] 파란 천이 거의 없어 편을 구별하기 어렵습니다.")


if __name__ == "__main__":
    main()
