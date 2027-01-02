"""
Synthesises the sounds of TrainYourAI that are not recordings, with numpy, no samples and no downloads.
The recordings come from cut_recordings.py.

    python tools/sound/make_sounds.py              all sounds of this script
    python tools/sound/make_sounds.py knock screw  only these

Writes to game/sounds. Every sound has its own random seed, so the result is always the same.
Loops are calculated circularly (periodic noise, whole numbers of cycles), so their ends match exactly.
"""
import struct
import sys
import zlib
from pathlib import Path

import numpy as np

RATE = 44100
FOLDER = Path(__file__).resolve().parents[2] / "game" / "sounds"
PEAK_LIMIT = 10 ** (-1.5 / 20)
TAU = 2 * np.pi

SOUNDS = {}


def sound(loudness):
    """Registers a function that returns samples. The loudness is about LUFS (loudest 400 ms)."""
    def register(function):
        SOUNDS[function.__name__] = (function, loudness)
        return function
    return register


# ---------------------------------------------------------------- basics

def seconds(duration):
    return np.arange(int(round(duration * RATE))) / RATE


def filtered(signal, low=None, high=None, order=2):
    """Band filter in the frequency domain. Periodic input stays periodic."""
    count = signal.shape[-1]
    frequency = np.fft.rfftfreq(count, 1 / RATE)
    gain = np.ones_like(frequency)
    if low:
        gain *= 1 / np.sqrt(1 + (low / np.maximum(frequency, 1e-3)) ** (2 * order))
    if high:
        gain *= 1 / np.sqrt(1 + (frequency / high) ** (2 * order))
    return np.fft.irfft(np.fft.rfft(signal) * gain, count)


def noise(random, duration, low=None, high=None, order=2):
    """Filtered noise with an RMS of 1."""
    result = filtered(random.standard_normal(int(round(duration * RATE))), low, high, order)
    return result / np.sqrt(np.mean(result ** 2))


def wander(random, duration, speed):
    """Slow random movement between about -1 and 1, periodic."""
    count = int(round(duration * RATE))
    frequency = np.fft.rfftfreq(count, 1 / RATE)
    spectrum = np.zeros(len(frequency), complex)
    used = (frequency > 0) & (frequency < speed * 4)
    spectrum[used] = (random.standard_normal(used.sum()) + 1j * random.standard_normal(used.sum())) \
        / (1 + (frequency[used] / speed) ** 2)
    result = np.fft.irfft(spectrum, count)
    return result / np.max(np.abs(result))


def modes(duration, frequencies, levels, decays, attack=0.0004):
    """Struck body: a sum of decaying sines. The decays are the times to 1/e."""
    time = seconds(duration)
    result = np.zeros_like(time)
    for frequency, level, decay in zip(frequencies, levels, decays):
        if frequency < RATE * 0.45:
            result += level * np.sin(TAU * frequency * time) * np.exp(-time / decay)
    # Long partials must not be cut off at the end.
    ending = np.clip((duration - time) / (duration * 0.3), 0, 1)
    return result * (1 - np.exp(-time / attack)) * np.sin(ending * np.pi / 2) ** 2


def burst(random, duration, low, high, decay, attack=0.0005):
    time = seconds(duration)
    return noise(random, duration, low, high) * np.exp(-time / decay) * (1 - np.exp(-time / attack))


def shape(duration, points):
    """Envelope through (time, value) points, with soft corners."""
    time = seconds(duration)
    times, values = zip(*points)
    line = np.interp(time, times, values)
    width = max(3, int(0.004 * RATE))
    padded = np.pad(line, width, mode="edge")
    return np.convolve(padded, np.hanning(2 * width + 1) / width, mode="valid")


def mix(duration, *layers):
    """Layers are (start in seconds, level, samples)."""
    result = np.zeros(int(round(duration * RATE)))
    for start, level, samples in layers:
        begin = int(round(start * RATE))
        end = min(len(result), begin + len(samples))
        if end > begin:
            result[begin:end] += level * samples[:end - begin]
    return result


def chance(random, value, share):
    """The value with a random deviation."""
    return value * (1 + share * random.uniform(-1, 1))


def impulse_response(random, length, brightness=1.0, early=0.004):
    """Room: diffuse noise, high frequencies fade faster."""
    duration = length * 1.1 + 0.02
    time = seconds(duration)
    result = np.zeros_like(time)
    for low, high, share, level in ((60, 400, 1.0, 1.0), (400, 2500, 0.8, 0.8), (2500, 9000, 0.45, 0.45 * brightness)):
        result += level * noise(random, duration, low, high) * np.exp(-6.9 * time / (length * share))
    result *= 1 - np.exp(-time / early)
    for _ in range(6):
        result[int(random.uniform(0.003, 0.025) * RATE)] += random.choice([-1, 1]) * random.uniform(2, 5)
    return result / np.sqrt(np.sum(result ** 2))


