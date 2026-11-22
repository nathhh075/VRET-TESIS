# Genera efectos sinteticos. Uso: blender --background --python generar_efectos.py -- <carpeta_salida>
import sys, os, wave
import numpy as np

SR = 32000
rng = np.random.default_rng(2024)  # semilla fija: salida reproducible
DB = lambda v: 20 * np.log10(max(v, 1e-12))


def banda(n, f_lo, f_hi, g=None):
    """Ruido periodico por construccion: sintesis en frecuencia (irfft) sobre n muestras exactas."""
    f = np.fft.rfftfreq(n, 1 / SR)
    amp = 1 / (1 + np.exp(-(f - f_lo) / 15)) / (1 + np.exp((f - f_hi) / 25))
    esp = amp * np.exp(1j * (g or rng).uniform(0, 2 * np.pi, f.size))
    esp[0] = 0
    x = np.fft.irfft(esp, n)
    return x / x.std()


def polea():
    dur = 4
    n = SR * dur
    t = np.arange(n) / SR
    # ciclos enteros en 4 s => moduladores periodicos; frecuencias incomensurables dan irregularidad
    mod = lambda k: 1 + 0.5 * np.sin(2 * np.pi * k * t / dur + rng.uniform(0, 6.28))
    gr = banda(n, 150, 600) * np.clip(mod(23) * mod(37) * mod(61) / 2, 0.1, None)
    gr += 0.5 * banda(n, 150, 350) * mod(9)  # cuerpo grave
    sil = np.sin(2 * np.pi * 2500 * t) + 0.5 * np.sin(2 * np.pi * 2900 * t + 1.0)  # 10000 y 11600 ciclos
    x = gr / gr.std() + 0.05 * sil
    x -= x.mean()
    return x * 10 ** (-25 / 20) / np.sqrt(np.mean(x ** 2))


def resonador(x, f, tau):
    th = np.arange(int(tau * 6 * SR)) / SR
    h = np.exp(-th / tau) * np.sin(2 * np.pi * f * th)
    return np.convolve(x, h)[: x.size]


