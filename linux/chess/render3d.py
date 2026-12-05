"""Real 3D pieces (the "3D Real" set), done with a small ray tracer - no image files.
The camera looks at the piece slightly from above. Pawn, rook, bishop, queen and king are solids
of revolution plus a few spheres and rods; the knight's head is its glyph "inflated" into 3D.
Port of src/Render3D.cs, vectorized with numpy (without numpy the plain 3D look is used)."""
from __future__ import annotations

import math
import threading
from typing import Dict, List, Tuple

from PySide6.QtCore import QPointF, QRectF, Qt
from PySide6.QtGui import QBrush, QColor, QGradient, QImage, QPainter, QRadialGradient

from . import rules
from .theme import C

try:
    import numpy as np
except ImportError:  # pragma: no cover
    np = None


def available() -> bool:
    return np is not None


# ---------------------------------------------------------------- shapes (vectorized)

class Lathe:
    N = 1200

    def __init__(self, *pts, cut=None):
        ys, rs = list(pts[0::2]), list(pts[1::2])
        self.y0, self.y1 = ys[0], ys[-1]
        n = self.N
        self.radius = np.array([self._spline(ys, rs, self.y0 + (self.y1 - self.y0) * k / n)
                                for k in range(n + 1)], dtype=np.float32)
        slope = np.zeros(n + 1, dtype=np.float32)
        for k in range(n + 1):
            a, b = max(0, k - 2), min(n, k + 2)
            slope[k] = (self.radius[b] - self.radius[a]) / ((self.y1 - self.y0) * (b - a) / n)
        self.slope = slope
        self.cut = cut

    @staticmethod
    def _spline(ys, rs, y):
        i = 0
        while i < len(ys) - 2 and y > ys[i + 1]:
            i += 1
        t = max(0.0, min(1.0, (y - ys[i]) / max(1e-6, ys[i + 1] - ys[i])))
        p0, p1, p2, p3 = rs[max(0, i - 1)], rs[i], rs[i + 1], rs[min(len(rs) - 1, i + 2)]
        t2, t3 = t * t, t * t * t
        return 0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3)

    def _index(self, y):
        k = ((y - self.y0) / (self.y1 - self.y0) * self.N + 0.5).astype(np.int32)
        return np.clip(k, 0, self.N)

    def inside(self, x, y, z):
        r = self.radius[self._index(y)]
        res = (y >= self.y0) & (y <= self.y1) & (r > 0) & (x * x + z * z < r * r)
        if self.cut is not None:
            res &= ~self.cut(x, y, z)
        return res

    def normal(self, x, y, z):
        k = self._index(y)
        rho = np.sqrt(x * x + z * z) + 1e-6
        nx, ny, nz = x / rho, -self.slope[k], z / rho
        flat = (y - self.y0 < 0.004) & (rho < self.radius[k] * 0.97)  # flat top (rook)
        nx, ny, nz = np.where(flat, 0, nx), np.where(flat, -1, ny), np.where(flat, 0, nz)
        l = np.sqrt(nx * nx + ny * ny + nz * nz)
        return nx / l, ny / l, nz / l


class Sphere:
    def __init__(self, cx, cy, cz, r):
        self.cx, self.cy, self.cz, self.r = cx, cy, cz, r

    def inside(self, x, y, z):
        dx, dy, dz = x - self.cx, y - self.cy, z - self.cz
        return dx * dx + dy * dy + dz * dz < self.r * self.r

    def normal(self, x, y, z):
        dx, dy, dz = x - self.cx, y - self.cy, z - self.cz
        l = np.sqrt(dx * dx + dy * dy + dz * dz) + 1e-6
        return dx / l, dy / l, dz / l


class Rod:
    """Horizontal rod along x (arm of the king's cross)."""

    def __init__(self, cy, half, r):
        self.cy, self.half, self.r = cy, half, r

    def inside(self, x, y, z):
        dy = y - self.cy
        return (np.abs(x) < self.half) & (dy * dy + z * z < self.r * self.r)

    def normal(self, x, y, z):
        dy = y - self.cy
        l = np.sqrt(dy * dy + z * z) + 1e-6
        nx = np.where(np.abs(x) > self.half - self.r * 0.5, np.sign(x) * 0.6, 0.0)
        ny, nz = dy / l, z / l
        n = np.sqrt(nx * nx + ny * ny + nz * nz)
        return nx / n, ny / n, nz / n


