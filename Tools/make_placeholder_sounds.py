"""
Number Cannon - simple placeholder sound effects.

    python Tools/make_placeholder_sounds.py

Writes small synthesised .wav files into
Assets/_Project/Resources/Audio/Placeholder/. They are only stand-ins: as
soon as a file with the same name exists in Assets/_Project/Resources/Audio/
(for example cannon_fire.mp3 from ElevenLabs) the game uses that one instead.
"""
import math
import os
import random
import struct
import wave

RATE = 44100
OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "_Project", "Resources", "Audio", "Placeholder")
os.makedirs(OUT, exist_ok=True)
random.seed(7)


def env(t, attack, decay):
    """fast attack, exponential decay"""
    if t < attack:
        return t / attack
    return math.exp(-(t - attack) / decay)


def tone(freq, t, kind="sine"):
    p = 2 * math.pi * freq * t
    if kind == "square":
        return 1.0 if math.sin(p) > 0 else -1.0
    if kind == "tri":
        return 2 / math.pi * math.asin(math.sin(p))
    return math.sin(p)


def render(length, fn):
    n = int(length * RATE)
    return [fn(i / RATE) for i in range(n)]


def lowpass(samples, k):
    out, y = [], 0.0
    for s in samples:
        y += k * (s - y)
        out.append(y)
    return out


def mix(*tracks):
    n = max(len(t) for t in tracks)
    return [sum(t[i] for t in tracks if i < len(t)) for i in range(n)]


def delay(samples, seconds):
    return [0.0] * int(seconds * RATE) + samples


def save(name, samples, gain=0.85):
    peak = max(1e-6, max(abs(s) for s in samples))
    data = b"".join(struct.pack("<h", int(max(-1, min(1, s / peak * gain)) * 32767)) for s in samples)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data)
    print("wrote", name, "%.2fs" % (len(samples) / RATE))


def noise(length, decay, k=1.0):
    raw = render(length, lambda t: random.uniform(-1, 1) * env(t, 0.002, decay))
    return lowpass(raw, k) if k < 1.0 else raw


def blip(freq, length, decay, kind="sine", slide=0.0):
    return render(length, lambda t: tone(freq * (1 + slide * t), t, kind) * env(t, 0.004, decay))


def arpeggio(freqs, step, length, decay, kind="tri"):
    tracks = [delay(blip(f, length, decay, kind), i * step) for i, f in enumerate(freqs)]
    return mix(*tracks)


# deep boom when firing
save("cannon_fire", mix(
    render(0.7, lambda t: tone(110 * math.exp(-t * 4.5) + 38, t) * env(t, 0.003, 0.22)),
    [s * 0.7 for s in noise(0.35, 0.06, 0.25)]))

# bright burst for a correct brick
save("brick_burst", mix(
    [s * 0.8 for s in noise(0.4, 0.07, 0.6)],
    render(0.45, lambda t: tone(90 * math.exp(-t * 6) + 50, t) * env(t, 0.002, 0.12) * 0.9),
    [s * 0.6 for s in arpeggio([784, 988, 1175, 1568], 0.045, 0.5, 0.16)]))

# soft, low thud for a wrong brick - informative, not a punishment
save("brick_wrong", mix(
    lowpass(blip(196, 0.3, 0.09, "tri", -0.6), 0.2),
    [s * 0.25 for s in noise(0.08, 0.02, 0.15)]), 0.6)

save("ball_catch", mix(
    lowpass(blip(150, 0.2, 0.05, "tri"), 0.3),
    [s * 0.5 for s in delay(blip(520, 0.18, 0.05, "sine", 1.5), 0.03)]), 0.7)

save("wall_bounce", blip(620, 0.08, 0.018, "tri"), 0.5)

save("ball_lost", render(0.7, lambda t: tone(330 * math.exp(-t * 2.2), t, "tri") * env(t, 0.01, 0.3)), 0.7)

save("powerup_drop", arpeggio([1319, 1047, 1319, 1568], 0.06, 0.3, 0.09, "sine"), 0.55)

save("powerup_collect", arpeggio([523, 659, 784, 1047, 1319], 0.055, 0.45, 0.14), 0.7)

save("menu_move", blip(880, 0.06, 0.015, "tri"), 0.4)

save("menu_select", mix(
    lowpass(blip(170, 0.22, 0.06, "tri"), 0.3),
    [s * 0.5 for s in delay(blip(700, 0.15, 0.04), 0.02)]), 0.7)

save("level_complete", arpeggio([523, 659, 784, 1047, 784, 1047, 1319], 0.11, 0.9, 0.3), 0.75)

save("star_pop", mix(blip(1175, 0.5, 0.16), [s * 0.5 for s in blip(1760, 0.5, 0.12)]), 0.6)

save("game_over", arpeggio([392, 330, 262, 196], 0.2, 0.9, 0.35, "tri"), 0.7)

save("streak_up", blip(660, 0.22, 0.07, "sine", 2.2), 0.45)