def room(random, signal, length=0.45, wet=0.25, brightness=1.0):
    """Short reverb of the garage, mono."""
    response = impulse_response(random, length, brightness)
    count = len(signal) + len(response)
    size = 1 << int(np.ceil(np.log2(count)))
    tail = np.fft.irfft(np.fft.rfft(signal, size) * np.fft.rfft(response, size), size)[:count]
    tail[:len(signal)] = tail[:len(signal)] * wet + signal
    tail[len(signal):] *= wet
    return tail


# ---------------------------------------------------------------- instruments

def pitch(note):
    return 440 * 2 ** ((note - 69) / 12)


def mallet(note, duration=0.9, hardness=0.5):
    """Wooden bar with a soft head."""
    frequency = pitch(note)
    return modes(duration, [frequency, frequency * 3.98, frequency * 9.4, frequency * 2.01],
                 [1, 0.22 * hardness, 0.07 * hardness, 0.08],
                 [0.16 * (520 / frequency) ** 0.5, 0.045, 0.015, 0.09], attack=0.0012)


def bell(note, duration=2.0, level=1.0):
    frequency = pitch(note)
    return level * modes(duration, [frequency, frequency * 1.003, frequency * 2.0, frequency * 3.01, frequency * 5.41],
                         [0.7, 0.4, 0.3, 0.12, 0.05], [0.7, 0.6, 0.35, 0.16, 0.06], attack=0.0015)


# ---------------------------------------------------------------- interface

@sound(-40)
def hover(random):
    body = modes(0.05, [820, 1900], [0.6, 0.15], [0.008, 0.004], attack=0.0015)
    return mix(0.06, (0, 1, body), (0, 0.06, burst(random, 0.04, 2000, 5000, 0.004, 0.001)))


@sound(-22)
def token_hit(random):
    return room(random, mix(0.6, (0, 1, mallet(72, 0.6, 0.7)), (0, 0.10, burst(random, 0.05, 1200, 5000, 0.006))), 0.35, 0.14)


@sound(-24)
def token_wrong(random):
    thud = modes(0.25, [155, 233, 410], [1, 0.45, 0.2], [0.05, 0.035, 0.015], attack=0.002)
    lower = modes(0.3, [131, 196, 350], [1, 0.45, 0.2], [0.07, 0.04, 0.015], attack=0.002)
    cloth = burst(random, 0.1, 200, 1200, 0.015, 0.001)
    return room(random, mix(0.45, (0, 0.9, thud), (0.11, 1, lower), (0, 0.15, cloth), (0.11, 0.15, cloth)), 0.25, 0.12)


@sound(-21)
def token_done(random):
    notes = mix(1.4, *[(index * 0.085, 0.75 + 0.1 * index, mallet(note, 1.0, 0.7)) for index, note in enumerate((72, 76, 79, 84))],
                (0.255, 0.28, bell(84, 1.1)))
    return room(random, notes, 0.7, 0.2)


@sound(-22)
def streak(random):
    """A flame flares up, with a warm rising chord."""
    duration = 0.95
    flutter = 1 + 0.45 * wander(random, duration, 18)
    low = noise(random, duration, 90, 500) * shape(duration, [(0, 0), (0.16, 1), (0.35, 0.5), (0.95, 0)])
    high = noise(random, duration, 600, 3200, 1) * shape(duration, [(0, 0), (0.10, 0.2), (0.2, 0.55), (0.5, 0.1), (0.95, 0)])
    crackle = np.zeros(len(seconds(duration)))
    for start in random.uniform(0.15, 0.7, 9):
        crackle += mix(duration, (start, random.uniform(0.1, 0.4), burst(random, 0.02, 1500, 7000, 0.002)))
    notes = [(0.10 + 0.07 * index, 0.55, mallet(note, 0.8, 0.5)) for index, note in enumerate((67, 71, 74))]
    return room(random, mix(1.1, (0, 0.30, (low + high) * flutter), (0, 0.35, crackle), *notes), 0.5, 0.18)


# ---------------------------------------------------------------- garage