def _foot():
    return Lathe(0.80, 0.20, 0.85, 0.25, 0.885, 0.27, 0.925, 0.28, 0.965, 0.27, 1.0, 0.245)


def _rook_cut(x, y, z):
    ang = np.arctan2(x, z) + math.pi / 4   # notch centred in front
    m = ang - np.floor(ang / (math.pi / 2)) * (math.pi / 2)
    return (y <= 0.115) & (np.abs(m - math.pi / 4) < 0.3)


def _build(t: int) -> list:
    s = []
    if t == rules.P:
        s += [Sphere(0, 0.25, 0, 0.135),
              Lathe(0.36, 0.06, 0.40, 0.155, 0.43, 0.155, 0.46, 0.08, 0.56, 0.10, 0.68, 0.15, 0.78, 0.20, 0.82, 0.21)]
    elif t == rules.R:
        s.append(Lathe(0.05, 0.21, 0.17, 0.21, 0.20, 0.17, 0.24, 0.15, 0.40, 0.145, 0.58, 0.155, 0.72, 0.19,
                       0.81, 0.22, cut=_rook_cut))
    elif t == rules.B:
        s += [Sphere(0, 0.075, 0, 0.045),
              Lathe(0.10, 0.03, 0.14, 0.10, 0.21, 0.145, 0.29, 0.135, 0.35, 0.09, 0.38, 0.05),
              Lathe(0.37, 0.06, 0.40, 0.14, 0.43, 0.14, 0.46, 0.075, 0.58, 0.095, 0.70, 0.14, 0.78, 0.19, 0.82, 0.21)]
    elif t == rules.Q:
        s.append(Sphere(0, 0.06, 0, 0.05))
        for i in range(8):
            a = i * math.pi / 4
            s.append(Sphere(math.sin(a) * 0.16, 0.12, math.cos(a) * 0.16, 0.035))
        s += [Lathe(0.11, 0.11, 0.16, 0.175, 0.20, 0.17, 0.26, 0.14, 0.33, 0.10, 0.37, 0.09),
              Lathe(0.36, 0.08, 0.39, 0.16, 0.42, 0.16, 0.45, 0.09, 0.58, 0.105, 0.70, 0.15, 0.78, 0.20, 0.82, 0.22)]
    elif t == rules.K:
        s += [Lathe(0.0, 0.032, 0.02, 0.034, 0.15, 0.034, 0.17, 0.03), Rod(0.065, 0.085, 0.032),
              Lathe(0.14, 0.09, 0.18, 0.175, 0.22, 0.175, 0.28, 0.145, 0.34, 0.105, 0.38, 0.095),
              Lathe(0.37, 0.085, 0.40, 0.165, 0.43, 0.165, 0.46, 0.095, 0.58, 0.11, 0.70, 0.155, 0.78, 0.205, 0.82, 0.225)]
    s.append(_foot())
    return s


# ---------------------------------------------------------------- camera and light

TILT = 0.40
DY, DZ = math.sin(TILT), -math.cos(TILT)    # view direction (0, DY, DZ)
UY, UZ = -math.cos(TILT), -math.sin(TILT)   # screen "up" in the scene


def _norm(x, y, z):
    l = math.sqrt(x * x + y * y + z * z)
    return x / l, y / l, z / l


KEY, FILL = _norm(-0.55, -0.75, 0.45), _norm(0.7, -0.2, 0.5)


def _shade(color: QColor, nx, ny, nz, occ):
    """ARGB pixels for the normals (numpy arrays)."""
    vx, vy, vz = 0.0, -DY, -DZ
    sky = (1 - ny) * 0.5
    amb = 0.10 + 0.24 * sky
    key = np.maximum(0, nx * KEY[0] + ny * KEY[1] + nz * KEY[2])
    fill = np.maximum(0, nx * FILL[0] + ny * FILL[1] + nz * FILL[2])
    hx, hy, hz = KEY[0] + vx, KEY[1] + vy, KEY[2] + vz
    hl = math.sqrt(hx * hx + hy * hy + hz * hz)
    nh = np.maximum(0, (nx * hx + ny * hy + nz * hz) / hl)
    spec = nh ** 55 * 1.1 + nh ** 8 * 0.16
    nv = np.maximum(0, nx * vx + ny * vy + nz * vz)
    fresnel = (1 - nv) ** 4 * 0.35
    light = (amb + 0.95 * key + 0.16 * fill) * occ
    add = 255 * (spec + fresnel * sky)
    cl = lambda v: np.clip(v, 0, 255).astype(np.uint32)
    r, g, b = cl(color.red() * light + add), cl(color.green() * light + add), cl(color.blue() * light + add * 0.95)
    return (np.uint32(255) << 24) | (r << 16) | (g << 8) | b


