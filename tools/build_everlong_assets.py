#!/usr/bin/env python3
"""Generate Everlong PNG and ICO brand assets (#3D63FF + #FFFFFF) using stdlib only."""
import math
import struct
import zlib
from pathlib import Path


def clamp(v: float, lo: float = 0.0, hi: float = 1.0) -> float:
    return lo if v < lo else hi if v > hi else v


def smoothstep(edge0: float, edge1: float, x: float) -> float:
    t = clamp((x - edge0) / (edge1 - edge0))
    return t * t * (3.0 - 2.0 * t)


def sdf_rounded_box(px: float, py: float, cx: float, cy: float, hx: float, hy: float, r: float) -> float:
    qx = abs(px - cx) - hx + r
    qy = abs(py - cy) - hy + r
    return math.hypot(max(qx, 0.0), max(qy, 0.0)) + min(max(qx, qy), 0.0) - r


def sdf_segment(px: float, py: float, ax: float, ay: float, bx: float, by: float) -> float:
    pax, pay = px - ax, py - ay
    bax, bay = bx - ax, by - ay
    denom = bax * bax + bay * bay
    h = clamp((pax * bax + pay * bay) / denom) if denom > 0 else 0.0
    return math.hypot(pax - bax * h, pay - bay * h)


def blend_over(dst: list[float], r: float, g: float, b: float, a: float) -> None:
    if a <= 0.0:
        return
    inv = 1.0 - a
    out_a = a + dst[3] * inv
    if out_a <= 1e-6:
        return
    dst[0] = (r * a + dst[0] * dst[3] * inv) / out_a
    dst[1] = (g * a + dst[1] * dst[3] * inv) / out_a
    dst[2] = (b * a + dst[2] * dst[3] * inv) / out_a
    dst[3] = out_a


def sample_infinity_points() -> list[tuple[float, float]]:
    # Smooth lemniscate / infinity loop normalized to [-1, 1] space
    pts = []
    steps = 160
    for i in range(steps + 1):
        t = (2.0 * math.pi * i) / steps
        denom = 1.0 + math.sin(t) ** 2
        x = (math.cos(t) / denom) * 0.56
        y = (math.sin(t) * math.cos(t) / denom) * 0.56
        pts.append((x, y))
    return pts


INFINITY_PTS = sample_infinity_points()


def sdf_infinity(nx: float, ny: float) -> float:
    best = 1e9
    for i in range(len(INFINITY_PTS) - 1):
        ax, ay = INFINITY_PTS[i]
        bx, by = INFINITY_PTS[i + 1]
        d = sdf_segment(nx, ny, ax, ay, bx, by)
        if d < best:
            best = d
    return best


def render_icon(size: int) -> bytes:
    buf = bytearray(size * size * 4)
    aa = 1.35 / size
    for py in range(size):
        ny = (py + 0.5) / size * 2.0 - 1.0
        for px in range(size):
            nx = (px + 0.5) / size * 2.0 - 1.0
            pixel = [0.0, 0.0, 0.0, 0.0]

            # Outer rounded square in #3D63FF -> #2747D9 gradient
            d_box = sdf_rounded_box(nx, ny, 0.0, 0.0, 0.875, 0.875, 0.42)
            a_box = 1.0 - smoothstep(-aa, aa, d_box)
            if a_box > 0.0:
                grad = clamp((nx + ny + 1.6) / 3.2)
                r = (61 * (1 - grad) + 39 * grad) / 255.0
                g = (99 * (1 - grad) + 71 * grad) / 255.0
                b = (255 * (1 - grad) + 217 * grad) / 255.0
                blend_over(pixel, r, g, b, a_box)

                # Subtle inner border highlight
                d_inner = abs(sdf_rounded_box(nx, ny, 0.0, 0.0, 0.81, 0.81, 0.36)) - 0.012
                a_inner = (1.0 - smoothstep(-aa, aa, d_inner)) * 0.28 * a_box
                blend_over(pixel, 1.0, 1.0, 1.0, a_inner)

                # Faint center radial tech glow
                dist_c = math.hypot(nx, ny)
                glow = clamp(1.0 - dist_c / 0.85) ** 2 * 0.16 * a_box
                blend_over(pixel, 0.72, 0.83, 1.0, glow)

            # White geometric infinity stroke
            d_inf = sdf_infinity(nx, ny) - 0.088
            a_inf = 1.0 - smoothstep(-aa, aa, d_inf)
            blend_over(pixel, 1.0, 1.0, 1.0, a_inf)

            # Center core dot
            d_dot = math.hypot(nx, ny) - 0.055
            a_dot = 1.0 - smoothstep(-aa, aa, d_dot)
            blend_over(pixel, 1.0, 1.0, 1.0, a_dot)

            idx = (py * size + px) * 4
            buf[idx] = int(round(clamp(pixel[0]) * 255))
            buf[idx + 1] = int(round(clamp(pixel[1]) * 255))
            buf[idx + 2] = int(round(clamp(pixel[2]) * 255))
            buf[idx + 3] = int(round(clamp(pixel[3]) * 255))
    return bytes(buf)


