"""Prepares the supplied frame artwork for the Advanced Forge.

    python scripts/Prepare-OrbUiArt.py [folder with the supplied PNGs; default LastEpoch_Hud/Assets/Source]

Crops each image to what is drawn, squares the three orb slot states to the same size, shrinks everything to what the
game needs, and makes a grey copy of the orb and a purple glow. The results land in LastEpoch_Hud/Assets/Generated.
"""
import os
import sys
import numpy as np
from PIL import Image

SRC = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), '..', 'LastEpoch_Hud', 'Assets', 'Source')
GENERATED = os.path.join(os.path.dirname(__file__), '..', 'LastEpoch_Hud', 'Assets', 'Generated')
OUT = os.path.join(GENERATED, 'Orbs')
FORGE = os.path.join(GENERATED, 'AdvancedForge')
SHARED = os.path.join(GENERATED, 'Shared')
for folder in (OUT, FORGE, SHARED):
    os.makedirs(folder, exist_ok=True)


def load(name):
    return Image.open(os.path.join(SRC, name)).convert('RGBA')


def crop(im):
    # faint stray pixels would move the box, so only what is clearly drawn counts
    ys, xs = np.where(np.array(im.getchannel('A')) > 40)
    return im.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))


def square(im, side):
    s = max(im.size)
    canvas = Image.new('RGBA', (s, s), (0, 0, 0, 0))
    canvas.paste(im, ((s - im.width) // 2, (s - im.height) // 2))
    return canvas.resize((side, side), Image.LANCZOS)


# the three states of an orb slot, cropped to what is drawn and squared to one size
for state in ('empty', 'hover', 'filled'):
    square(crop(load('orb_slot_%s.png' % state)), 256).save(os.path.join(OUT, 'orb_slot_%s.png' % state))

# the whole slot frame, as supplied
frame = load('Ornate Violet Crystal Slot Frame.png')
frame = frame.crop(frame.getchannel('A').getbbox())  # the faint tips of the spikes count here
frame = frame.resize((int(frame.width * 560 / frame.height), 560), Image.LANCZOS)
frame.save(os.path.join(FORGE, 'forge_slot_frame.png'))
button = crop(load('Ornate Violet Crystal Button Frame.png'))
button = button.resize((600, int(button.height * 600 / button.width)), Image.LANCZOS)
button.save(os.path.join(FORGE, 'forge_button_frame.png'))

# a grey orb for when there are none, and a soft purple glow for the selected one
orb = Image.open(os.path.join(OUT, 'orb_encapsulation.png')).convert('RGBA')
arr = np.array(orb).astype(float)
grey = arr[..., :3].mean(axis=2, keepdims=True) * 0.55
arr[..., :3] = grey
Image.fromarray(arr.astype(np.uint8), 'RGBA').save(os.path.join(OUT, 'orb_encapsulation_grey.png'))

size = 128
yy, xx = np.mgrid[0:size, 0:size].astype(float)
d = np.hypot(xx - (size - 1) / 2, yy - (size - 1) / 2) / (size / 2)
a = np.clip(1 - d, 0, 1) ** 1.8
glow = np.zeros((size, size, 4))
glow[..., 0] = 0.62
glow[..., 1] = 0.32
glow[..., 2] = 1.0
glow[..., 3] = a
Image.fromarray((glow * 255).astype(np.uint8), 'RGBA').save(os.path.join(SHARED, 'glow_violet.png'))
print('done')
