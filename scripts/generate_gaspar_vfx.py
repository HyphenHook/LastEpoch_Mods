"""Turns the paintings in scripts/gaspar_vfx into the effect textures of Gaspar's Core (LastEpoch_Hud/Assets/Generated/Gaspar).

The paintings are FLUX.2 klein outputs on a black background. The black becomes transparency here, and the explosion's
animation is made from its one painting.

gaspar_motes   3x1 sheet: Trinity's fire wisp, ice shard and lightning spark.
gaspar_lines   1x3 sheet: Divergence's fire, frost and lightning lines, each running from the left edge outwards.
gaspar_bubble  Convergence's elemental bubble (also drawn over the health globe).
gaspar_burst   4x4 flipbook: the three-element explosion of Divergence.
gaspar_exposure  the icon of Convergence's curse on enemies, in the frame of the buff icons.

Needs numpy and Pillow. Fixed seeds, so the output is the same on every run.
"""
import os

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
SOURCE = os.path.join(HERE, "gaspar_vfx")
OUT = os.path.join(HERE, "..", "LastEpoch_Hud", "Assets", "Generated", "Gaspar")


def noise(size, cell, seed):
    """Smooth value noise in 0..1."""
    rng = np.random.default_rng(seed)
    small = (rng.random((size // cell + 3, size // cell + 3)) * 255).astype(np.uint8)
    big = Image.fromarray(small).resize((small.shape[1] * cell, small.shape[0] * cell), Image.BICUBIC)
    return np.asarray(big, dtype=np.float32)[:size, :size] / 255.0


def cut(name):
    """A painting with its black background made transparent: it looks the same over black, and glows over anything."""
    rgb = np.asarray(Image.open(os.path.join(SOURCE, name + ".png")).convert("RGB"), dtype=np.float32) / 255.0
    alpha = np.clip((rgb.max(axis=2) - 0.035) / 0.8, 0, 1)
    colour = np.clip(rgb / np.maximum(alpha, 0.04)[..., None], 0, 1)
    return Image.fromarray((np.dstack([colour, alpha]) * 255).astype(np.uint8))


def content(image, threshold):
    """The box around everything at least this opaque."""
    return image.getchannel("A").point(lambda a: 255 if a >= threshold else 0).getbbox()


def square(image, size, threshold=40):
    """The painted part, centred in a square without stretching."""
    left, top, right, bottom = content(image, threshold)
    half = max(right - left, bottom - top) / 2 * 1.04
    x, y = (left + right) / 2, (top + bottom) / 2
    box = (int(x - half), int(y - half), int(x + half), int(y + half))
    return image.crop(box).resize((size, size), Image.LANCZOS)


def motes():
    size = 192
    sheet = Image.new("RGBA", (size * 3, size))
    for i, name in enumerate(("ember", "shard", "spark")):
        sheet.paste(square(cut(name), size), (i * size, 0))
    return sheet


def lines():
    width, height = 768, 256
    sheet = Image.new("RGBA", (width, height * 3))
    for i, name in enumerate(("line_fire", "line_cold", "line_bolt")):
        image = cut(name)
        left, top, right, bottom = content(image, 60)
        middle = (top + bottom) / 2
        half = max((bottom - top) / 2, (right - left) * height / width / 2)
        strip = image.crop((left, int(middle - half), right, int(middle + half))).resize((width, height), Image.LANCZOS)
        pixels = np.array(strip, dtype=np.float32)
        t = np.linspace(0, 1, width)
        pixels[..., 3] *= np.clip(t / 0.05, 0, 1) * np.clip((1 - t) / 0.15, 0, 1)
        sheet.paste(Image.fromarray(pixels.astype(np.uint8)), (0, i * height))
    return sheet


def bubble():
    return square(cut("bubble"), 512)


def burst():
    size, frames = 384, 16
    painted = square(cut("burst"), size)
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    dx, dy = (x - size / 2) / (size / 2), (y - size / 2) / (size / 2)
    r = np.hypot(dx, dy)
    rough = noise(size, 48, 1) * 0.6 + noise(size, 18, 2) * 0.3 + noise(size, 7, 3) * 0.1

    sheet = Image.new("RGBA", (size * 4, size * 4))
    for frame in range(frames):
        t = frame / (frames - 1)
        # Bursts out at once, then keeps drifting.
        scale = 0.3 + 0.62 * (1 - (1 - min(1, t * 2.2)) ** 3) + 0.08 * t
        width = max(1, round(size * scale))
        layer = Image.new("RGBA", (size, size))
        layer.paste(painted.resize((width, width), Image.LANCZOS), ((size - width) // 2, (size - width) // 2))
        pixels = np.array(layer, dtype=np.float32) / 255.0
        rgb, alpha = pixels[..., :3], pixels[..., 3]

        # It burns away from the middle in ragged patches, the edge of each hole still glowing.
        eaten = max(0.0, (t - 0.25) / 0.75)
        field = rough * 0.75 + np.clip(r, 0, 1) * 0.45
        keep = np.clip((field - eaten * 1.15) * 7 + (1 if eaten == 0 else 0), 0, 1)
        rim = np.clip(1 - np.abs(field - eaten * 1.15 - 0.07) * 12, 0, 1) * (eaten > 0)
        rgb = rgb + (np.array([1.0, 0.72, 0.4]) - rgb) * (rim * 0.6 * (1 - t))[..., None]
        rgb = rgb * (1 - 0.35 * eaten)  # cooling into smoke
        alpha = alpha * keep * (1 - t**3)

        flash = np.clip(1 - r / (0.28 + 0.5 * t), 0, 1) ** 1.4 * max(0.0, 1 - t * 3.2)
        rgb = rgb + (np.array([1.0, 0.95, 0.85]) - rgb) * np.clip(flash * 1.6, 0, 1)[..., None]
        alpha = np.clip(alpha + flash * 1.4, 0, 1)

        # Nothing may touch the frame's edge, or it shows as a straight cut.
        alpha *= np.clip((1 - r) * 9, 0, 1)
        out = (np.dstack([np.clip(rgb, 0, 1), alpha]) * 255).astype(np.uint8)
        sheet.paste(Image.fromarray(out), ((frame % 4) * size, (frame // 4) * size))
    return sheet


def exposure():
    size = 512
    art = Image.open(os.path.join(SOURCE, "exposure.png")).convert("RGBA")
    # Closer in than the painting, so the shield still reads on a health bar.
    art = art.crop((90, 80, 954, 944)).resize((size, size), Image.LANCZOS)
    frame = Image.open(os.path.join(OUT, "gaspar_convergence.png")).convert("RGBA").resize((size, size), Image.LANCZOS)
    inside = Image.new("L", (size, size), 0)
    ImageDraw.Draw(inside).rounded_rectangle((15, 15, size - 16, size - 16), radius=26, fill=255)
    return Image.composite(art, frame, inside)


if __name__ == "__main__":
    for name, make in (("gaspar_motes", motes), ("gaspar_lines", lines), ("gaspar_bubble", bubble), ("gaspar_burst", burst),
                       ("gaspar_exposure", exposure)):
        make().save(os.path.join(OUT, name + ".png"), optimize=True)
        print(name)
