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


def colocar(buf, ev, t0):
    """Suma un evento en buf con indices circulares: la cola vuelve al inicio y el bucle no tiene costura."""
    buf[(int(t0 * SR) + np.arange(ev.size)) % buf.size] += ev


def mecanismo_rueda():
    """Maquinaria de la rueda oida desde la cabina: motor electrico grande (60 Hz y armonicos con leve modulacion),
    reductor de engranajes (tono de engrane y ruido), traqueteo de cadena, golpe sordo rítmico del mecanismo,
    rodamientos y algun chirrido metalico suave. Periodico por construccion (8-10 s, ciclos enteros)."""
    g = np.random.default_rng(7303)
    dur = 10
    n = SR * dur
    t = np.arange(n) / SR
    fase = lambda: g.uniform(0, 6.28)
    # motor: fundamental con FM lenta (carga variable) y armonicos decrecientes
    ph = 2 * np.pi * 60 * t + 0.4 * np.sin(2 * np.pi * 3 * t / dur + fase())
    motor = sum(a * np.sin(k * ph + fase()) for k, a in [(1, 1), (2, .6), (3, .45), (4, .25), (6, .15), (8, .08)])
    motor *= 1 + 0.08 * np.sin(2 * np.pi * 3 * t / dur + fase()) + 0.05 * np.sin(2 * np.pi * 7 * t / dur + fase())
    ret = ruido_perfil(n, g, lambda f: (f / 20) ** 2 / (1 + (f / 20) ** 2) / (1 + (f / 200) ** 2))
    # reductor: tono de engrane (410 Hz = dientes x vueltas) con aleteo a la frecuencia de giro (3,2 Hz) + ruido de banda
    wob = 1 + 0.3 * np.sin(2 * np.pi * 32 * t / dur + fase())
    eng = sum(a * np.sin(2 * np.pi * f * t + fase()) for f, a in [(410, 1), (820, .4), (1230, .15)]) * wob
    engr = ruido_perfil(n, g, lambda f: np.exp(-((f - 600) / 350) ** 2)) * wob
    # cadena: 14 eslabones/s, burbujas cortas de ruido de banda media; cada 14 el eslabon de tension suena mas
    lc = int(0.025 * SR)
    tc = np.arange(lc) / SR
    plant = [ruido_perfil(lc, g, lambda f, c=c: np.exp(-((f - c) / 1500) ** 2)) * np.minimum(1, tc / 0.0005) * np.exp(-tc / 0.004)
             for c in g.uniform(1800, 3200, 6)]
    cad = np.zeros(n)
    for k in range(140):
        colocar(cad, plant[g.integers(6)] * g.uniform(0.6, 1.0) * (1.6 if k % 14 == 0 else 1), (k / 14 + g.uniform(-0.004, 0.004)) % dur)
    # golpe sordo del mecanismo: 8 en 10 s, con jitter
    lt = int(0.3 * SR)
    tt = np.arange(lt) / SR
    gol = np.zeros(n)
    for k in range(8):
        r = ruido_perfil(lt, g, lambda f: (f / 40) ** 2 / (1 + (f / 40) ** 2) / (1 + (f / 250) ** 4))
        ev = (np.sin(2 * np.pi * 65 * tt + fase()) + 0.5 * r) * np.minimum(1, tt / 0.004) * np.exp(-tt / 0.06)
        colocar(gol, ev * g.uniform(0.8, 1.2), (k * 1.25 + g.uniform(-0.03, 0.03)) % dur)
    # chirridos metalicos esporadicos: ruido de banda muy estrecha con aleteo, breves y suaves
    chi = np.zeros(n)
    for t0, fc in [(1.8, 2300), (5.3, 1750), (8.4, 2800)]:
        lq = int(g.uniform(0.35, 0.55) * SR)
        u = np.arange(lq) / lq
        r = ruido_perfil(lq, g, lambda f: np.exp(-((f - fc) / 90) ** 2))
        colocar(chi, r * np.sin(np.pi * u) ** 2 * (1 + 0.5 * np.sin(2 * np.pi * g.uniform(8, 14) * u + fase())), t0)
    rod = ruido_perfil(n, g, lambda f: np.exp(-((f - 4200) / 1800) ** 2)) * (1 + 0.3 * np.sin(2 * np.pi * 2 * t / dur + fase()))
    nz = lambda x: x / x.std()
    x = nz(motor) + 0.6 * ret + 0.35 * nz(eng) + 0.2 * engr + 0.35 * nz(cad) + 0.6 * nz(gol) + 0.2 * nz(chi) + 0.1 * rod
    x -= x.mean()
    return x * 10 ** (-24 / 20) / np.sqrt(np.mean(x ** 2))


