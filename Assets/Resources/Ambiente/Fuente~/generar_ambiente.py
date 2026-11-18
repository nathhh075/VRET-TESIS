# Genera los bucles de ambiente. Uso: blender --background --python generar_ambiente.py -- <carpeta_salida>
import sys, os, wave
import numpy as np

SR, DUR = 32000, 24
N = SR * DUR
T = np.arange(N) / SR
rng = np.random.default_rng(12345)  # semilla fija: salida reproducible


def banda(f_lo, f_hi, pendiente_db_oct=0.0):
    """Ruido periodico por construccion: se sintetiza en frecuencia (irfft), asi N muestras cierran en bucle exacto."""
    f = np.fft.rfftfreq(N, 1 / SR)
    amp = ((f >= f_lo) & (f <= f_hi)).astype(float)
    # caida espectral respecto a f_lo; el ruido blanco plano se evita
    amp *= (np.maximum(f, 1) / max(f_lo, 1)) ** (pendiente_db_oct / 6.02)
    amp *= 1 / (1 + np.exp((f - f_hi) / 60))  # borde suave
    esp = amp * np.exp(1j * rng.uniform(0, 2 * np.pi, f.size))
    esp[0] = 0
    x = np.fft.irfft(esp, N)
    return x / x.std()


def lfo(k, prof, fase=None):
    """Modulador lento: k ciclos enteros en 24 s, por tanto periodico."""
    fase = rng.uniform(0, 2 * np.pi) if fase is None else fase
    return 1 + prof * np.sin(2 * np.pi * k * T / DUR + fase)


def viento(nivel, rafaga, grave):
    # Suma de bandas con modulacion independiente: equivale a mover la frecuencia de corte.
    bandas = [(40, 200, -6), (200, 700, -9), (700, 2000, -12), (2000, 5000, -15)]
    pesos = [grave, 0.8, 0.35, 0.12]
    x = 0
    for (lo, hi, p), w in zip(bandas, pesos):
        m = lfo(int(rng.integers(1, 4)), rafaga) * lfo(int(rng.integers(3, 7)), rafaga * 0.4)
        x = x + w * banda(lo, hi, p) * np.clip(m, 0.05, None)
    return nivel * x


def trino(f0, f1, dur, vib_hz, vib_prof, pulsos):
    n = int(dur * SR)
    t = np.arange(n) / SR
    s = np.zeros(n)
    for p in range(pulsos):
        a = int(p * n / pulsos)
        b = int((p + 0.7) * n / pulsos)
        m = b - a
        u = np.linspace(0, 1, m)
        fr = f0 + (f1 - f0) * u ** 1.5
        fr = fr * (1 + vib_prof * np.sin(2 * np.pi * vib_hz * u * m / SR))
        s[a:b] += np.sin(2 * np.pi * np.cumsum(fr) / SR) * np.sin(np.pi * u) ** 2
    return s


def pajaros():
    y = np.zeros(N)
    tipos = [(3200, 4800, 0.35, 28, 0.02, 3), (4200, 2800, 0.5, 14, 0.04, 2), (2600, 3600, 0.8, 9, 0.03, 5)]
    t = 1.0
    while t < 22.0:
        tp = tipos[int(rng.integers(0, 3))]
        s = trino(*tp) * rng.uniform(0.5, 1.0)
        i = int(t * SR)
        if i + s.size < N - SR // 2:  # no cruza la union
            y[i:i + s.size] += s
        t += rng.uniform(2.0, 5.5)
    return y


def escena(nombre):
    if nombre == "ZonaCalma":
        x = viento(1.0, 0.5, 0.25) + 0.5 * banda(3000, 7000, -9) * np.clip(lfo(5, 0.9), 0, None) ** 3
        x = x / x.std() + 0.35 * pajaros() / 0.25
    elif nombre == "Edificio":
        x = 1.0 * banda(80, 400, -6) * lfo(2, 0.35) * lfo(3, 0.2) + 0.25 * viento(1.0, 0.4, 0.2) / 1.0
    elif nombre == "RuedaFortuna":
        x = viento(1.0, 0.45, 0.8)
    else:  # Acantilado
        x = viento(1.0, 0.75, 1.4) + 0.9 * banda(25, 90, -6) * lfo(2, 0.5)
        # silbido sutil, solo en picos de rafaga
        sil = banda(1800, 2400, 0) * np.clip(np.sin(2 * np.pi * 3 * T / DUR + 1.0), 0, None) ** 4
        x = x / x.std() + 0.08 * sil
    # sin continua, sin energia por encima de 8 kHz
    esp = np.fft.rfft(x)
    f = np.fft.rfftfreq(N, 1 / SR)
    esp[f < 20] = 0
    esp[f > 8000] = 0
    x = np.fft.irfft(esp, N)
    objetivo = {"ZonaCalma": -29, "Edificio": -27, "RuedaFortuna": -27, "Acantilado": -25}[nombre]
    x *= 10 ** (objetivo / 20) / np.sqrt(np.mean(x ** 2))
    return x


def verificar(ruta):
    with wave.open(ruta) as w:
        sr, ch, sw, n = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.getnframes()
        x = np.frombuffer(w.readframes(n), "<i2").astype(float) / 32768
    d = np.abs(np.diff(x))
    d2 = np.abs(np.diff(x, 2))
    db = lambda v: 20 * np.log10(max(v, 1e-12))
    sal = abs(x[0] - x[-1])
    pend = abs((x[-1] - x[-2]) - (x[1] - x[0]))
    assert (sr, ch, sw, n) == (SR, 1, 2, N), "formato"
    assert -30 <= db(np.sqrt(np.mean(x ** 2))) <= -24 and db(np.abs(x).max()) < -6 and abs(x.mean()) < 1e-3
    print(f"{os.path.basename(ruta):17s} {n/sr:.1f}s {sr}Hz {ch}ch pico {db(np.abs(x).max()):.1f} rms {db(np.sqrt(np.mean(x**2))):.1f} "
          f"media {x.mean():.1e} salto {sal:.2e} (dif tipica {np.median(d):.2e}, media {d.mean():.2e}) "
          f"pend {pend:.2e} (2a dif tipica {np.median(d2):.2e})")
    assert sal < 5 * d.mean() and pend < 5 * d2.mean(), "costura"


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out, exist_ok=True)
    for nom in ["ZonaCalma", "Edificio", "RuedaFortuna", "Acantilado"]:
        x = escena(nom)
        ruta = os.path.join(out, nom + ".wav")
        with wave.open(ruta, "wb") as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
            w.writeframes(np.round(x * 32767).astype("<i2").tobytes())
        verificar(ruta)
