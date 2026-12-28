"""
Cuts, cleans and levels the recordings from Freesound, see CREDITS.md for the sources.

    blender --background --factory-startup --python tools/sound/cut_recordings.py -- <folder> [names]

The folder contains the original downloads, their names start with the number of the sound.
Blender is only needed because it can read FLAC and AIFF and write OGG. Writes to game/sounds.
"""
import sys
from pathlib import Path

import aud
import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import make_sounds as m  # noqa: E402

ARGUMENTS = sys.argv[sys.argv.index("--") + 1:]
SOURCE = Path(ARGUMENTS[0])
MUSIC_LOUDNESS = -26
MUSIC_BIT_RATE = 160000

SOUNDS = {}


def sound(name, loudness, loop=False):
    def register(function):
        SOUNDS[name] = (function, loudness, loop)
        return function
    return register


# ---------------------------------------------------------------- basics

def resample(samples, factor):
    """Changes the number of samples. More samples at the same rate sound slower and lower."""
    count = int(round(samples.shape[-1] * factor))
    spectrum = np.fft.rfft(samples)
    size = count // 2 + 1
    result = np.zeros(samples.shape[:-1] + (size,), complex)
    used = min(size, spectrum.shape[-1])
    result[..., :used] = spectrum[..., :used]
    return np.fft.irfft(result, count) * count / samples.shape[-1]


def load(number, begin=0.0, end=None, stereo=False, keeps_rate=False):
    """A part of a recording in seconds, at the rate of the game."""
    path = next(SOURCE.glob(f"{number}__*"))
    recording = aud.Sound.file(str(path))
    rate, channels = int(recording.specs[0]), int(recording.specs[1])
    samples = np.array(recording.data(), dtype=float).reshape(-1, channels).T
    samples = samples[:, int(begin * rate):None if end is None else int(end * rate)]
    if not stereo:
        used = samples[np.max(np.abs(samples), axis=1) > 0]
        samples = np.mean(used if len(used) else samples, axis=0, keepdims=True)
    if not keeps_rate and rate != m.RATE:
        samples = resample(samples, m.RATE / rate)
    return samples if stereo else samples[0]


def faded(samples, fade_in=0.004, fade_out=0.03, rate=None):
    samples = samples.copy()
    first, last = int(fade_in * (rate or m.RATE)), int(fade_out * (rate or m.RATE))
    samples[..., :first] *= np.sin(np.linspace(0, np.pi / 2, first)) ** 2
    samples[..., -last:] *= np.cos(np.linspace(0, np.pi / 2, last)) ** 2
    return samples


def joined(first, second, overlap):
    """Crossfade with equal power."""
    count = int(overlap * m.RATE)
    share = np.linspace(0, np.pi / 2, count)
    middle = first[-count:] * np.cos(share) + second[:count] * np.sin(share)
    return np.concatenate([first[:-count], middle, second[count:]])


def endless(samples, overlap=1.5):
    """The end fades into the beginning, so the loop has no seam."""
    count = int(overlap * m.RATE)
    share = np.linspace(0, np.pi / 2, count)
    result = samples[:-count].copy()
    result[:count] = samples[:count] * np.sin(share) + samples[-count:] * np.cos(share)
    return result


# ---------------------------------------------------------------- PC and room

@sound("power_on", -30)
def power_on():
    """The button, then the part where the fans spin up and settle. The long wait in between is cut out."""
    samples = joined(load(865749, 1.95, 2.75), load(865749, 7.9, 10.9), 0.45)
    return faded(samples, 0.01, 1.0)


@sound("power_off", -33)
def power_off():
    return faded(load(865749, 52.2, 56.2), 0.08, 1.0)


@sound("pc_fan_loop", -34, True)
def pc_fan_loop():
    return endless(load(865749, 29.0, 50.5))


@sound("pc_fan_loop_big", -29, True)
def pc_fan_loop_big():
    return endless(load(474832, 60.0, 85.5))


@sound("lamp_hum_loop", -38, True)
def lamp_hum_loop():
    return endless(load(119910, 4.0, 25.5))


@sound("garage_ambience_loop", -42, True)
def garage_ambience_loop():
    return endless(load(875938))


@sound("fuse_trip", -17)
def fuse_trip():
    return faded(load(131599, 0.18, 1.7), 0.004, 0.4)


@sound("fuse_switch", -20)
def fuse_switch():
    return faded(load(130152, 0.05), 0.02, 0.15)


# ---------------------------------------------------------------- garage

def footstep(begin):
    return lambda: faded(load(545543, begin, begin + 0.24), 0.01, 0.06)


for index, start in enumerate((0.93, 3.39, 5.93, 7.12, 10.97), 1):
    sound(f"footstep_{index}", -27)(footstep(start))


@sound("hatch_open", -21)
def hatch_open():
    return faded(load(488221, 0.72, 1.56), 0.01, 0.08)


@sound("hatch_close", -23)
def hatch_close():
    return faded(load(488221, 3.95, 4.62), 0.01, 0.1)


@sound("package_slide", -22)
def package_slide():
    """As long as the box needs in the game, it ends with the bump of the recording."""
    return faded(load(864763, 1.25, 2.65), 0.08, 0.12)