# Minimal geometric 5x7 vector segments for EVERLONG wordmark
GLYPH_SEGMENTS: dict[str, list[tuple[float, float, float, float]]] = {
    "E": [(0, 0, 0, 1), (0, 0, 0.72, 0), (0, 0.5, 0.58, 0.5), (0, 1, 0.72, 1)],
    "V": [(0, 0, 0.38, 1), (0.76, 0, 0.38, 1)],
    "R": [(0, 0, 0, 1), (0, 0, 0.45, 0), (0.45, 0, 0.68, 0.12), (0.68, 0.12, 0.68, 0.38), (0.68, 0.38, 0.45, 0.5), (0, 0.5, 0.45, 0.5), (0.36, 0.5, 0.72, 1)],
    "L": [(0, 0, 0, 1), (0, 1, 0.68, 1)],
    "O": [(0.38, 0, 0.1, 0.14), (0.1, 0.14, 0.02, 0.5), (0.02, 0.5, 0.1, 0.86), (0.1, 0.86, 0.38, 1), (0.38, 1, 0.66, 0.86), (0.66, 0.86, 0.74, 0.5), (0.74, 0.5, 0.66, 0.14), (0.66, 0.14, 0.38, 0)],
    "N": [(0, 1, 0, 0), (0, 0, 0.72, 1), (0.72, 1, 0.72, 0)],
    "G": [(0.7, 0.16, 0.42, 0), (0.42, 0, 0.14, 0.14), (0.14, 0.14, 0.02, 0.5), (0.02, 0.5, 0.14, 0.86), (0.14, 0.86, 0.42, 1), (0.42, 1, 0.72, 0.84), (0.72, 0.84, 0.72, 0.54), (0.72, 0.54, 0.42, 0.54)],
}