def tabla(dur, f_hi, centro, gap):
    """Paso sobre tablas de madera: golpe sordo de ruido grave + toc seco + crujido leve (stick-slip) sin tono sostenido."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    ataque = np.minimum(1, t / 0.002)
    golpe = banda(n, 55, f_hi) * np.exp(-t / 0.055) * ataque   # grave amortiguado, ~40-80 ms
    toc = banda(n, 250, 3500) * np.exp(-t / 0.007) * ataque    # chasquido de banda ancha en el impacto
    # crujido: rafagas de ruido por filtros anchos (sin resonancia larga), irregulares y debiles
    cru = np.zeros(n)
    for _ in range(rng.integers(2, 5)):
        t0 = rng.uniform(0.04, dur * 0.7)
        c = centro * rng.uniform(0.7, 1.4)
        largo = rng.uniform(0.02, 0.07)
        sf = banda(n, c * 0.5, c * 2.0)
        env = np.clip(1 - np.abs(t - t0 - largo / 2) / (largo / 2), 0, None)
        # stick-slip: la rafaga se corta en micro-pulsos de separacion irregular
        pulsos = (np.sin(2 * np.pi * np.cumsum(1 / gap * rng.uniform(0.6, 1.4, n)) / SR) > 0.3)
        cru += sf * env * pulsos * rng.uniform(0.5, 1.0)
    x = 1.0 * golpe + 0.35 * toc + 0.22 * cru
    x *= np.exp(-t / (dur * 0.6))
    x -= x.mean()
    x *= ataque                                         # tras quitar la media, parte de cero
    fin = int(0.08 * SR)
    x[-fin:] *= 0.5 * (1 + np.cos(np.pi * np.arange(fin) / fin))  # cierra a cero sin clic
    return x * 10 ** (-4.5 / 20) / np.abs(x).max()


def felicitaciones():
    """Arpegio ascendente do5-mi5-sol5-do6 con timbre de campana/celesta, colchon calido y destello agudo."""
    dur = 2.0
    n = int(dur * SR)
    t = np.arange(n) / SR
    x = np.zeros(n)
    notas = [(523.25, 0.0), (659.25, 0.17), (783.99, 0.34), (1046.5, 0.51)]
    for f0, t0 in notas:
        tn = np.clip(t - t0, 0, None)
        tau0 = 0.9 if f0 > 1000 else 0.55
        for p, a, tau in [(1, 1.0, tau0), (2.0, 0.35, 0.5 * tau0), (3.01, 0.15, 0.3 * tau0), (4.1, 0.1, 0.18 * tau0), (5.43, 0.05, 0.1 * tau0)]:
            x += a * np.sin(2 * np.pi * f0 * p * tn) * np.exp(-tn / tau) * (t >= t0) * np.minimum(1, tn / 0.004)
    # colchon: acorde de do mayor suave, con ligero desafine y entrada lenta
    pad = np.zeros(n)
    for f0 in (261.63, 329.63, 392.0, 523.25):
        for d in (-0.6, 0.6):
            pad += np.sin(2 * np.pi * (f0 + d) * t) + 0.3 * np.sin(2 * np.pi * 2 * (f0 + d) * t)
    env = np.interp(t, [0, 0.35, 1.2, dur], [0, 1, 0.8, 0])
    x = x / np.abs(x).max() + 0.12 * pad / np.abs(pad).max() * env
    # destello: tintineos rapidos que suben por una escala pentatonica sobre do7
    for i, f in enumerate([2093.0, 2349.3, 2637.0, 3135.9, 3520.0, 3951.1, 4186.0]):
        tn = np.clip(t - (0.66 + 0.045 * i), 0, None)
        x += 0.07 * np.sin(2 * np.pi * f * tn) * np.exp(-tn / 0.1) * (t >= 0.66 + 0.045 * i) * np.minimum(1, tn / 0.002)
    y = x.copy()
    for d, g in [(0.047, 0.3), (0.083, 0.22), (0.131, 0.16), (0.179, 0.1)]:  # eco decreciente
        k = int(d * SR)
        y[k:] += g * x[:-k]
    y -= y.mean()
    fin = int(0.5 * SR)
    y[-fin:] *= 0.5 * (1 + np.cos(np.pi * np.arange(fin) / fin))
    return y * 10 ** (-4 / 20) / np.abs(y).max()


def ruido_perfil(n, g, perfil):
    """Ruido periodico (irfft) con magnitud perfil(f) suave y fase aleatoria: sin picos espectrales."""
    f = np.fft.rfftfreq(n, 1 / SR)
    esp = perfil(f) * np.exp(1j * g.uniform(0, 2 * np.pi, f.size))
    esp[0] = 0
    x = np.fft.irfft(esp, n)
    return x / x.std()


def motor_rueda():
    """Accionamiento oido desde la cabina, a ~20 m: rodadura grave lejana, golpe sordo de las juntas del aro
    al pasar por los neumaticos y un soplo de aire tenue. Sin tonos. Periodico (8 s)."""
    g = np.random.default_rng(7101)
    dur = 8
    n = SR * dur
    t = np.arange(n) / SR
    # retumbo: ruido tipo marron/rosa entre ~35 y 300 Hz con ondulacion lenta (ciclos enteros => bucle)
    ret = ruido_perfil(n, g, lambda f: (f / 35) ** 2 / (1 + (f / 35) ** 2) / np.sqrt(1 + (f / 60) ** 2) / (1 + (f / 300) ** 4))
    ret *= 1 + 0.2 * np.sin(2 * np.pi * 1 * t / dur + g.uniform(0, 6.28)) + 0.12 * np.sin(2 * np.pi * 3 * t / dur + g.uniform(0, 6.28))
    # golpes sordos: 5 juntas en 8 s (periodo 1.6 s) con jitter y amplitud irregular, envueltos circularmente
    lg = int(0.7 * SR)
    tt = np.arange(lg) / SR
    gol = np.zeros(n)
    for k in range(5):
        t0 = (k * dur / 5 + g.uniform(-0.12, 0.12)) % dur
        r = ruido_perfil(lg, g, lambda f: (f / 30) ** 2 / (1 + (f / 30) ** 2) / (1 + (f / 110) ** 4))
        ev = r * np.minimum(1, tt / 0.012) * np.exp(-tt / 0.09) * g.uniform(0.7, 1.3)
        idx = (int(t0 * SR) + np.arange(lg)) % n
        gol[idx] += ev
    aire = ruido_perfil(n, g, lambda f: 1 / (1 + np.exp(-(f - 300) / 40)) / (1 + np.exp((f - 2000) / 150)))
    aire *= 1 + 0.4 * np.sin(2 * np.pi * 2 * t / dur + g.uniform(0, 6.28)) + 0.2 * np.sin(2 * np.pi * 5 * t / dur + g.uniform(0, 6.28))
    x = ret + 0.9 * gol / gol.std() + 0.07 * aire
    x -= x.mean()
    return x * 10 ** (-27 / 20) / np.sqrt(np.mean(x ** 2))


def crujido_rueda():
    """Cabina colgando y balanceandose: 3 crujidos lentos de pivote bajo carga (ruido de friccion filtrado con
    centro que se desliza y aleteo stick-slip), algun tic leve de asentamiento y lecho de viento. Periodico (10 s)."""
    g = np.random.default_rng(7202)
    dur = 10
    n = SR * dur
    t = np.arange(n) / SR
    largo = int(1.5 * SR)
    buf = np.zeros(n + largo)
    for t0, d, f0, f1 in [(1.2, 0.9, 520, 880), (4.8, 0.6, 1250, 700), (7.7, 1.1, 480, 340)]:
        t0 += g.uniform(-0.3, 0.3)
        m = int(d * SR)
        u = np.arange(m) / m
        fc = f0 * (f1 / f0) ** (u * u * (3 - 2 * u)) * (1 + 0.05 * np.sin(2 * np.pi * g.uniform(2, 4) * u))  # glissando suave
        w = 2 * np.sin(np.pi * fc / SR)
        q = 1 / 3.5  # Q ~ 3.5: banda estrecha pero no resonante
        e = g.standard_normal(m)
        bp = np.zeros(m); lp = bd = 0.0
        for i in range(m):  # filtro de variables de estado de frecuencia variable
            lp += w[i] * bd
            hp = e[i] - lp - q * bd
            bd += w[i] * hp
            bp[i] = bd
        fase = 2 * np.pi * np.cumsum(g.uniform(18, 38, m)) / SR  # stick-slip: aleteo irregular
        flut = np.clip(0.55 + 0.6 * np.sin(fase) + 0.2 * np.sin(2.3 * fase + 1), 0.05, None)
        ev = bp * flut * np.sin(np.pi * u) ** 1.5
        k = int(t0 * SR) % n
        buf[k:k + m] += ev / np.abs(ev).max() * g.uniform(0.7, 1.0)
    # ticks de madera/metal al asentarse: ruido corto y grave
    ker = np.exp(-np.arange(int(0.004 * SR)) / (0.0006 * SR))
    for t0 in (3.1, 9.0):
        tic = np.convolve(g.standard_normal(int(0.03 * SR)), ker)[: int(0.03 * SR)]
        tic *= np.exp(-np.arange(tic.size) / (0.006 * SR))
        k = int((t0 + g.uniform(-0.3, 0.3)) * SR) % n
        buf[k:k + tic.size] += 0.25 * tic / np.abs(tic).max()
    x = buf[:n].copy()
    x[:largo] += buf[n:]  # la cola pasa por el inicio: sin costura
    cama = ruido_perfil(n, g, lambda f: 1 / (1 + np.exp(-(f - 100) / 20)) / (1 + np.exp((f - 1200) / 120)))
    cama *= 1 + 0.4 * np.sin(2 * np.pi * 2 * t / dur + g.uniform(0, 6.28)) + 0.2 * np.sin(2 * np.pi * 7 * t / dur + g.uniform(0, 6.28))
    x = x / x.std() + 0.25 * cama
    x = np.tanh(x / (2.5 * x.std()))
    x -= x.mean()
    return x * 10 ** (-29.5 / 20) / np.sqrt(np.mean(x ** 2))


def pico_espectral(y):
    """Maximo del espectro suavizado (150 Hz-8 kHz) entre su mediana: alto = tono sostenido tipo tecla de piano."""
    n = 1 << 15
    m = np.abs(np.fft.rfft(np.pad(y, (0, max(0, n - y.size)))[:n] * np.hanning(n)))
    s = np.convolve(m, np.ones(15) / 15, "same")
    f = np.fft.rfftfreq(n, 1 / SR)
    s = s[(f > 150) & (f < 8000)]
    return s.max() / np.median(s)


def escribir_y_verificar(x, ruta, bucle=False, rms_lim=(-28, -22), dur_max=1.6, pico_esp_max=None):
    with wave.open(ruta, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(np.round(x * 32767).astype("<i2").tobytes())
    with wave.open(ruta) as w:
        sr, ch, sw, n = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.getnframes()
        y = np.frombuffer(w.readframes(n), "<i2").astype(float) / 32768
    pico, rms = DB(np.abs(y).max()), DB(np.sqrt(np.mean(y ** 2)))
    assert (sr, ch, sw) == (SR, 1, 2) and abs(y.mean()) < 1e-3 and np.abs(y).max() < 0.99
    msg = f"{os.path.basename(ruta):16s} {n/sr:.2f}s {sr}Hz {ch}ch pico {pico:.1f} rms {rms:.1f} media {y.mean():.1e}"
    if bucle:
        d = np.abs(np.diff(y))
        sal = abs(y[0] - y[-1])
        msg += f" salto {sal:.2e} (dif tipica {np.median(d):.2e}, media {d.mean():.2e})"
        assert rms_lim[0] <= rms <= rms_lim[1] and pico < -6 and sal < 5 * d.mean(), "bucle"
    else:
        msg += f" x0 {y[0]:.1e} xN {y[-1]:.1e}"
        if pico_esp_max:  # los Tablas antiguos (seno + resonadores) daban 546-681
            pe = pico_espectral(y * 32768)
            msg += f" pico_esp {pe:.0f}"
            assert pe < pico_esp_max, "tonal"
        assert -6 <= pico <= -3 and abs(y[0]) < 1e-3 and abs(y[-1]) < 1e-3 and 0.3 <= n / sr <= dur_max, "efecto"
    print(msg)


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out, exist_ok=True)
    escribir_y_verificar(polea(), os.path.join(out, "PoleaRodando.wav"), bucle=True)
    # (duracion, tope grave del golpe en Hz, centro del crujido en Hz, separacion de micro-pulsos en s)
    cfg = [(0.45, 200, 900, 0.008), (0.35, 250, 1200, 0.006), (0.58, 160, 700, 0.010)]
    for i, c in enumerate(cfg, 1):
        escribir_y_verificar(tabla(*c), os.path.join(out, f"Tablas{i}.wav"), pico_esp_max=150)
    escribir_y_verificar(felicitaciones(), os.path.join(out, "Felicitaciones.wav"), dur_max=2.2)
    escribir_y_verificar(motor_rueda(), os.path.join(out, "RuedaMotor.wav"), bucle=True)
    escribir_y_verificar(crujido_rueda(), os.path.join(out, "RuedaCrujido.wav"), bucle=True, rms_lim=(-31, -26))
