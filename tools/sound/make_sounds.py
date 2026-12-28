"""
Synthesises the sounds of TrainYourAI that are not recordings, with numpy, no samples and no downloads.
The recordings come from cut_recordings.py.

    python tools/sound/make_sounds.py              all sounds of this script that the game uses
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
MUSIC_RATE = 22050
FOLDER = Path(__file__).resolve().parents[2] / "game" / "sounds"
PEAK_LIMIT = 10 ** (-1.5 / 20)
TAU = 2 * np.pi

SOUNDS = {}

# Replaced by recordings (cut_recordings.py) or no longer in the game. Only made when their name is given.
REPLACED = {
    "power_on", "power_off", "pc_fan_loop", "pc_fan_loop_big", "lamp_hum_loop", "garage_ambience_loop", "fuse_trip", "fuse_switch",
    "footstep_1", "footstep_2", "footstep_3", "footstep_4", "footstep_5", "hatch_open", "hatch_close", "package_slide",
    "screw", "cable_click", "part_snap", "part_out", "click", "denied", "buy", "music_1", "music_2", "music_3",
    "chair", "rate", "release", "download_done", "test_done", "training_done", "trend", "milestone", "new_stage",
}


def sound(loudness, loop=False, music=False, name=None):
    """Registers a function that returns samples. The loudness is about LUFS (loudest 400 ms, for loops the whole file)."""
    def register(function):
        SOUNDS[name or function.__name__] = (function, loudness, loop, music)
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


def hall(random, signal, length=1.6, wet=0.3, brightness=1.0):
    """Wide reverb, mono or stereo in, stereo out."""
    left, right = signal if signal.ndim == 2 else (signal, signal)
    return np.stack([room(random, left, length, wet, brightness), room(random, right, length, wet, brightness)])


def pan(signal, position):
    """Mono to stereo, position from -1 to 1."""
    angle = (position + 1) * np.pi / 4
    return np.stack([signal * np.cos(angle), signal * np.sin(angle)]) * 1.2


# ---------------------------------------------------------------- instruments

def pitch(note):
    return 440 * 2 ** ((note - 69) / 12)


def electric_piano(note, duration, strength=0.7):
    """Tine piano: a frequency modulated sine whose overtones fade quickly."""
    frequency = pitch(note)
    time = seconds(duration + 0.35)
    decay = 2.6 * (220 / frequency) ** 0.45
    index = (0.25 + 1.3 * strength) * np.exp(-time / 0.45) * (330 / max(frequency, 200)) ** 0.4
    body = np.sin(TAU * frequency * time + index * np.sin(TAU * frequency * time))
    second = 0.18 * np.sin(TAU * 2.001 * frequency * time) * np.exp(-time / (decay * 0.4))
    tine = 0.07 * strength * np.sin(TAU * min(frequency * 14, 6500) * time) * np.exp(-time / 0.045)
    result = (body + second + tine) * np.exp(-time / decay) * (1 - np.exp(-time / 0.0025))
    release = np.clip((duration + 0.35 - time) / 0.35, 0, 1)
    return strength * result * release ** 2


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


def pad(random, note, duration, attack=1.5, release=2.0, warmth=1.7):
    """Soft strings: three detuned voices, few overtones."""
    frequency = pitch(note)
    time = seconds(duration + release)
    result = np.zeros_like(time)
    for detune in (-0.0022, 0.0, 0.0025):
        base = TAU * frequency * (1 + detune) * time + 0.6 * np.sin(TAU * random.uniform(0.08, 0.2) * time + random.uniform(0, 6))
        for harmonic in range(1, 11):
            if harmonic * frequency < 5000:
                slow = 1 + 0.35 * np.sin(TAU * random.uniform(0.05, 0.16) * time + random.uniform(0, 6))
                result += slow * harmonic ** -warmth * np.sin(harmonic * base + random.uniform(0, 6))
    envelope = np.clip(time / attack, 0, 1) * np.clip((duration + release - time) / release, 0, 1)
    return result * np.sin(envelope * np.pi / 2) ** 2 / 3


def brass(note, duration, strength=0.7):
    """Soft horn, gets brighter while it swells."""
    frequency = pitch(note)
    time = seconds(duration)
    swell = np.clip(time / 0.09, 0, 1) ** 1.5 * np.clip((duration - time) / (duration * 0.55), 0, 1) ** 1.3
    phase = TAU * frequency * time + 0.12 * np.sin(TAU * 5.2 * time) * np.clip(time / 0.5, 0, 1)
    result = sum(harmonic ** -1.1 * swell ** (1 + harmonic * 0.28) * np.sin(harmonic * phase)
                 for harmonic in range(1, 14) if harmonic * frequency < 7000)
    return strength * result


# ---------------------------------------------------------------- interface

@sound(-27)
def click(random):
    body = modes(0.09, [310, 1450, 2900], [0.8, 0.25, 0.1], [0.012, 0.005, 0.003])
    return room(random, mix(0.1, (0, 1, body), (0, 0.22, burst(random, 0.05, 1500, 6000, 0.003))), 0.12, 0.12)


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


@sound(-24)
def rate(random):
    """A rubber stamp on paper."""
    thump = modes(0.2, [118, 190, 420], [1, 0.5, 0.25], [0.03, 0.02, 0.01], attack=0.0015)
    paper = burst(random, 0.12, 900, 5000, 0.014, 0.001)
    lift = burst(random, 0.08, 1500, 5000, 0.015, 0.012)
    return room(random, mix(0.35, (0, 1, thump), (0, 0.5, paper), (0.10, 0.12, lift), (0.015, 0.2, mallet(67, 0.3, 0.3))), 0.25, 0.15)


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


def coin(random, size=1.0):
    base = random.uniform(3300, 4300) / size
    ratios = np.array([1, 1.47, 2.09, 2.56])
    return modes(0.5, base * ratios, [0.8, 0.6, 0.35, 0.2], random.uniform(0.03, 0.10, 4))


@sound(-22)
def buy(random):
    """Card reader: a key, then two friendly tones."""
    key = modes(0.08, [260, 1300, 2500], [1, 0.3, 0.12], [0.012, 0.005, 0.003])
    tones = mix(0.75, (0.10, 0.6, bell(79, 0.5)), (0.22, 0.75, bell(84, 0.55)), (0.22, 0.25, mallet(72, 0.5, 0.4)))
    return room(random, mix(0.8, (0, 0.8, key), (0, 0.15, burst(random, 0.04, 1500, 6000, 0.003)), (0, 1, tones)), 0.35, 0.15)


@sound(-24)
def denied(random):
    def tone(note):
        time = seconds(0.17)
        wave = sum(harmonic ** -1.8 * np.sin(TAU * pitch(note) * harmonic * time) for harmonic in range(1, 7))
        return wave * np.clip(time / 0.006, 0, 1) * np.clip((0.17 - time) / 0.09, 0, 1) ** 1.5
    return room(random, mix(0.42, (0, 1, tone(56)), (0.14, 1, tone(53)), (0, 0.4, tone(44)), (0.14, 0.4, tone(41))), 0.25, 0.13)


@sound(-18)
def release(random):
    """Drawer of a till, coins, a small fanfare."""
    drawer = mix(0.5, (0, 1, modes(0.4, [95, 172, 390, 870], [1, 0.6, 0.35, 0.15], [0.06, 0.05, 0.03, 0.015])),
                 (0, 0.3, burst(random, 0.2, 400, 3500, 0.03)), (0.07, 0.7, bell(91, 0.4)))
    coins = [(0.18 + 0.55 * random.random() ** 0.8, random.uniform(0.05, 0.16), coin(random)) for _ in range(16)]
    dry = pan(mix(2.6, (0, 0.55, drawer), *coins), -0.15)
    for start, notes, length in ((0.42, (60, 64, 67), 0.22), (0.60, (60, 64, 67), 0.22), (0.78, (65, 69, 72), 0.3), (1.02, (67, 72, 76, 79), 1.4)):
        for index, note in enumerate(notes):
            dry += pan(mix(2.6, (start, 0.20, brass(note, length)), (start, 0.14, electric_piano(note, length))), 0.5 * (index - 1.2) / 1.5)
    dry += pan(mix(2.6, (1.02, 0.35, brass(48, 1.4)), (1.02, 0.18, bell(91, 1.4))), 0)
    return hall(random, dry, 1.3, 0.25)


@sound(-21)
def test_done(random):
    notes = mix(1.6, (0, 0.7, electric_piano(74, 0.5)), (0.14, 0.8, electric_piano(81, 1.0)), (0.14, 0.22, bell(93, 1.0)))
    return hall(random, notes, 0.9, 0.2)


@sound(-19)
def training_done(random):
    dry = np.zeros((2, len(seconds(3.0))))
    for index, note in enumerate((55, 62, 66, 69, 74, 78)):
        dry += pan(mix(3.0, (index * 0.09, 0.5, electric_piano(note, 2.2 - index * 0.09, 0.75))), (index - 2.5) / 4)
    for index, note in enumerate((43, 55, 62, 66)):
        dry += pan(mix(3.0, (0.1, 0.22, pad(random, note, 1.0, 0.4, 1.7))), (index - 1.5) / 2.5)
    dry += pan(mix(3.0, (0.54, 0.2, bell(86, 2.0)), (0.7, 0.14, bell(90, 2.0))), 0.2)
    return hall(random, dry, 1.8, 0.3)


@sound(-16)
def new_stage(random):
    """Air rises, then a deep hit and a wide chord."""
    length, hit = 5.6, 1.15
    dry = np.zeros((2, len(seconds(length))))
    rise = shape(length, [(0, 0), (hit * 0.6, 0.25), (hit - 0.02, 1), (hit + 0.03, 0), (length, 0)])
    bright = np.clip(seconds(length) / hit, 0, 1) ** 2
    for side in (-0.8, 0.8):
        air = noise(random, length, 200, 900) * (1 - bright) + noise(random, length, 900, 5500, 1) * bright
        dry += pan(0.11 * air * rise, side)
    time = seconds(2.2)
    sweep = np.sin(TAU * (43 * time + 38 * 0.08 * (1 - np.exp(-time / 0.08)))) * np.exp(-time / 0.55) * (1 - np.exp(-time / 0.003))
    impact = mix(length, (hit, 0.95, sweep), (hit, 0.12, burst(random, 0.6, 80, 1500, 0.09)))
    dry += pan(impact, 0)
    for index, note in enumerate((38, 50, 57, 62, 66, 69, 76)):
        spread = 0 if note < 55 else (index - 4) / 3.5
        dry += pan(mix(length, (hit - 0.05, 0.20, pad(random, note, 1.6, 0.18, 2.6, 1.45)),
                       (hit, 0.13, brass(note, 2.6, 0.8) if 45 < note < 70 else np.zeros(1))), spread)
    for index, note in enumerate((62, 69, 74, 78, 81, 86, 90, 93)):
        dry += pan(mix(length, (hit + 0.12 + index * 0.11, 0.17, bell(note, 2.4)), (hit + 0.12 + index * 0.11, 0.17, electric_piano(note, 1.6, 0.6))),
                   0.6 * (-1) ** index)
    return hall(random, dry, 2.6, 0.32)


@sound(-19)
def milestone(random):
    dry = np.zeros((2, len(seconds(2.3))))
    for index, note in enumerate((67, 72, 76, 79, 84)):
        dry += pan(mix(2.3, (index * 0.07, 0.42, electric_piano(note, 1.4, 0.65)), (index * 0.07, 0.24, bell(note + 12, 1.6))), (index - 2) / 3)
    dry += pan(mix(2.3, (0.28, 0.4, electric_piano(48, 1.6, 0.6))), 0)
    return hall(random, dry, 1.5, 0.28)


@sound(-22)
def trend(random):
    """News on the market: two quick notes and a held one."""
    notes = mix(1.2, (0, 0.6, mallet(76, 0.5, 0.6)), (0.09, 0.6, mallet(76, 0.5, 0.6)), (0.20, 0.55, electric_piano(83, 0.7, 0.6)),
                (0.20, 0.35, electric_piano(71, 0.7, 0.5)))
    return hall(random, notes, 0.7, 0.18)


@sound(-22)
def download_done(random):
    time = seconds(0.16)
    drop = np.sin(TAU * (380 * time + 330 * 0.03 * (np.exp(-time / 0.03) - 1) * -1)) * np.exp(-time / 0.035) * (1 - np.exp(-time / 0.002))
    return room(random, mix(1.0, (0, 0.8, drop), (0.09, 0.6, electric_piano(76, 0.6, 0.55)), (0.09, 0.35, electric_piano(69, 0.6, 0.5))), 0.5, 0.17)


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


for number in range(1, 6):
    sound(-27, name=f"footstep_{number}")(footstep)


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


def squeak(random, duration, frequency, movement=0.25):
    """Dry hinge: stick and slip at an unsteady pitch."""
    time = seconds(duration)
    height = frequency * (1 + movement * np.sin(np.pi * time / duration) + 0.05 * wander(random, duration, 9))
    phase = TAU * np.cumsum(height) / RATE + 0.5 * wander(random, duration, 60)
    wave = sum(harmonic ** -1.0 * random.uniform(0.4, 1) * np.sin(harmonic * phase + random.uniform(0, 6)) for harmonic in range(1, 9))
    chatter = np.clip(0.55 + 0.7 * wander(random, duration, 28), 0, 1)
    return wave * chatter * np.sin(np.pi * np.clip(time / duration, 0, 1)) ** 0.6


def latch(random, size=1.0):
    metal = modes(0.18, np.array([620, 1480, 2350, 3900]) / size * random.uniform(0.95, 1.05, 4), [0.6, 0.5, 0.35, 0.2], [0.02, 0.014, 0.01, 0.006])
    return mix(0.2, (0, 1, metal), (0, 0.5, modes(0.12, [190 / size], [1], [0.018], 0.001)), (0, 0.22, burst(random, 0.05, 1200, 7000, 0.004)))


@sound(-21)
def hatch_open(random):
    layers = [(0, 0.8, latch(random, 1.2)), (0.07, 0.45, latch(random, 1.0)),
              (0.14, 0.07, squeak(random, 0.5, 520, 0.35)), (0.60, 0.05, squeak(random, 0.22, 700, -0.2)),
              (0.12, 0.05, noise(random, 0.7, 250, 1800) * shape(0.7, [(0, 0), (0.2, 1), (0.6, 0.5), (0.7, 0)])),
              (0.84, 0.5, sheet_metal(random, 0.7, 120, 35, 0.16, 2400)), (0.84, 0.5, modes(0.15, [130], [1], [0.03], 0.002))]
    return room(random, mix(1.6, *layers), 0.6, 0.3, 0.8)


@sound(-20)
def hatch_close(random):
    layers = [(0, 0.05, squeak(random, 0.32, 640, -0.25)),
              (0, 0.04, noise(random, 0.35, 250, 1800) * shape(0.35, [(0, 0), (0.25, 1), (0.35, 0)])),
              (0.34, 0.8, sheet_metal(random, 0.9, 98, 45, 0.2, 2500)), (0.34, 0.9, modes(0.2, [92, 160], [1, 0.5], [0.04, 0.025], 0.0015)),
              (0.34, 0.3, burst(random, 0.08, 400, 4000, 0.012)), (0.40, 0.2, sheet_metal(random, 0.3, 380, 20, 0.05, 4500)),
              (0.58, 0.55, latch(random, 1.1))]
    return room(random, mix(1.6, *layers), 0.65, 0.33, 0.8)


def cardboard(random, duration=0.2, size=1.0):
    """Hollow, damped knock of a box."""
    return mix(duration, (0, 1, modes(duration, np.array([115, 205, 340, 520]) / size * random.uniform(0.92, 1.08, 4), [1, 0.7, 0.4, 0.2], [0.03, 0.022, 0.014, 0.008], 0.002)),
               (0, 0.22, burst(random, 0.08, 500, 3500, 0.01, 0.001)))


def rustle(random, duration, density, low=700, high=6000):
    """Many small folds."""
    result = np.zeros(len(seconds(duration)))
    for start in random.uniform(0, duration * 0.92, int(density * duration)):
        result += mix(duration, (start, random.exponential(0.5), burst(random, 0.03, low * random.uniform(0.7, 1.6), high * random.uniform(0.5, 1), random.uniform(0.001, 0.007))))
    return result


@sound(-22)
def package_slide(random):
    duration = 1.05
    path = shape(duration, [(0, 0), (0.07, 0.9), (0.4, 1), (0.75, 0.6), (0.93, 0), (duration, 0)])
    rough = 1 + 0.6 * wander(random, duration, 45) + 0.35 * wander(random, duration, 7)
    layers = [(0, 0.17, noise(random, duration, 350, 2600, 1) * path * rough), (0, 0.13, noise(random, duration, 90, 330) * path * rough),
              (0, 0.07, rustle(random, duration, 90) * path), (0, 0.5, cardboard(random)), (0.92, 0.9, cardboard(random, 0.25, 1.15))]
    return room(random, mix(1.3, *layers), 0.45, 0.25, 0.7)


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


@sound(-22)
def part_snap(random):
    """Slides into the connector, two latches, the board answers."""
    layers = [(0, 0.05, noise(random, 0.12, 900, 5000, 1) * shape(0.12, [(0, 0), (0.09, 1), (0.12, 0)])),
              (0.10, 1, plastic(random, 980, 0.011)), (0.10, 0.7, modes(0.15, [165, 310], [1, 0.5], [0.025, 0.015], 0.0012)), (0.10, 0.2, burst(random, 0.05, 1500, 8000, 0.003)),
              (0.145, 0.7, plastic(random, 1250, 0.009)), (0.145, 0.15, burst(random, 0.05, 1500, 8000, 0.003))]
    return room(random, mix(0.45, *layers), 0.38, 0.24)


@sound(-24)
def part_out(random):
    layers = [(0, 0.7, plastic(random, 860, 0.009)), (0, 0.15, burst(random, 0.05, 1200, 7000, 0.003)),
              (0.05, 0.10, noise(random, 0.16, 700, 4500, 1) * shape(0.16, [(0, 0), (0.03, 1), (0.16, 0)]) * (1 + 0.5 * wander(random, 0.16, 80))),
              (0.17, 0.5, modes(0.12, [240, 520], [1, 0.4], [0.016, 0.01], 0.002)), (0.17, 0.3, plastic(random, 560))]
    return room(random, mix(0.45, *layers), 0.38, 0.24)


@sound(-25)
def screw(random):
    """Four turns with a screwdriver, the last one gets tight."""
    layers = [(0, 0.4, latch(random, 0.6))]
    for index, start in enumerate((0.10, 0.40, 0.70, 1.00)):
        length = 0.2 + 0.02 * index
        turn = shape(length, [(0, 0), (0.05, 1), (length * 0.7, 0.8), (length, 0)])
        thread = np.zeros(len(seconds(length)))
        for tick in np.arange(0.01, length - 0.02, 0.013) + random.uniform(-0.002, 0.002, len(np.arange(0.01, length - 0.02, 0.013))):
            thread += mix(length, (tick, random.uniform(0.3, 1), modes(0.03, [2100 + 150 * index, 3650, 5400], [0.6, 0.4, 0.25], [0.004, 0.003, 0.002])))
        layers += [(start, 0.28, thread * turn), (start, 0.045, noise(random, length, 1200, 6500, 1) * turn)]
    layers += [(1.0, 0.03, squeak(random, 0.24, 1150, 0.15)), (1.25, 0.45, latch(random, 0.75))]
    return room(random, mix(1.5, *layers), 0.35, 0.2)


@sound(-23)
def cable_click(random):
    layers = [(0, 0.06, noise(random, 0.07, 1500, 6000, 1) * shape(0.07, [(0, 0), (0.05, 1), (0.07, 0)])), (0.06, 1, plastic(random, 1650, 0.007)),
              (0.06, 0.35, modes(0.08, [330], [1], [0.01], 0.001)), (0.06, 0.2, burst(random, 0.03, 2500, 9000, 0.002)), (0.085, 0.3, plastic(random, 2100, 0.005))]
    return room(random, mix(0.25, *layers), 0.3, 0.2)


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


BLADES = 7
FAN_TURNS = 20.0


def fan_ramp(random, speed):
    """Fan sound for a changing speed (1 = normal). Fits to pc_fan_loop."""
    duration = len(speed) / RATE
    phase = TAU * np.cumsum(speed) * FAN_TURNS / RATE
    tone = sum(level * np.sin(BLADES * harmonic * phase + harmonic) for harmonic, level in ((1, 1), (2, 0.4), (3, 0.16), (4, 0.07)))
    motor = 0.35 * np.sin(4 * phase) + 0.12 * np.sin(24 * phase)
    dark, bright = noise(random, duration, 110, 500), noise(random, duration, 300, 1900)
    air = dark * speed ** 1.6 * 0.8 + bright * speed ** 2.6 * 0.35
    return 0.35 * (tone * speed ** 1.5 + motor * speed ** 0.6 * np.clip(speed * 6, 0, 1)) + 0.5 * air


@sound(-24)
def power_on(random):
    """Button, relay, fans spin up. The end fades out, meanwhile pc_fan_loop starts (after about 2 s)."""
    duration = 4.0
    time = seconds(duration - 0.3)
    speed = np.clip(1.25 * (1 - np.exp(-time / 0.55)), 0, 2) * (1 - 0.2 * np.clip((time - 1.0) / 1.2, 0, 1))
    fans = fan_ramp(random, speed) * np.clip((duration - 0.3 - time) / 1.5, 0, 1) ** 1.2
    button = mix(0.3, (0, 0.8, plastic(random, 780, 0.009)), (0, 0.6, modes(0.1, [230], [1], [0.015], 0.0015)), (0.09, 0.35, plastic(random, 980, 0.007)))
    relay = mix(0.2, (0, 0.7, latch(random, 0.8)), (0, 0.6, modes(0.1, [140], [1], [0.02], 0.001)))
    return room(random, mix(duration, (0, 1.0, button), (0.22, 1.0, relay), (0.3, 0.24, fans)), 0.35, 0.18)


@sound(-25)
def power_off(random):
    duration = 2.8
    time = seconds(duration - 0.1)
    speed = np.exp(-time / 0.75)
    fans = fan_ramp(random, speed) * np.clip((duration - 0.1 - time) / 0.8, 0, 1)
    button = mix(0.3, (0, 0.8, plastic(random, 780, 0.009)), (0, 0.6, modes(0.1, [230], [1], [0.015], 0.0015)))
    return room(random, mix(duration, (0, 0.9, button), (0.10, 0.8, latch(random, 0.85)), (0.1, 0.24, fans)), 0.35, 0.18)


@sound(-17)
def fuse_trip(random):
    """The breaker snaps, all current stops with a dull thump."""
    time = seconds(0.3)
    current = sum(level * np.sin(TAU * 50 * harmonic * time) for harmonic, level in ((1, 0.7), (2, 1), (4, 0.4), (6, 0.25), (10, 0.1))) * np.exp(-time / 0.05)
    layers = [(0, 1, latch(random, 1.1)), (0, 1.1, modes(0.3, [82, 150, 300], [1, 0.6, 0.35], [0.05, 0.035, 0.02], 0.001)), (0, 0.7, burst(random, 0.12, 700, 7000, 0.008)),
              (0.012, 0.35, current), (0.03, 0.35, latch(random, 0.8)), (0.02, 0.15, sheet_metal(random, 0.4, 240, 25, 0.09, 3000))]
    return room(random, mix(0.7, *layers), 0.8, 0.35, 0.8)


@sound(-20)
def fuse_switch(random):
    layers = [(0, 0.05, noise(random, 0.1, 700, 3500, 1) * shape(0.1, [(0, 0), (0.08, 1), (0.1, 0)])), (0.09, 1, latch(random, 1.15)),
              (0.09, 0.9, modes(0.15, [120, 240], [1, 0.5], [0.03, 0.018], 0.0012)), (0.115, 0.4, plastic(random, 700))]
    return room(random, mix(0.45, *layers), 0.5, 0.28, 0.8)


@sound(-21)
def chair(random):
    """Sits down: cloth, foam, a short creak of the gas spring, a wheel moves."""
    layers = [(0, 0.10, noise(random, 0.55, 300, 2400, 1) * shape(0.55, [(0, 0), (0.12, 1), (0.3, 0.6), (0.55, 0)]) * (1 + 0.4 * wander(random, 0.55, 25))),
              (0.14, 0.9, modes(0.35, [68, 112, 180], [1, 0.6, 0.3], [0.06, 0.04, 0.025], 0.006)), (0.16, 0.07, noise(random, 0.6, 150, 900) * shape(0.6, [(0, 0), (0.05, 1), (0.6, 0)])),
              (0.24, 0.045, squeak(random, 0.3, 260, 0.3)), (0.62, 0.03, squeak(random, 0.16, 340, -0.15)),
              (0.55, 0.06, noise(random, 0.4, 180, 1400, 1) * shape(0.4, [(0, 0), (0.1, 1), (0.4, 0)]) * (1 + 0.8 * wander(random, 0.4, 30))), (0.93, 0.3, plastic(random, 480))]
    return room(random, mix(1.15, *layers), 0.4, 0.22, 0.7)


# ---------------------------------------------------------------- loops

def periodic_tone(random, duration, frequency, unsteady=0.0):
    """Sine with a whole number of cycles. Unsteady is the movement of the phase."""
    cycles = round(frequency * duration)
    return np.sin(TAU * cycles * seconds(duration) / duration + random.uniform(0, 6) + unsteady * wander(random, duration, 1.5))


def fans(random, duration, wheels, air_low, air_high, air_level):
    """Wheels are (turns per second, blades, level)."""
    result = np.zeros(len(seconds(duration)))
    for turns, blades, level in wheels:
        for harmonic, share in ((1, 1), (2, 0.42), (3, 0.18), (4, 0.08), (5, 0.04)):
            result += level * share * periodic_tone(random, duration, turns * blades * harmonic, 0.5 * harmonic ** 0.5)
        result += level * 0.3 * periodic_tone(random, duration, turns * 4, 0.4)
        result += level * 0.05 * periodic_tone(random, duration, turns * 24, 0.6)
    air = noise(random, duration, 110, air_low, 2) + 0.4 * noise(random, duration, 300, air_high, 2)
    return result + air_level * air * (1 + 0.10 * wander(random, duration, 1.2))


@sound(-34, loop=True)
def pc_fan_loop(random):
    return fans(random, 10.0, [(FAN_TURNS, BLADES, 0.5), (20.3, BLADES, 0.35), (28.0, 9, 0.12)], 500, 1900, 0.8)


@sound(-29, loop=True)
def pc_fan_loop_big(random):
    wheels = [(23.0, 7, 0.45), (23.4, 7, 0.4), (22.7, 7, 0.35), (33.0, 9, 0.22), (33.5, 9, 0.2), (41.0, 11, 0.08)]
    return fans(random, 12.0, wheels, 650, 2900, 1.25)


@sound(-38, loop=True)
def lamp_hum_loop(random):
    """Fluorescent lamp: 100 Hz of the mains with overtones, a little buzz."""
    duration = 6.0
    levels = {100: 1, 200: 0.55, 300: 0.4, 400: 0.2, 500: 0.22, 600: 0.12, 700: 0.12, 900: 0.07, 1100: 0.05, 1500: 0.03, 2100: 0.02}
    hum = sum(level * periodic_tone(random, duration, frequency, 0.08) for frequency, level in levels.items())
    gate = np.abs(np.sin(TAU * 50 * seconds(duration))) ** 6
    return hum * (1 + 0.06 * wander(random, duration, 2)) + 0.16 * noise(random, duration, 1800, 6000, 1) * gate


@sound(-42, loop=True)
def garage_ambience_loop(random):
    """Room tone, far away a street with a few cars and wind at the door."""
    duration = 48.0
    tone = noise(random, duration, 35, 140) + 0.28 * noise(random, duration, 150, 700)
    street = noise(random, duration, 70, 420) * (0.4 + 0.25 * wander(random, duration, 0.12))
    result = tone + street
    time = seconds(duration)
    for start in (9.0, 23.5, 38.0):
        distance = (time - start - random.uniform(-2, 2) + duration / 2) % duration - duration / 2
        width = random.uniform(1.8, 3.0)
        result += random.uniform(0.7, 1.2) * noise(random, duration, 90, 650) * np.exp(-(distance / width) ** 2)
    wind = noise(random, duration, 260, 520, 3) * np.clip(wander(random, duration, 0.25), 0, 1) ** 1.5
    return result + 0.45 * wind


# ---------------------------------------------------------------- music

class Song:
    """Circular tape: what rings beyond the end sounds at the beginning, so the loop has no seam."""

    def __init__(self, name, tempo, bars):
        self.random = np.random.default_rng(zlib.crc32(name.encode()))
        self.beat = 60 / tempo
        self.count = int(round(bars * 4 * self.beat * RATE))
        self.dry = np.zeros((2, self.count))
        self.send = np.zeros((2, self.count))

    def add(self, beat, samples, level, position=0.0, reverb=0.3):
        begin = int(beat * self.beat * RATE)
        stereo = pan(samples * level, position)
        indices = (begin + np.arange(samples.shape[0])) % self.count
        self.dry[:, indices] += stereo
        self.send[:, indices] += stereo * reverb

    def finished(self, vinyl=0.0045):
        for side in range(2):
            response = impulse_response(self.random, 2.8, 0.5)
            wet = np.fft.irfft(np.fft.rfft(self.send[side]) * np.fft.rfft(response, self.count), self.count)
            self.dry[side] += wet
        duration = self.count / RATE
        # Slow movement of the tape, equal at both ends.
        drift = 0.0011 * RATE * (0.6 * wander(self.random, duration, 0.5) + 0.12 * wander(self.random, duration, 5))
        positions = np.arange(self.count) + drift
        result = np.stack([np.interp(positions, np.arange(self.count), side, period=self.count) for side in self.dry])
        result = filtered(result, 32, 7000, 2)
        result /= np.sqrt(np.mean(result ** 2)) / 0.1
        crackle = np.zeros((2, self.count))
        amount = int(duration * 7)
        both = self.random.integers(0, self.count, amount)
        size = self.random.exponential(1, amount) * self.random.choice([-1, 1], amount)
        crackle[0, both] = size * self.random.uniform(0.4, 1, amount)
        crackle[1, both] = size * self.random.uniform(0.4, 1, amount)
        crackle = filtered(crackle, 700, 5000, 1) * 0.11
        hiss = np.stack([noise(self.random, duration, 500, 6000, 1) for _ in range(2)])[:, :self.count] * vinyl * 0.35
        return result + crackle + hiss


def chords(song, bars_per_chord, voicings, level, sections):
    """Pads with bass. Sections give the share per chord."""
    for index, voicing in enumerate(voicings):
        share = sections[index % len(sections)] if len(sections) < len(voicings) else sections[index]
        start = index * bars_per_chord * 4
        length = bars_per_chord * 4 * song.beat
        for voice, note in enumerate(voicing[1:]):
            song.add(start - 1, pad(song.random, note, length, 2.0, 3.0), level * share, 0.75 * (-1) ** voice, 0.5)
        time = seconds(length)
        frequency = pitch(voicing[0])
        bass = (np.sin(TAU * frequency * time) + 0.22 * np.sin(2 * TAU * frequency * time)) * np.clip(time / 0.05, 0, 1) \
            * (0.35 + 0.65 * np.exp(-time / 1.8)) * np.clip((length - time) / 0.5, 0, 1)
        song.add(start, bass, 0.42 * share, 0, 0.05)


def comping(song, bars_per_chord, voicings, rhythm, level, active):
    """Broken chords of the electric piano. The rhythm is (beat, voices, length in beats)."""
    for index, voicing in enumerate(voicings):
        if not active(index):
            continue
        for beat, voices, length in rhythm[index % len(rhythm)]:
            for order, voice in enumerate(voices):
                note = voicing[1 + voice % (len(voicing) - 1)]
                strength = song.random.uniform(0.38, 0.55)
                start = index * bars_per_chord * 4 + beat + order * 0.03 + song.random.uniform(-0.015, 0.02)
                song.add(start, electric_piano(note, length * song.beat, strength), level, 0.35 * np.sin(voice * 1.7), 0.35)


def melody(song, phrases, level, octave=0):
    """Phrases are (bar, [(beat, note, length in beats)])."""
    for bar, notes in phrases:
        for beat, note, length in notes:
            start = bar * 4 + beat + song.random.uniform(-0.02, 0.03)
            samples = electric_piano(note + octave, length * song.beat, song.random.uniform(0.45, 0.65))
            song.add(start, samples, level, 0.15, 0.55)
            # Quiet echo on the other side.
            song.add(start + 1.5, samples, level * 0.22, -0.5, 0.6)


def soft_beat(song, bars, level):
    """Dull kick and a brush, hardly more than a pulse."""
    time = seconds(0.8)
    kick = np.sin(TAU * (46 * time + 30 * 0.03 * (1 - np.exp(-time / 0.03)))) * np.exp(-time / 0.10) * (1 - np.exp(-time / 0.004))
    for bar in bars:
        for beat in (0, 2.5):
            song.add(bar * 4 + beat, kick, 0.55 * level, 0, 0.05)
        for beat in (1, 3):
            brush = burst(song.random, 0.25, 900, 4500, 0.05, 0.008)
            song.add(bar * 4 + beat + 0.02, brush, 0.055 * level * song.random.uniform(0.8, 1.1), 0.2, 0.4)
        for beat in np.arange(0.5, 4, 1):
            song.add(bar * 4 + beat + 0.04, burst(song.random, 0.08, 3500, 7000, 0.014, 0.004), 0.018 * level, -0.35, 0.3)


@sound(-26, loop=True, music=True)
def music_1(random):
    """Evening in the garage: D major, 72 beats per minute, 32 bars."""
    song = Song("music_1", 72, 32)
    turn = [(43, 55, 59, 62, 66, 69), (42, 57, 61, 64, 66, 69), (40, 55, 59, 62, 66, 67), (45, 55, 59, 62, 64, 71),
            (47, 57, 59, 62, 66, 69), (43, 55, 59, 62, 66, 71), (40, 55, 59, 62, 64, 69), (45, 57, 59, 62, 64, 67)]
    voicings = turn + turn
    chords(song, 2, voicings, 0.085, [0.75, 0.8, 0.9, 1, 1, 1, 1, 0.9, 1, 1, 1, 1, 0.9, 0.85, 0.8, 0.75])
    rhythm = [[(0, (0, 2, 4), 3), (3, (3,), 2), (4.5, (1, 3), 3), (6.5, (4,), 1.5)], [(0, (0, 3), 3), (1.5, (2,), 2), (4, (1, 4), 3.5)]]
    comping(song, 2, voicings, rhythm, 0.30, lambda index: 1 <= index <= 14)
    first = [(0, 74, 1.5), (1.5, 78, 1), (2.5, 76, 1.5), (4, 74, 2), (6.5, 69, 1.5)]
    answer = [(0, 71, 1.5), (1.5, 74, 1), (2.5, 73, 1.5), (4.5, 69, 3)]
    high = [(0, 78, 1.5), (1.5, 81, 1.5), (3, 78, 1), (4, 76, 2.5), (7, 74, 1)]
    close = [(0, 76, 1), (1, 74, 1), (2.5, 71, 2), (5, 69, 3)]
    melody(song, [(6, answer), (8, first), (10, answer), (12, high), (14, close), (18, first), (20, high), (22, answer), (26, close)], 0.34)
    return song.finished()


@sound(-26, loop=True, music=True)
def music_2(random):
    """Long night: F major, 60 beats per minute, 24 bars, almost only pads."""
    song = Song("music_2", 60, 24)
    turn = [(41, 53, 57, 60, 64, 67), (38, 53, 57, 60, 64, 69), (46, 53, 58, 62, 65, 69), (43, 53, 58, 62, 65, 70), (45, 55, 60, 64, 67, 71), (36, 55, 58, 62, 65, 69)]
    voicings = turn + turn
    chords(song, 2, voicings, 0.115, [0.8, 0.9, 1, 1, 1, 0.95, 1, 1, 1, 0.95, 0.85, 0.8])
    rhythm = [[(0, (0,), 4), (1, (2,), 4), (2, (4,), 4), (5, (3,), 3)], [(0, (1,), 4), (2, (3,), 4), (3, (4,), 3), (6, (2,), 2)]]
    comping(song, 2, voicings, rhythm, 0.24, lambda index: index not in (0, 11))
    melody(song, [(4, [(0, 77, 3), (3, 74, 1), (4, 72, 4)]), (8, [(0, 76, 2), (2, 79, 2), (4, 74, 4)]), (14, [(0, 77, 2), (2, 81, 2), (4, 79, 1), (5, 77, 3)]),
                  (18, [(0, 74, 3), (3, 77, 1), (4, 76, 4)]), (20, [(0, 72, 6)])], 0.30)
    for bar, note in ((6, 89), (12, 84), (16, 88), (21, 86)):
        song.add(bar * 4 + 2, bell(note, 2.5), 0.05, -0.5, 1.0)
    return song.finished()


@sound(-26, loop=True, music=True)
def music_3(random):
    """Small steps: E flat major, 78 beats per minute, 32 bars, with a very soft beat."""
    song = Song("music_3", 78, 32)
    turn = [(39, 55, 58, 62, 65, 67), (36, 55, 58, 62, 63, 70), (44, 56, 60, 63, 67, 70), (46, 56, 60, 62, 65, 68)]
    other = [(44, 56, 60, 63, 67, 70), (43, 53, 58, 62, 65, 70), (41, 56, 60, 63, 67, 68), (46, 56, 60, 63, 65, 68)]
    voicings = turn + turn + other + turn
    chords(song, 2, voicings, 0.07, [0.7, 0.75, 0.85, 0.9, 1, 1, 1, 1, 1, 1, 1, 1, 0.95, 0.9, 0.8, 0.7])
    rhythm = [[(0, (0, 2, 3), 1.5), (2.5, (1, 3, 4), 1.2), (4, (0, 2), 1.5), (6.5, (2, 3, 4), 1.2)], [(0, (0, 2, 4), 1.5), (2.5, (1, 3), 1.2), (4.5, (2, 4), 2), (7, (3,), 1)]]
    comping(song, 2, voicings, rhythm, 0.27, lambda index: 1 <= index <= 14)
    soft_beat(song, range(6, 28), 0.8)
    hook = [(0.5, 70, 0.5), (1, 72, 0.5), (1.5, 75, 1.5), (3.5, 74, 0.5), (4, 70, 2.5)]
    reply = [(0.5, 67, 0.5), (1, 70, 0.5), (1.5, 72, 1.5), (4, 67, 1), (5, 65, 2.5)]
    lift = [(0, 79, 1.5), (1.5, 77, 1), (2.5, 75, 1.5), (4.5, 72, 1), (5.5, 74, 2)]
    melody(song, [(8, hook), (10, reply), (12, hook), (14, reply), (16, lift), (18, hook), (20, lift), (24, hook), (26, reply)], 0.32)
    return song.finished()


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


def resampled(samples, rate):
    count = samples.shape[1] * rate // RATE
    spectrum = np.fft.rfft(samples)[:, :count // 2 + 1]
    return np.fft.irfft(spectrum, count) * count / samples.shape[1]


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
    wanted = sys.argv[1:] or [name for name in SOUNDS if name not in REPLACED]
    FOLDER.mkdir(parents=True, exist_ok=True)
    for name in wanted:
        function, target, loop, is_music = SOUNDS[name]
        random = np.random.default_rng(zlib.crc32(name.encode()))
        samples = prepared(function(random), target, loop)
        rate = MUSIC_RATE if is_music else RATE
        loudness = loudness_of(samples, loop)
        if is_music:
            samples = resampled(samples, rate)
        write_wav(FOLDER / f"{name}.wav", samples, rate, loop, random)
        peak = 20 * np.log10(np.max(np.abs(samples)))
        print(f"{name:22} {samples.shape[1] / rate:7.2f} s  {samples.shape[0]} ch  peak {peak:6.1f} dB  loudness {loudness:6.1f}  target {target}")


if __name__ == "__main__":
    main()
