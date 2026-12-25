"""Where a round handle goes in a gorilla's fist, and how far to curl each finger so they touch it.

    python fit_grip.py <hands.txt from Run.ps1 -Hands> <handle radius in metres>

Works in real metres with CenterHand's axes, its own scale is uneven. Hand space is what guns get held in: y out along the fingers, z up past the thumb, palm facing +x on the right hand."""
import sys
import numpy as np

shapes = np.loadtxt(sys.argv[1])
shapes[:, 3:] *= np.tile([1.094, 1.094, .837], 3)
radius = float(sys.argv[2])
STEPS = 21


def skin(hand, finger, step, low, high):
    t = shapes[(shapes[:, 0] == hand) & (shapes[:, 1] == step) & (shapes[:, 2] == finger)][:, 3:].reshape(-1, 3, 3)
    if hand == 0: t = t * [-1, 1, 1]
    grid = [(i / 5, j / 5) for i in range(6) for j in range(6 - i)]
    p = np.concatenate([t[:, 0] * (1 - u - v) + t[:, 1] * u + t[:, 2] * v for u, v in grid])
    return p[(p[:, 2] > low) & (p[:, 2] < high)][:, :2]


def gaps(points, at):
    """the gap to the nearest skin in each direction out from the handle, 10 degrees at a time. nothing there counts as 2 cm."""
    d = points - at
    r = np.hypot(*d.T)
    out = np.full(36, .02)
    near = r < radius + .02
    np.minimum.at(out, ((np.degrees(np.arctan2(d[near, 1], d[near, 0])) + 360) // 10 % 36).astype(int), r[near] - radius)
    return out


# each finger's best curl at every spot, both hands sharing one curl
bands = ((1, .003, .034), (2, -.034, -.003))
spots = [{}, {}]
for (f, low, high), found in zip(bands, spots):
    hands = [([skin(hand, f, s, low, high) for s in range(STEPS)], skin(hand, 3, 16, low, high)) for hand in (0, 1)]
    for x in np.arange(36, 68, 2):
        for y in np.arange(64, 88, 2):
            at = np.array([x, y]) / 1000
            for s in range(10, STEPS):
                g = np.array([gaps(np.concatenate([fingers[s], palm]), at) for fingers, palm in hands])
                mean = np.maximum(g, 0).mean()
                if g.min() >= -.0015 and mean < found.get((x, y), (1,))[0]: found[x, y] = mean, s / 20, g.min(), (g < .006).mean() * 360

# the fingers are 37 mm apart up the handle. leaning it across the palm only rolls the gun, leaning it along the fingers would move the aim.
index, middle = spots
for most in (0, 2, 4, 6, 8, 10):
    pairs = [(index[a][0] + middle[b][0], a, b) for a in index for b in middle if a[1] == b[1] and abs(a[0] - b[0]) <= most]
    if not pairs: continue
    _, a, b = min(pairs)
    print(f'handle at {(a[0] + b[0]) / 2:.0f} {a[1]} mm leaning {np.degrees(np.arctan2(b[0] - a[0], 37)):.1f} deg: ' + '; '.join(
        f'{n} curl {c:.2f} gap {m * 1000:.1f} mm mean, {t * 1000:+.1f} tightest, {d:.0f} deg within 6 mm' for n, (m, c, t, d) in (('index', index[a]), ('middle', middle[b]))))