def render_logo_banner(width: int = 900, height: int = 240) -> bytes:
    buf = bytearray(width * height * 4)
    icon_size = 148
    icon_cx = 160.0
    icon_cy = height * 0.5
    aa = 1.25

    # Precompute wordmark segments in pixel coordinates
    word = "EVERLONG"
    glyph_w = 54.0
    glyph_h = 84.0
    gap = 24.0
    start_x = 278.0
    top_y = (height - glyph_h) * 0.5 - 6.0
    segments = []
    for idx, ch in enumerate(word):
        ox = start_x + idx * (glyph_w + gap)
        for ax, ay, bx, by in GLYPH_SEGMENTS[ch]:
            segments.append((ox + ax * glyph_w, top_y + ay * glyph_h, ox + bx * glyph_w, top_y + by * glyph_h))

    for py in range(height):
        for px in range(width):
            x = px + 0.5
            y = py + 0.5
            pixel = [0.0, 0.0, 0.0, 0.0]

            # Icon badge on left
            nx = (x - icon_cx) / (icon_size * 0.5)
            ny = (y - icon_cy) / (icon_size * 0.5)
            if abs(nx) <= 1.1 and abs(ny) <= 1.1:
                d_box = sdf_rounded_box(nx, ny, 0.0, 0.0, 0.875, 0.875, 0.42) * (icon_size * 0.5)
                a_box = 1.0 - smoothstep(-aa, aa, d_box)
                if a_box > 0.0:
                    grad = clamp((nx + ny + 1.6) / 3.2)
                    r = (61 * (1 - grad) + 39 * grad) / 255.0
                    g = (99 * (1 - grad) + 71 * grad) / 255.0
                    b = (255 * (1 - grad) + 217 * grad) / 255.0
                    blend_over(pixel, r, g, b, a_box)

                    d_inf = sdf_infinity(nx, ny) * (icon_size * 0.5) - 6.8
                    a_inf = 1.0 - smoothstep(-aa, aa, d_inf)
                    blend_over(pixel, 1.0, 1.0, 1.0, a_inf)

                    d_dot = math.hypot(nx, ny) * (icon_size * 0.5) - 4.2
                    a_dot = 1.0 - smoothstep(-aa, aa, d_dot)
                    blend_over(pixel, 1.0, 1.0, 1.0, a_dot)

            # Geometric EVERLONG wordmark in #0F172A / #3D63FF accent bar
            if 268.0 <= x <= 885.0 and 50.0 <= y <= 200.0:
                best = 1e9
                for ax, ay, bx, by in segments:
                    d = sdf_segment(x, y, ax, ay, bx, by)
                    if d < best:
                        best = d
                a_text = 1.0 - smoothstep(-aa, aa, best - 5.2)
                if a_text > 0.0:
                    blend_over(pixel, 15 / 255.0, 23 / 255.0, 42 / 255.0, a_text)

                # Tech accent underline in #3D63FF
                d_line = sdf_rounded_box(x, y, 426.0, 184.0, 148.0, 2.2, 2.2)
                a_line = 1.0 - smoothstep(-aa, aa, d_line)
                if a_line > 0.0:
                    blend_over(pixel, 61 / 255.0, 99 / 255.0, 1.0, a_line)

            idx = (py * width + px) * 4
            buf[idx] = int(round(clamp(pixel[0]) * 255))
            buf[idx + 1] = int(round(clamp(pixel[1]) * 255))
            buf[idx + 2] = int(round(clamp(pixel[2]) * 255))
            buf[idx + 3] = int(round(clamp(pixel[3]) * 255))
    return bytes(buf)


def encode_png(width: int, height: int, rgba: bytes) -> bytes:
    def chunk(tag: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    stride = width * 4
    raw = bytearray()
    for y in range(height):
        raw.append(0)
        start = y * stride
        raw.extend(rgba[start : start + stride])
    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b"")


def encode_ico(frames: list[tuple[int, bytes]]) -> bytes:
    # Multi-size PNG-in-ICO container (supported natively by Windows Vista+ / WPF / Explorer)
    count = len(frames)
    header = struct.pack("<HHH", 0, 1, count)
    offset = 6 + 16 * count
    entries = []
    blobs = []
    for size, png_data in frames:
        dim = 0 if size >= 256 else size
        entries.append(struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(png_data), offset))
        blobs.append(png_data)
        offset += len(png_data)
    return header + b"".join(entries) + b"".join(blobs)


def main() -> None:
    root = Path(__file__).resolve().parent.parent
    icons_dir = root / "assets" / "icons"
    icons_dir.mkdir(parents=True, exist_ok=True)

    icon_256 = encode_png(256, 256, render_icon(256))
    (icons_dir / "everlong.png").write_bytes(icon_256)

    ico_frames = []
    for sz in (16, 32, 48, 256):
        png_bytes = icon_256 if sz == 256 else encode_png(sz, sz, render_icon(sz))
        ico_frames.append((sz, png_bytes))
    (icons_dir / "everlong.ico").write_bytes(encode_ico(ico_frames))

    logo_png = encode_png(900, 240, render_logo_banner(900, 240))
    (root / "assets" / "everlong-logo.png").write_bytes(logo_png)

    for p in (icons_dir / "everlong.png", icons_dir / "everlong.ico", root / "assets" / "everlong-logo.png"):
        print(f"Generated {p} ({p.stat().st_size} bytes)")


if __name__ == "__main__":
    main()
