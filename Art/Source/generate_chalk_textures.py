"""Generates crisp hand-inked Carbon Chalk stylized textures (1024x1024) into
Assets/Art/Textures/Arena/Chalk/ using pure numpy + stdlib zlib/struct.

Run with Blender's Python:
  "C:\Program Files\Blender Foundation\Blender 5.3\5.3\python\bin\python.exe" Art/Source/generate_chalk_textures.py
"""
import os
import struct
import zlib
import numpy as np

OUT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                    "..", "..", "Assets", "Art", "Textures", "Arena", "Chalk"))
os.makedirs(OUT, exist_ok=True)
S = 1024


def save_png(name, rgb_f32):
    arr = np.clip(rgb_f32 * 255.0, 0, 255).astype(np.uint8)
    h, w, _ = arr.shape
    raw = b"".join(b"\x00" + arr[y].tobytes() for y in range(h))

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    png = (b"\x89PNG\r\n\x1a\n"
           + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
           + chunk(b"IDAT", zlib.compress(raw, 6))
           + chunk(b"IEND", b""))
    path = os.path.join(OUT, name)
    with open(path, "wb") as f:
        f.write(png)
    print("wrote", path)


def fbm_noise(seed, scales=(16, 64, 192)):
    rng = np.random.default_rng(seed)
    acc = np.zeros((S, S), dtype=np.float32)
    wsum = 0.0
    for idx, freq in enumerate(scales):
        g = rng.random((freq, freq), dtype=np.float32)
        # Smooth tileable bilinear upsample
        ys = np.linspace(0, freq, S, endpoint=False)
        xs = np.linspace(0, freq, S, endpoint=False)
        y0 = np.floor(ys).astype(int) % freq
        x0 = np.floor(xs).astype(int) % freq
        y1 = (y0 + 1) % freq
        x1 = (x0 + 1) % freq
        fy = (ys - np.floor(ys))[:, None]
        fx = (xs - np.floor(xs))[None, :]
        fy = fy * fy * (3 - 2 * fy)
        fx = fx * fx * (3 - 2 * fx)
        v = (g[y0][:, x0] * (1 - fx) * (1 - fy) +
             g[y0][:, x1] * fx * (1 - fy) +
             g[y1][:, x0] * (1 - fx) * fy +
             g[y1][:, x1] * fx * fy)
        w = 0.55 ** idx
        acc += v * w
        wsum += w
    return acc / wsum


def wobble(seed, amp=3.5):
    """1D periodic hand-drawn line wobble of length S."""
    rng = np.random.default_rng(seed)
    t = np.linspace(0, 2 * np.pi, S, endpoint=False)
    w = np.zeros(S, dtype=np.float32)
    for k in (2, 3, 5, 8, 13):
        w += np.sin(t * k + rng.uniform(0, 6.28)) * (amp / (k ** 0.65))
    return w


def draw_hline(mask, y_pos, thick, seed):
    yy = np.arange(S)[:, None]
    wy = (y_pos + wobble(seed, amp=2.6))[None, :]
    d = np.minimum(np.abs(yy - wy), S - np.abs(yy - wy))
    line = np.clip(1.0 - (d - thick * 0.5) / 1.8, 0.0, 1.0)
    return np.maximum(mask, line)


def draw_vline(mask, x_pos, thick, seed):
    xx = np.arange(S)[None, :]
    wx = (x_pos + wobble(seed, amp=2.6))[:, None]
    d = np.minimum(np.abs(xx - wx), S - np.abs(xx - wx))
    line = np.clip(1.0 - (d - thick * 0.5) / 1.8, 0.0, 1.0)
    return np.maximum(mask, line)


