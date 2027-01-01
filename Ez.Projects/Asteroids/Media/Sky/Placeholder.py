# Writes the six pictures of a placeholder sky: stars and a faint nebula. Run it in this folder:
#
#     python Placeholder.py
#
# The sides are px, nx, py, ny, pz and nz: the side of the cube toward +x, -x, +y and so on, each seen from
# the middle, as a cube texture has them. A real sky takes their place by the same six names.
import math, random, struct, zlib

SIZE = 1024         # Pixels along a side.
COARSE = 96         # The nebula is worked out this coarse, and stretched.
STARS = 9000

def way(side, u, v):
    # The direction of a point of a side: u to the right and v down, each from -1 to 1.
    if side == "px": return (1.0, -v, -u)
    if side == "nx": return (-1.0, -v, u)
    if side == "py": return (u, 1.0, v)
    if side == "ny": return (u, -1.0, -v)
    if side == "pz": return (u, -v, 1.0)
    return (-u, -v, -1.0)

def place(side, d):
    # The other way round: where on a side a direction lands, or None when it is on another side.
    x, y, z = d
    ax, ay, az = abs(x), abs(y), abs(z)
    if side == "px" and x > 0 and ax >= ay and ax >= az: return (-z / ax, -y / ax)
    if side == "nx" and x < 0 and ax >= ay and ax >= az: return (z / ax, -y / ax)
    if side == "py" and y > 0 and ay >= ax and ay >= az: return (x / ay, z / ay)
    if side == "ny" and y < 0 and ay >= ax and ay >= az: return (x / ay, -z / ay)
    if side == "pz" and z > 0 and az >= ax and az >= ay: return (x / az, -y / az)
    if side == "nz" and z < 0 and az >= ax and az >= ay: return (-x / az, -y / az)
    return None

def corner(x, y, z, seed):
    n = (x * 374761393 + y * 668265263 + z * 2147483647 + seed * 974711) & 0xffffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff
    return ((n ^ (n >> 16)) & 0xffff) / 65535.0

def noise(x, y, z, seed):
    xi, yi, zi = math.floor(x), math.floor(y), math.floor(z)
    xf, yf, zf = x - xi, y - yi, z - zi
    xf, yf, zf = xf * xf * (3 - 2 * xf), yf * yf * (3 - 2 * yf), zf * zf * (3 - 2 * zf)
    total = 0.0
    for dz in (0, 1):
        for dy in (0, 1):
            for dx in (0, 1):
                weight = (xf if dx else 1 - xf) * (yf if dy else 1 - yf) * (zf if dz else 1 - zf)
                total += weight * corner(xi + dx, yi + dy, zi + dz, seed)
    return total

def cloud(d, seed):
    length = math.sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2])
    x, y, z = d[0] / length * 2.2, d[1] / length * 2.2, d[2] / length * 2.2
    total, size = 0.0, 0.5
    for octave in range(4):
        total += noise(x, y, z, seed + octave) * size
        x, y, z, size = x * 2.1, y * 2.1, z * 2.1, size * 0.5
    return total

def png(path, pixels):
    def chunk(kind, data):
        body = kind + data
        return struct.pack(">I", len(data)) + body + struct.pack(">I", zlib.crc32(body) & 0xffffffff)
    rows = b"".join(b"\x00" + bytes(pixels[y * SIZE * 3:(y + 1) * SIZE * 3]) for y in range(SIZE))
    with open(path, "wb") as file:
        file.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", SIZE, SIZE, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b""))

random.seed(7)
stars = []
for index in range(STARS):
    z = random.uniform(-1, 1)
    turn = random.uniform(0, math.tau)
    flat = math.sqrt(1 - z * z)
    bright = random.random() ** 6                       # Most are faint.
    tint = random.choice(((1.0, 0.95, 0.9), (0.85, 0.9, 1.0), (1.0, 0.85, 0.7), (1.0, 1.0, 1.0)))
    stars.append(((flat * math.cos(turn), z, flat * math.sin(turn)), 0.25 + bright * 0.75, tint))

for side in ("px", "nx", "py", "ny", "pz", "nz"):
    # The nebula, coarse: two clouds, one violet and one teal, where the noise is high.
    coarse = []
    for y in range(COARSE + 1):
        for x in range(COARSE + 1):
            d = way(side, x / COARSE * 2 - 1, y / COARSE * 2 - 1)
            violet = max(0.0, cloud(d, 11) - 0.52) * 2.4
            teal = max(0.0, cloud(d, 47) - 0.56) * 2.4
            coarse.append((violet * 0.50 + teal * 0.05, violet * 0.16 + teal * 0.32, violet * 0.62 + teal * 0.40))

    pixels = bytearray(SIZE * SIZE * 3)
    for y in range(SIZE):
        fy = (y + 0.5) / SIZE * COARSE
        y0 = min(int(fy), COARSE - 1)
        ty = fy - y0
        for x in range(SIZE):
            fx = (x + 0.5) / SIZE * COARSE
            x0 = min(int(fx), COARSE - 1)
            tx = fx - x0
            a, b = coarse[y0 * (COARSE + 1) + x0], coarse[y0 * (COARSE + 1) + x0 + 1]
            c, e = coarse[(y0 + 1) * (COARSE + 1) + x0], coarse[(y0 + 1) * (COARSE + 1) + x0 + 1]
            at = (y * SIZE + x) * 3
            for part in range(3):
                top = a[part] + (b[part] - a[part]) * tx
                bottom = c[part] + (e[part] - c[part]) * tx
                pixels[at + part] = min(255, int((0.012 + top + (bottom - top) * ty) * 255))

    for d, bright, tint in stars:
        at = place(side, d)
        if at is None: continue
        px, py = int((at[0] * 0.5 + 0.5) * SIZE), int((at[1] * 0.5 + 0.5) * SIZE)
        spots = [(0, 0, 1.0)]
        if bright > 0.6: spots += [(1, 0, 0.35), (-1, 0, 0.35), (0, 1, 0.35), (0, -1, 0.35)]
        for dx, dy, share in spots:
            sx, sy = px + dx, py + dy
            if sx < 0 or sy < 0 or sx >= SIZE or sy >= SIZE: continue
            spot = (sy * SIZE + sx) * 3
            for part in range(3):
                pixels[spot + part] = min(255, pixels[spot + part] + int(bright * share * tint[part] * 255))

    png("Space_" + side + ".png", pixels)
    print("Space_" + side + ".png")