@sound("screw", -28)
def screw():
    return faded(load(698699, 10.1, 10.64), 0.01, 0.05)


@sound("cable_click", -26)
def cable_click():
    return faded(resample(load(594301, 0.0, 0.66), 1 / 0.85), 0.004, 0.08)


def without_noise(samples, silence):
    """Lowers every frequency that is hardly louder than the silence of the recording."""
    size, hop = 512, 128
    window = np.hanning(size + 1)[:-1]

    def spectra(signal):
        return np.array([np.fft.rfft(signal[begin:begin + size] * window) for begin in range(0, len(signal) - size, hop)])

    quiet = np.mean(np.abs(spectra(silence)) ** 2, axis=0)
    padded = np.pad(samples, size)
    result, weight = np.zeros(len(padded)), np.zeros(len(padded))
    for index, spectrum in enumerate(spectra(padded)):
        gain = np.sqrt(np.maximum(1 - 4 * quiet / np.maximum(np.abs(spectrum) ** 2, 1e-20), 0.01))
        begin = index * hop
        result[begin:begin + size] += np.fft.irfft(spectrum * gain, size) * window
        weight[begin:begin + size] += window ** 2
    return (result / np.maximum(weight, 1e-3))[size:-size]


def seat_belt(begin, end, fade_out):
    margin = 0.1
    samples = m.filtered(load(840878, begin - margin, end + margin), 110, None, 2)
    count = int(margin * m.RATE)
    return faded(without_noise(samples, load(840878, 9.75, 10.15))[count:-count], 0.001, fade_out)


@sound("part_snap", -27)
def part_snap():
    return seat_belt(9.045, 9.205, 0.045)


@sound("part_out", -28)
def part_out():
    """Only the first of the two clicks."""
    return seat_belt(10.225, 10.325, 0.03)


# ---------------------------------------------------------------- interface

@sound("click", -25)
def click():
    return faded(load(677861), 0.001, 0.01)


@sound("denied", -24)
def denied():
    """60 % of the speed."""
    return faded(resample(load(859155, 0, 0.25), 1 / 0.6), 0.002, 0.03)


@sound("buy", -20)
def buy():
    return faded(load(184438, 0.05, 1.55, True), 0.002, 0.2)


@sound("notification", -22)
def notification():
    return faded(load(542043, 0, None, True), 0.001, 0.1)


# ---------------------------------------------------------------- music

def leveled(samples, rate):
    """Raises quiet and lowers loud parts slowly, so a song stays in the background from beginning to end."""
    step = rate // 2
    count = samples.shape[1] // step
    levels = np.array([m.loudness_of(samples[:, max(0, (index - 5) * step):(index + 6) * step], True) for index in range(count)])
    wanted = np.clip((m.loudness_of(samples, True) - levels) * 0.65, -9, 9)
    smooth = np.convolve(np.pad(wanted, 6, mode="edge"), np.hanning(15)[1:-1] / np.hanning(15).sum(), mode="valid")
    gain = np.interp(np.arange(samples.shape[1]), (np.arange(count) + 0.5) * step, smooth)
    return samples * 10 ** (gain / 20)


def write_music(name, number, end):
    samples = load(number, 0, end, True, True)
    path = next(SOURCE.glob(f"{number}__*"))
    rate = int(aud.Sound.file(str(path)).specs[0])
    m.RATE = rate
    samples = faded(leveled(samples, rate), 0.02, 2.0, rate)
    samples *= 10 ** ((MUSIC_LOUDNESS - m.loudness_of(samples, True)) / 20)
    peak = np.max(np.abs(samples))
    if peak > m.PEAK_LIMIT:
        raise ValueError(f"{name} would clip")
    target = m.FOLDER / f"{name}.ogg"
    aud.Sound.buffer(samples.T.astype(np.float32).copy(order="C"), rate).write(
        str(target), rate, aud.CHANNELS_STEREO, aud.FORMAT_FLOAT32, aud.CONTAINER_OGG, aud.CODEC_VORBIS, MUSIC_BIT_RATE)
    written = np.array(aud.Sound.file(str(target)).data(), dtype=float).reshape(-1, 2).T
    print(f"{name:22} {written.shape[1] / rate:7.2f} s  peak {20 * np.log10(np.abs(written).max()):6.1f} dB  loudness {m.loudness_of(written, True):6.1f}")
    m.RATE = 44100


# The songs end where their silence begins.
SONGS = {"music_1": (746329, 59.9), "music_2": (676858, 162.5), "music_3": (685302, 141.0), "music_4": (866734, 50.0)}


def main():
    wanted = ARGUMENTS[1:] or [*SOUNDS, *SONGS]
    for name in wanted:
        if name in SONGS:
            write_music(name, *SONGS[name])
            continue
        function, target, loop = SOUNDS[name]
        samples = m.prepared(function(), target, loop)
        m.write_wav(m.FOLDER / f"{name}.wav", samples, m.RATE, loop, np.random.default_rng(1))
        peak = 20 * np.log10(np.max(np.abs(samples)))
        print(f"{name:22} {samples.shape[1] / m.RATE:7.2f} s  {samples.shape[0]} ch  peak {peak:6.1f} dB  loudness {m.loudness_of(samples, loop):6.1f}  target {target}")


if __name__ == "__main__":
    main()