# ---------------------------------------------------------------- rendering + cache

RES = 220
TOP, HEIGHT = 0.05, 0.88
_cache: Dict[Tuple[int, int], QImage] = {}
_lock = threading.RLock()


def _render(t: int, color: QColor) -> QImage:
    S = RES
    shapes = [_foot()] if t == rules.N else _build(t)
    max_r, cy, step = 0.3, 0.52, 0.006
    q = (np.arange(S, dtype=np.float32) + 0.5) / S - 0.5
    sx = np.tile(q / HEIGHT, S)               # per pixel, row-major
    sy = np.repeat(q / HEIGHT, S)
    ox = sx
    oy = cy - sy * UY - 2 * DY
    oz = -sy * UZ - 2 * DZ
    t0, t1 = (oz - max_r) / -DZ, (oz + max_r) / -DZ
    ok = np.abs(sx) <= max_r
    hit = np.full(S * S, -1, dtype=np.int32)
    hit_t = np.zeros(S * S, dtype=np.float32)
    steps = int(math.ceil((t1.max() - t0.min()) / step)) + 2
    for k in range(steps):
        tt = t0 + k * step
        act = ok & (hit < 0) & (tt <= t1)
        if not act.any():
            if (t0 + k * step > t1).all():
                break
            continue
        idx = np.nonzero(act)[0]
        x, y, z = ox[idx], oy[idx] + tt[idx] * DY, oz[idx] + tt[idx] * DZ
        valid = (y >= -0.05) & (y <= 1.01)
        free = valid.copy()
        for si, sh in enumerate(shapes):
            if not free.any():
                break
            ins = free & sh.inside(x, y, z)
            if ins.any():
                hit[idx[ins]] = si
                hit_t[idx[ins]] = tt[idx[ins]]
                free &= ~ins
    px = np.zeros(S * S, dtype=np.uint32)
    for si, sh in enumerate(shapes):
        idx = np.nonzero(hit == si)[0]
        if len(idx) == 0:
            continue
        lo, hi = hit_t[idx] - step, hit_t[idx].copy()
        for _ in range(10):  # refine the surface position
            mid = (lo + hi) / 2
            ins = sh.inside(ox[idx], oy[idx] + mid * DY, oz[idx] + mid * DZ)
            hi, lo = np.where(ins, mid, hi), np.where(ins, lo, mid)
        hx, hy, hz = ox[idx], oy[idx] + hi * DY, oz[idx] + hi * DZ
        nx, ny, nz = sh.normal(hx, hy, hz)
        occ = 1 - np.maximum(0, hy - 0.93) * 4
        px[idx] = _shade(color, nx, ny, nz, occ)
    px = px.reshape(S, S)
    if t == rules.N:
        _knight_body(px, S, color)
    img = QImage(px.astype(np.uint32).tobytes(), S, S, S * 4, QImage.Format_ARGB32)
    return img.copy()


