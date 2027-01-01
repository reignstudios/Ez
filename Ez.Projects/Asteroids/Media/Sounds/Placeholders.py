# Writes the placeholder sounds of the game: `python Placeholders.py`, in this folder.
# Each is made from tones and noise, until the game has recorded or designed sounds. A real sound takes
# the place of one by its file name: a WAV file, of any rate and either one channel or two.
import math, random, struct, wave

RATE = 44100
random.seed(7)


def write(name, samples):
    peak = max(abs(s) for s in samples) or 1.0
    scale = 0.85 / peak
    with wave.open(name + ".wav", "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes(b"".join(struct.pack("<h", int(s * scale * 32767)) for s in samples))


def lowpass(samples, start, end):
    """One-pole low pass whose cutoff goes from `start` to `end` Hz."""
    out, last, count = [], 0.0, len(samples)
    for i, s in enumerate(samples):
        cutoff = start + (end - start) * i / count
        a = 1.0 - math.exp(-2.0 * math.pi * cutoff / RATE)
        last += a * (s - last)
        out.append(last)
    return out


def noise(count):
    return [random.uniform(-1.0, 1.0) for _ in range(count)]


def sweep(seconds, start, end, shape, decay):
    """A tone that slides from `start` to `end` Hz and dies away."""
    out, phase, count = [], 0.0, int(seconds * RATE)
    for i in range(count):
        t = i / count
        phase += (start * (end / start) ** t) / RATE
        wave_ = shape(phase % 1.0)
        attack = min(1.0, i / (0.003 * RATE))
        out.append(wave_ * attack * math.exp(-decay * t) * (1.0 - t) ** 0.5)
    return out


def sine(p): return math.sin(2.0 * math.pi * p)
def saw(p): return 2.0 * p - 1.0
def square(p): return 1.0 if p < 0.5 else -1.0


def mix(*parts):
    count = max(len(p) for p in parts)
    return [sum(p[i] for p in parts if i < len(p)) for i in range(count)]


def gain(samples, g): return [s * g for s in samples]


def fade(samples, decay):
    count = len(samples)
    return [s * math.exp(-decay * i / count) * min(1.0, i / (0.002 * RATE)) * min(1.0, (count - i) / (0.01 * RATE)) for i, s in enumerate(samples)]


# The player's laser: a short bright slide down.
write("Laser", lowpass(mix(sweep(0.16, 2400, 500, saw, 3.0), gain(sweep(0.16, 1200, 250, sine, 3.0), 0.6)), 9000, 3000))

# A pirate's laser: lower and rougher, to tell them apart by ear.
write("PirateLaser", lowpass(mix(sweep(0.22, 1100, 180, square, 3.0), gain(sweep(0.22, 560, 90, saw, 3.0), 0.5)), 5000, 1500))

# A shot that lands: a click of noise over a small thump.
write("Hit", mix(fade(lowpass(noise(int(0.12 * RATE)), 6000, 800), 7.0), gain(sweep(0.12, 220, 70, sine, 5.0), 0.8)))

# A rock that breaks: a crack, and rubble that rolls off.
write("RockBreak", mix(fade(lowpass(noise(int(0.8 * RATE)), 2500, 250), 5.0), gain(fade(noise(int(0.06 * RATE)), 4.0), 0.5), gain(sweep(0.5, 120, 40, sine, 4.0), 0.9)))

# A ship that bursts: longer and deeper than a rock.
write("Blast", mix(fade(lowpass(noise(int(1.3 * RATE)), 4000, 120), 4.5), gain(sweep(1.0, 90, 28, sine, 3.0), 1.2), gain(fade(noise(int(0.04 * RATE)), 3.0), 0.6)))

# A gem that is taken: two clear notes, the second higher.
def note(freq, seconds, at):
    count = int(seconds * RATE)
    tone = [(math.sin(2 * math.pi * freq * i / RATE) + 0.3 * math.sin(2 * math.pi * freq * 3 * i / RATE)) * math.exp(-7.0 * i / count) * min(1.0, i / (0.002 * RATE)) for i in range(count)]
    return [0.0] * int(at * RATE) + tone
write("Gem", mix(note(1318.5, 0.25, 0.0), note(1975.5, 0.35, 0.07)))

# The engine: a low drone that goes round. Every part of it has a whole number of waves in the second it
# lasts. The noise is two seconds of it: the second fades out over the first as it fades in, so the last
# sample of the loop is the one before its first.
count = RATE
drone = [0.0] * count
for harmonic, level in ((55, 1.0), (110, 0.55), (165, 0.3), (220, 0.18), (275, 0.1), (61, 0.35), (123, 0.2)):
    shift = random.uniform(0.0, 1.0)
    for i in range(count):
        drone[i] += level * math.sin(2.0 * math.pi * (harmonic * i / RATE + shift))
hiss = lowpass(noise(count * 2), 900, 900)
rumble = []
for i in range(count):
    t = i / count
    rumble.append(hiss[i] * math.sin(0.5 * math.pi * t) + hiss[i + count] * math.cos(0.5 * math.pi * t))
write("Engine", mix(drone, gain(rumble, 2.5)))