def footstep(random):
    """Sole on concrete: heel, roll with grit, ball of the foot."""
    duration = 0.36
    heel = modes(0.15, [chance(random, 78, 0.1), chance(random, 135, 0.1), chance(random, 260, 0.12)], [1, 0.6, 0.25], [0.022, 0.016, 0.01], 0.0015)
    ball_start = random.uniform(0.085, 0.12)
    ball = modes(0.12, [chance(random, 95, 0.1), chance(random, 170, 0.1)], [0.5, 0.3], [0.02, 0.012], 0.003)
    scrape = noise(random, duration, 700, 4200, 1) * shape(duration, [(0, 0), (0.03, 0.3), (ball_start, 1), (ball_start + 0.05, 0.4), (0.26, 0), (duration, 0)])
    grit = np.zeros(len(seconds(duration)))
    for start in random.uniform(0.0, 0.24, random.integers(14, 26)):
        grit += mix(duration, (start, random.exponential(0.25), burst(random, 0.012, 1800, 8000, 0.0016)))
    dry = mix(duration, (0, 0.65, heel), (0, 0.55, burst(random, 0.06, 350, 3000, 0.009)), (ball_start, 0.55, ball), (ball_start, 0.22, burst(random, 0.06, 400, 3000, 0.012, 0.002)),
              (0, 0.10 * chance(random, 1, 0.3), scrape * (1 + 0.5 * wander(random, duration, 60))), (0, 0.18, grit))
    return room(random, dry, 0.42, 0.3, 0.7)


@sound(-27)
def package_land(random):
    """The box meets the floor. The game plays it lower."""
    return footstep(np.random.default_rng(zlib.crc32(b"footstep_2")))


def sheet_metal(random, duration, low=85, count=45, ring=0.3, spread=2600):
    """Thin plate: many inharmonic partials, the high ones fade first."""
    frequencies = low + (spread - low) * np.sort(random.random(count)) ** 1.6
    levels = random.uniform(0.3, 1, count) * (low / frequencies) ** 0.12
    decays = ring * (low / frequencies) ** 0.42 * random.uniform(0.6, 1.3, count)
    return modes(duration, frequencies, levels, decays, 0.0008) / np.sqrt(count) * 2


@sound(-19)
def knock(random):
    """Three knocks with a fist on the metal door, the door rattles."""
    plate_seed = random.integers(1 << 30)
    layers = []
    for index, start in enumerate((0, 0.27, 0.52)):
        strength = (0.85, 1, 0.92)[index]
        plate = sheet_metal(np.random.default_rng(plate_seed), 1.1, 82, 60, 0.24, 2600)
        plate = 1.8 * filtered(plate, 420, None, 1)
        fist = modes(0.15, [105, 190], [1, 0.5], [0.03, 0.02], 0.002)
        layers += [(start, 0.8 * strength, plate), (start, 0.4 * strength, fist), (start, 0.3, burst(random, 0.06, 300, 2600, 0.01))]
        for delay in np.cumsum(random.uniform(0.018, 0.04, 6)):
            layers.append((start + delay, 0.11 * np.exp(-delay / 0.07) * strength, sheet_metal(random, 0.25, 420, 20, 0.05, 5000)))
    return room(random, mix(1.6, *layers), 0.7, 0.35, 0.8)


def latch(random, size=1.0):
    metal = modes(0.18, np.array([620, 1480, 2350, 3900]) / size * random.uniform(0.95, 1.05, 4), [0.6, 0.5, 0.35, 0.2], [0.02, 0.014, 0.01, 0.006])
    return mix(0.2, (0, 1, metal), (0, 0.5, modes(0.12, [190 / size], [1], [0.018], 0.001)), (0, 0.22, burst(random, 0.05, 1200, 7000, 0.004)))


def cardboard(random, duration=0.2, size=1.0):
    """Hollow, damped knock of a box."""
    return mix(duration, (0, 1, modes(duration, np.array([115, 205, 340, 520]) / size * random.uniform(0.92, 1.08, 4), [1, 0.7, 0.4, 0.2], [0.03, 0.022, 0.014, 0.008], 0.002)),
               (0, 0.22, burst(random, 0.08, 500, 3500, 0.01, 0.001)))