def make_obsidian_wall():
    """Matte obsidian-charcoal masonry with crisp hand-sketched chalk block lines & hatching."""
    grain = fbm_noise(101, (12, 48, 160))
    base = np.zeros((S, S, 3), dtype=np.float32)
    base[..., 0] = 0.055 + grain * 0.032
    base[..., 1] = 0.060 + grain * 0.035
    base[..., 2] = 0.075 + grain * 0.042

    # Hand-drawn chalk architectural block grid (4 rows x 2 staggered columns)
    chalk = np.zeros((S, S), dtype=np.float32)
    for r in range(4):
        chalk = draw_hline(chalk, r * (S // 4), 2.4, 200 + r)
    xx = np.arange(S)[None, :]
    yy = np.arange(S)[:, None]
    for r in range(4):
        y0, y1 = r * (S // 4), (r + 1) * (S // 4)
        off = (S // 4) if (r % 2) else 0
        for c in range(2):
            xp = (c * (S // 2) + off) % S
            wx = (xp + wobble(300 + r * 10 + c, amp=2.4))[:, None]
            d = np.minimum(np.abs(xx - wx), S - np.abs(xx - wx))
            seg = np.clip(1.0 - (d - 1.2) / 1.6, 0.0, 1.0)
            seg[:y0, :] = 0.0
            seg[y1:, :] = 0.0
            chalk = np.maximum(chalk, seg)

    # Subtle hand-sketched charcoal diagonal cross-hatch strokes inside blocks
    diag = np.abs(((xx + yy) % 28) - 14) / 14.0
    hatch = (1.0 - np.clip((diag - 0.06) / 0.10, 0.0, 1.0)) * np.clip((grain - 0.42) * 3.0, 0.0, 1.0)
    base = base * (1.0 - hatch[..., None] * 0.45)

    # Subtle dusty chalk edge bleed along mortar joints
    chalk_col = np.array([0.82, 0.80, 0.76], dtype=np.float32)
    tex = base * (1.0 - chalk[..., None] * 0.58) + chalk_col * (chalk[..., None] * 0.58)
    save_png("T_Chalk_ObsidianWall_BaseColor.png", tex)


def make_floor():
    """Dark charcoal architectural floor with faint chalk drafting seams (lets cyan ripples pop)."""
    grain = fbm_noise(404, (8, 32, 128))
    base = np.zeros((S, S, 3), dtype=np.float32)
    base[..., 0] = 0.062 + grain * 0.036
    base[..., 1] = 0.066 + grain * 0.038
    base[..., 2] = 0.080 + grain * 0.044

    seam = np.zeros((S, S), dtype=np.float32)
    for k in (0, S // 2):
        seam = draw_hline(seam, k, 2.0, 410 + k)
        seam = draw_vline(seam, k, 2.0, 450 + k)
    chalk_col = np.array([0.36, 0.38, 0.42], dtype=np.float32)
    tex = base * (1.0 - seam[..., None] * 0.55) + chalk_col * (seam[..., None] * 0.55)
    save_png("T_Chalk_Floor_BaseColor.png", tex)


def make_steel_cover():
    """Ultra-matte obsidian steel cover with stark white chalk borders & vertical ink hatching."""
    grain = fbm_noise(505, (10, 40, 140))
    base = np.zeros((S, S, 3), dtype=np.float32)
    base[..., 0] = 0.065 + grain * 0.032
    base[..., 1] = 0.072 + grain * 0.036
    base[..., 2] = 0.092 + grain * 0.044

    # Crisp double chalk border frame
    chalk = np.zeros((S, S), dtype=np.float32)
    for pos in (6, S - 6, 36, S - 36):
        chalk = draw_hline(chalk, pos, 2.8 if pos < 20 or pos > S - 20 else 1.8, 520 + pos)
        chalk = draw_vline(chalk, pos, 2.8 if pos < 20 or pos > S - 20 else 1.8, 560 + pos)

    # Graphic vertical charcoal hatching near lower half
    xx = np.arange(S)[None, :]
    yy = np.arange(S)[:, None]
    vstripe = np.abs((xx % 18) - 9) / 9.0
    vhat = (1.0 - np.clip((vstripe - 0.08) / 0.12, 0.0, 1.0)) * np.clip((yy / S - 0.45) * 2.2, 0.0, 1.0)
    base = base * (1.0 - vhat[..., None] * 0.42)

    chalk_col = np.array([0.92, 0.90, 0.87], dtype=np.float32)
    tex = base * (1.0 - chalk[..., None] * 0.72) + chalk_col * (chalk[..., None] * 0.72)
    save_png("T_Chalk_SteelCover_BaseColor.png", tex)


def make_kraft_wood():
    """Iconic Kraft-Paper Ochre (#E08A2E) penetrable crate with bold black ink planks & cross-hatching."""
    grain = fbm_noise(707, (12, 48, 160))
    streak = fbm_noise(709, (4, 32, 128))
    # Rich kraft ochre #E08A2E = (0.88, 0.54, 0.18)
    base = np.zeros((S, S, 3), dtype=np.float32)
    base[..., 0] = 0.82 + (grain - 0.5) * 0.14 + (streak - 0.5) * 0.06
    base[..., 1] = 0.49 + (grain - 0.5) * 0.10
    base[..., 2] = 0.16 + (grain - 0.5) * 0.06

    # Bold black ink plank seams (5 horizontal planks) + wood grain ink lines + hand cross-hatching
    ink = np.zeros((S, S), dtype=np.float32)
    for k in range(5):
        ink = draw_hline(ink, int(k * S / 5), 5.0, 720 + k)
    for pos in (10, S - 10):
        ink = draw_vline(ink, pos, 5.5, 740 + pos)

    # Diagonal comic-ink cross-hatching strokes near plank seams
    xx = np.arange(S)[None, :]
    yy = np.arange(S)[:, None]
    plank_phase = (yy % (S // 5)) / float(S // 5)
    near_seam = np.clip(1.0 - np.minimum(plank_phase, 1.0 - plank_phase) * 5.2, 0.0, 1.0)
    d1 = np.abs(((xx + yy) % 22) - 11) / 11.0
    hatch = (1.0 - np.clip((d1 - 0.07) / 0.10, 0.0, 1.0)) * near_seam * (0.45 + 0.55 * grain)
    ink = np.maximum(ink, hatch * 0.85)

    # Subtle horizontal wood fiber ink strokes
    fline = np.abs((yy % 31) - 15) / 15.0
    wood_fiber = (1.0 - np.clip((fline - 0.05) / 0.08, 0.0, 1.0)) * np.clip((streak - 0.52) * 3.5, 0.0, 1.0)
    ink = np.maximum(ink, wood_fiber * 0.55)

    ink_col = np.array([0.045, 0.048, 0.062], dtype=np.float32)
    tex = base * (1.0 - ink[..., None] * 0.92) + ink_col * (ink[..., None] * 0.92)
    save_png("T_Chalk_KraftWood_BaseColor.png", tex)

    # Darker kraft frame with heavy ink borders
    frame = base * 0.78
    f_ink = np.zeros((S, S), dtype=np.float32)
    for pos in (8, S - 8):
        f_ink = draw_hline(f_ink, pos, 7.0, 760 + pos)
        f_ink = draw_vline(f_ink, pos, 7.0, 780 + pos)
    f_ink = np.maximum(f_ink, (1.0 - np.clip((d1 - 0.07) / 0.10, 0.0, 1.0)) * 0.35)
    ftex = frame * (1.0 - f_ink[..., None] * 0.90) + ink_col * (f_ink[..., None] * 0.90)
    save_png("T_Chalk_KraftFrame_BaseColor.png", ftex)


def make_car():
    """Obsidian charcoal car wreck with chalk scratch lines and subtle vermilion trim."""
    grain = fbm_noise(808, (12, 48, 140))
    base = np.zeros((S, S, 3), dtype=np.float32)
    base[..., 0] = 0.085 + grain * 0.035
    base[..., 1] = 0.090 + grain * 0.038
    base[..., 2] = 0.110 + grain * 0.042
    chalk = np.zeros((S, S), dtype=np.float32)
    chalk = draw_hline(chalk, S // 3, 2.2, 820)
    chalk = draw_hline(chalk, 2 * S // 3, 2.2, 821)
    chalk_col = np.array([0.85, 0.83, 0.79], dtype=np.float32)
    tex = base * (1.0 - chalk[..., None] * 0.55) + chalk_col * (chalk[..., None] * 0.55)
    save_png("T_Chalk_Car_BaseColor.png", tex)


if __name__ == "__main__":
    make_obsidian_wall()
    make_floor()
    make_steel_cover()
    make_kraft_wood()
    make_car()
    print("All Carbon Chalk textures generated.")