def _knight_body(px, S: int, color: QColor) -> None:
    """The knight's head and body: its glyph silhouette, inflated into 3D, standing on the foot."""
    from . import gfx
    m = QImage(S, S, QImage.Format_ARGB32)
    m.fill(Qt.transparent)
    g = QPainter(m)
    g.setRenderHint(QPainter.Antialiasing)
    path = gfx.silhouette(gfx.SOLID[4], QRectF(0, 0, S, S))
    gb = path.boundingRect()
    top, bottom = S * 0.04, S * 0.80
    scale = (bottom - top) / gb.height()
    g.translate(S / 2, top)
    g.scale(scale, scale)
    g.translate(-(gb.x() + gb.width() / 2), -gb.y())
    g.fillPath(path, C(255, 255, 255))
    g.end()
    a = np.frombuffer(m.constBits(), dtype=np.uint32, count=S * S).reshape(S, S)
    inside = ((a >> 24) & 0xFF) > 127
    # two-pass chamfer distance to the outline
    dist = np.where(inside, 1e9, 0).astype(np.float32)
    d = dist.tolist()
    for y in range(S):
        row, up = d[y], d[y - 1] if y > 0 else None
        for x in range(S):
            v = row[x]
            if v == 0:
                continue
            if x > 0 and row[x - 1] + 1 < v:
                v = row[x - 1] + 1
            if up is not None:
                if up[x] + 1 < v:
                    v = up[x] + 1
                if x > 0 and up[x - 1] + 1.414 < v:
                    v = up[x - 1] + 1.414
                if x < S - 1 and up[x + 1] + 1.414 < v:
                    v = up[x + 1] + 1.414
            row[x] = v
    for y in range(S - 1, -1, -1):
        row, dn = d[y], d[y + 1] if y < S - 1 else None
        for x in range(S - 1, -1, -1):
            v = row[x]
            if v == 0:
                continue
            if x < S - 1 and row[x + 1] + 1 < v:
                v = row[x + 1] + 1
            if dn is not None:
                if dn[x] + 1 < v:
                    v = dn[x] + 1
                if x < S - 1 and dn[x + 1] + 1.414 < v:
                    v = dn[x + 1] + 1.414
                if x > 0 and dn[x - 1] + 1.414 < v:
                    v = dn[x - 1] + 1.414
            row[x] = v
    dist = np.array(d, dtype=np.float32)
    D = S * 0.1
    tt = np.minimum(1, dist / D)
    hgt = np.where(inside, D * np.sqrt(1 - (1 - tt) * (1 - tt)), 0).astype(np.float32)
    gx = np.zeros_like(hgt)
    gy = np.zeros_like(hgt)
    gx[1:-1, 1:-1] = (hgt[1:-1, 2:] - hgt[1:-1, :-2]) * 0.5
    gy[1:-1, 1:-1] = (hgt[2:, 1:-1] - hgt[:-2, 1:-1]) * 0.5
    nx, ny, nz = -gx, -gy, np.ones_like(hgt)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    body = _shade(color, nx / l, ny / l, nz / l, 1.0)
    rows = np.arange(S).reshape(S, 1)
    use = inside.copy()
    use[0, :] = use[-1, :] = use[:, 0] = use[:, -1] = False
    use &= ~((px != 0) & (rows > S * 0.72))   # keep the foot in front where it covers the body
    px[use] = body[use]


def get(t: int, color: QColor) -> QImage:
    key = (t, color.rgba())
    with _lock:
        img = _cache.get(key)
        if img is None:
            img = _render(t, color)
            _cache[key] = img
        return img


def warmup(white: QColor, black: QColor) -> None:
    """Renders the pieces of a color pair in the background, so the first board paint is quick.
    (The knight uses a font glyph and is rendered on the GUI thread when first drawn.)"""
    if np is None:
        return

    def work():
        for t in (rules.P, rules.B, rules.R, rules.Q, rules.K):
            get(t, white)
            get(t, black)

    threading.Thread(target=work, daemon=True).start()


def draw(g: QPainter, v: int, rect: QRectF, white: QColor, black: QColor) -> None:
    img = get(abs(v), white if v > 0 else black)
    s = min(rect.width(), rect.height())
    cx, by = rect.center().x(), rect.center().y() + s * 0.4
    g.save()
    g.setRenderHint(QPainter.Antialiasing)
    g.setRenderHint(QPainter.SmoothPixmapTransform)
    rg = QRadialGradient(QPointF(0.5, 0.5), 0.5)
    rg.setCoordinateMode(QGradient.ObjectBoundingMode)
    rg.setColorAt(0, C(0, 0, 0, 130))
    rg.setColorAt(1, C(0, 0, 0, 0))
    g.setPen(Qt.NoPen)
    g.setBrush(QBrush(rg))
    g.drawEllipse(QRectF(cx - s * 0.32, by - s * 0.07, s * 0.66, s * 0.15))
    g.drawImage(QRectF(rect.x() + (rect.width() - s) / 2, rect.y() + (rect.height() - s) / 2, s, s), img)
    g.restore()