def tear(random, duration, start_rate, end_rate):
    """Tape lets go in tiny jerks, the box below resonates. It gets faster and brighter."""
    count = len(seconds(duration))
    grains = np.zeros(count)
    position = 0.0
    while True:
        share = position / duration
        position += random.gamma(3, 1 / (3 * (start_rate + (end_rate - start_rate) * share)))
        index = int(position * RATE)
        if index >= count:
            break
        grains[index] += random.lognormal(-0.6, 0.6) * random.choice([-1, 1])
    crisp = filtered(grains, 1400, 8000, 1)
    body = sum(filtered(grains, frequency * 0.85, frequency * 1.15, 2) * level for frequency, level in ((240, 2.2), (430, 1.8), (780, 1.3)))
    hiss = noise(random, duration, 2200, 9000, 1) * 0.025
    pull = 1 + 0.45 * wander(random, duration, 14)
    envelope = shape(duration, [(0, 0), (0.02, 0.6), (duration * 0.85, 1), (duration - 0.015, 0.8), (duration, 0)])
    result = (crisp + body + hiss) * pull * envelope
    return np.tanh(result / np.sqrt(np.mean(result ** 2)) * 0.6) * 0.5


def flap(random, duration=0.4, size=1.0):
    """Stiff board bends open: creaks of the fold, air, then it hits the side of the box."""
    creak = np.zeros(len(seconds(duration)))
    for start in np.sort(random.beta(1.6, 2.2, 34)) * duration * 0.8:
        frequency = random.uniform(380, 1500) / size
        creak += mix(duration, (start, random.exponential(0.35), modes(0.04, [frequency, frequency * 1.7], [1, 0.5], [0.004, 0.002])))
    rub = noise(random, duration, 300, 2600, 1) * shape(duration, [(0, 0), (duration * 0.35, 1), (duration * 0.8, 0.2), (duration, 0)]) * 0.07
    return mix(duration + 0.25, (0, 0.6, creak), (0, 1, rub), (duration * 0.8, 0.75, cardboard(random, 0.25, size)))


@sound(-21)
def package_open(random):
    """A knife cuts the tape, the flaps are much quieter."""
    # The user chose exactly this variant.
    random = np.random.default_rng(2)

    def cut(duration):
        result = noise(random, duration, 1300, 6500, 1) * 0.12 + tear(random, duration, 260, 520) * 0.2
        return result * shape(duration, [(0, 0), (0.05, 0.6), (duration * 0.8, 1), (duration, 0)])
    layers = [(0, 0.35, cardboard(random, 0.12, 0.7)), (0.05, 0.8, cut(0.4)),
              (0.62, 0.104, flap(random, 0.32, 1.0)), (0.86, 0.0975, flap(random, 0.34, 1.2))]
    return room(random, mix(1.6, *layers), 0.4, 0.2, 0.7)


def plastic(random, frequency, decay=0.01):
    ratios = np.array([1, 1.62, 2.41, 3.7])
    return modes(0.12, frequency * ratios * random.uniform(0.97, 1.03, 4), [0.9, 0.5, 0.35, 0.2], decay * np.array([1, 0.7, 0.5, 0.35]))


@sound(-26)
def part_pick(random):
    """Hand on a component, it is lifted from the table."""
    layers = [(0, 0.05, noise(random, 0.2, 500, 3500, 1) * shape(0.2, [(0, 0), (0.05, 1), (0.2, 0)])), (0.05, 0.45, plastic(random, 720)),
              (0.09, 0.25, latch(random, 0.8)), (0.05, 0.4, modes(0.1, [210], [1], [0.015], 0.002))]
    return room(random, mix(0.35, *layers), 0.35, 0.22)


def panel_slide(random, duration):
    rough = 1 + 0.5 * wander(random, duration, 40)
    path = shape(duration, [(0, 0), (0.05, 1), (duration * 0.7, 0.8), (duration, 0)])
    ring = sum(np.sin(TAU * frequency * seconds(duration) + 2 * wander(random, duration, 40)) for frequency in (640, 1130, 1810)) / 3
    return (noise(random, duration, 600, 4500, 1) + 0.35 * ring) * path * rough


@sound(-22)
def panel_open(random):
    layers = [(0, 0.6, latch(random, 1.0)), (0.06, 0.11, panel_slide(random, 0.32)), (0.36, 0.42, sheet_metal(random, 0.9, 140, 35, 0.2, 3200)),
              (0.36, 0.3, modes(0.12, [150], [1], [0.025], 0.002)), (0.62, 0.12, sheet_metal(random, 0.5, 170, 25, 0.12, 2500))]
    return room(random, mix(1.3, *layers), 0.42, 0.25)


@sound(-21)
def panel_close(random):
    layers = [(0, 0.28, sheet_metal(random, 0.5, 150, 30, 0.10, 3000)), (0.07, 0.10, panel_slide(random, 0.26)), (0.33, 0.55, sheet_metal(random, 0.6, 130, 35, 0.09, 2800)),
              (0.33, 0.8, modes(0.15, [125, 220], [1, 0.5], [0.03, 0.02], 0.0015)), (0.36, 0.55, latch(random, 0.9))]
    return room(random, mix(1.1, *layers), 0.42, 0.25)