def musica_feria():
    """Vals original de organillo de feria (compas 3/4, sol mayor, 160 ppm, 32 compases = 36 s): melodia sobre tubos de
    organo (armonicos, vibrato, soplo de aire), bajo y acordes 'oom-pah-pah', bombo y platillo suaves, eco de sala.
    Las notas se suman con indices circulares: el bucle empalma de forma continua."""
    g = np.random.default_rng(7404)
    beat = 60 / 160
    n = int(32 * 3 * beat * SR)
    buf = lambda: np.zeros(n)
    midi = lambda m: 440 * 2 ** ((m - 69) / 12)

    def nota(dst, m, t0, dur, amp, arm, vib=0.004):
        d = dur + 0.06
        tn = np.arange(int(d * SR)) / SR
        ph = 2 * np.pi * midi(m) * tn + vib * np.sin(2 * np.pi * 5.5 * tn + g.uniform(0, 6.28)) * (midi(m) / 200)
        y = sum(a * np.sin(k * ph) for k, a in enumerate(arm, 1))
        env = np.minimum(1, tn / 0.015) * np.where(tn < dur, 1, np.maximum(0, 1 - (tn - dur) / 0.06))
        y = y * env * amp
        n_aire = int(0.04 * SR)
        y[:n_aire] += 0.05 * amp * g.standard_normal(n_aire) * np.exp(-np.arange(n_aire) / (0.01 * SR))   # soplo al abrir el tubo
        colocar(dst, y, t0)

    G, C, D7, Am, Em = (43, [59, 62, 67]), (48, [60, 64, 67]), (50, [60, 66, 69]), (45, [60, 64, 69]), (40, [59, 64, 67])
    A1 = [[(71, 1), (74, 1), (79, 1)], [(78, 1.5), (76, .5), (74, 1)], [(72, 1), (76, 1), (79, 1)], [(79, 1.5), (74, .5), (71, 1)],
          [(69, 1), (72, 1), (76, 1)], [(74, 1), (78, 1), (72, 1)]]
    A_half = A1 + [[(71, 1), (74, .5), (76, .5), (74, 1)], [(78, 1), (74, 1), (69, 1)]]
    A_full = A1 + [[(71, 1), (74, 1), (79, 1)], [(79, 3)]]
    B = [[(76, 1), (79, 1), (84, 1)], [(83, .5), (81, .5), (79, 1), (76, 1)], [(74, 1), (79, 1), (83, 1)], [(79, 1.5), (76, .5), (79, 1)],
         [(81, 1), (84, 1), (81, 1)], [(78, 1), (81, 1), (84, 1)], [(83, 1), (79, 1), (74, 1)], [(74, 1.5), (72, .5), (69, 1)]]
    arm_A = [G, G, C, G, Am, D7, G, G]
    arm_half = [G, G, C, G, Am, D7, G, D7]
    arm_B = [C, C, G, Em, Am, D7, G, D7]
    secciones = [(A_half, arm_half), (A_full, arm_A), (B, arm_B), (A_full, arm_A)]
    mel, bajo, acor, perc = buf(), buf(), buf(), buf()
    org = [1, .5, .35, .25, .15, .1, .07]
    bar = 0
    for melod, armon in secciones:
        for compas, (bs, tri) in zip(melod, armon):
            t0 = bar * 3 * beat
            tm = t0
            for m, b in compas:
                nota(mel, m, tm, b * beat * 0.88, 1.0, org)
                tm += b * beat
            nota(bajo, bs, t0, beat * 0.8, 0.6, [1, .6, .3])
            for p in (1, 2):
                for m in tri:
                    nota(acor, m, t0 + p * beat, beat * 0.55, 0.22, [1, .4, .2, .1])
            tb = np.arange(int(0.25 * SR)) / SR
            colocar(perc, np.sin(2 * np.pi * (50 * tb + 40 * 0.035 * (1 - np.exp(-tb / 0.035)))) * np.exp(-tb / 0.09) * 0.5, t0)   # bombo: barrido de 90 a 50 Hz
            for p in (1, 2):
                lp = int(0.12 * SR)
                tp = np.arange(lp) / SR
                colocar(perc, ruido_perfil(lp, g, lambda f: 1 / (1 + np.exp(-(f - 3500) / 300))) * np.exp(-tp / 0.03) * 0.12, t0 + p * beat)   # platillo
            bar += 1
    x = mel + 0.9 * acor + bajo + 0.7 * perc
    for d, k in [(0.11, 0.22), (0.23, 0.12)]:   # eco de sala, circular
        x = x + k * np.roll(x, int(d * SR))
    x -= x.mean()
    return x * 10 ** (-23 / 20) / np.sqrt(np.mean(x ** 2))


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
    escribir_y_verificar(mecanismo_rueda(), os.path.join(out, "RuedaMecanismo.wav"), bucle=True)
    escribir_y_verificar(musica_feria(), os.path.join(out, "MusicaFeria.wav"), bucle=True, rms_lim=(-26, -20))