# ---------------------------------------------------------------- output

def loudness_of(samples, whole):
    """Loudness like LUFS: weighted by hearing (K curve), loudest 400 ms or the whole file."""
    samples = np.atleast_2d(samples)
    padded = samples if whole else np.pad(samples, ((0, 0), (0, max(0, int(0.4 * RATE) - samples.shape[1]))))
    frequency = np.maximum(np.fft.rfftfreq(padded.shape[1], 1 / RATE), 1e-3)
    gain = 1 / (1 + (38 / frequency) ** 2) * np.sqrt((1 + (10 ** 0.4) * (frequency / 1680) ** 4) / (1 + (frequency / 1680) ** 4) * 1.0)
    power = np.sum(np.fft.irfft(np.fft.rfft(padded) * gain, padded.shape[1]) ** 2, axis=0)
    if len(samples) == 1:
        # A mono file is played by two speakers.
        power = power * 2
    if whole:
        return -0.691 + 10 * np.log10(np.mean(power))
    window = int(0.4 * RATE)
    sums = np.cumsum(np.concatenate([[0], power]))
    return -0.691 + 10 * np.log10(np.max(sums[window:] - sums[:-window]) / window)


def prepared(samples, target, loop):
    samples = np.atleast_2d(samples)
    if loop:
        samples = filtered(samples, 25, None, 2)
    else:
        lead = 2000
        samples = filtered(np.pad(samples, ((0, 0), (lead, lead))), 28, None, 2)[:, lead:]
        level = np.max(np.abs(samples), axis=0)
        end = np.max(np.nonzero(level > level.max() * 0.0015)[0]) + 1
        samples = samples[:, :end]
        fade_in, fade_out = 24, min(end // 4, int(0.04 * RATE))
        samples[:, :fade_in] *= np.sin(np.linspace(0, np.pi / 2, fade_in)) ** 2
        samples[:, -fade_out:] *= np.cos(np.linspace(0, np.pi / 2, fade_out)) ** 2
    samples = samples * 10 ** ((target - loudness_of(samples, loop)) / 20)
    # Short hits: round the highest peaks a little, the rest through the volume.
    peak = np.max(np.abs(samples))
    if peak > PEAK_LIMIT:
        samples *= max(PEAK_LIMIT / peak, min(1, PEAK_LIMIT * 10 ** (4 / 20) / peak))
        knee = PEAK_LIMIT * 0.6
        over = np.abs(samples) > knee
        room_left = PEAK_LIMIT - knee
        samples[over] = np.sign(samples[over]) * (knee + room_left * np.tanh((np.abs(samples[over]) - knee) / room_left))
    return samples


def write_wav(path, samples, rate, loop, random):
    channels, count = samples.shape
    # Triangular dither against distortion of the quiet loops.
    dither = random.random(samples.shape) - random.random(samples.shape)
    data = np.clip(np.round(samples * 32767 + dither), -32768, 32767).astype("<i2").T.tobytes()
    chunks = b"fmt " + struct.pack("<IHHIIHH", 16, 1, channels, rate, rate * channels * 2, channels * 2, 16)
    if loop:
        # Loop mark, Godot reads it on import.
        chunks += b"smpl" + struct.pack("<I9I6I", 60, 0, 0, 10 ** 9 // rate, 60, 0, 0, 0, 1, 0, 0, 0, 0, count - 1, 0, 0)
    chunks += b"data" + struct.pack("<I", len(data)) + data
    path.write_bytes(b"RIFF" + struct.pack("<I", 4 + len(chunks)) + b"WAVE" + chunks)


def main():
    FOLDER.mkdir(parents=True, exist_ok=True)
    for name in sys.argv[1:] or SOUNDS:
        function, target = SOUNDS[name]
        random = np.random.default_rng(zlib.crc32(name.encode()))
        samples = prepared(function(random), target, False)
        loudness = loudness_of(samples, False)
        write_wav(FOLDER / f"{name}.wav", samples, RATE, False, random)
        peak = 20 * np.log10(np.max(np.abs(samples)))
        print(f"{name:22} {samples.shape[1] / RATE:7.2f} s  {samples.shape[0]} ch  peak {peak:6.1f} dB  loudness {loudness:6.1f}  target {target}")


if __name__ == "__main__":
    main()
