# VRET · Documentación de la consola del operador y del visor

Este documento explica todo lo que se agregó al proyecto para que el operador (psicólogo) controle
desde un PC la sesión de exposición que el paciente ve en el Quest: la arquitectura, las escenas,
cada script, el protocolo de red, la interfaz y cómo se probó.

Para los pasos rápidos de uso (probar, compilar, Build Profiles) ver también `COMO-USAR-CONSOLA.md`.

---

## Índice

1. [Idea general](#1-idea-general)
2. [Estructura de carpetas y escenas](#2-estructura-de-carpetas-y-escenas)
3. [Cómo funciona una sesión, paso a paso](#3-cómo-funciona-una-sesión-paso-a-paso)
4. [Protocolo de red](#4-protocolo-de-red)
5. [Scripts de Común](#5-scripts-de-común-assetsscriptscomun)
6. [Scripts del Visor](#6-scripts-del-visor-assetsscriptsvisor)
7. [Scripts de la Consola](#7-scripts-de-la-consola-assetsscriptsconsola)
8. [Interfaz de la consola](#8-interfaz-de-la-consola)
9. [Escenas de entorno (greybox)](#9-escenas-de-entorno-greybox)
10. [Herramientas de editor (menú VRET)](#10-herramientas-de-editor-menú-vret)
11. [Decisiones de diseño y su justificación](#11-decisiones-de-diseño-y-su-justificación)
12. [Cambios en archivos que ya existían](#12-cambios-en-archivos-que-ya-existían)
13. [Cómo se verificó](#13-cómo-se-verificó)
14. [Cómo extender el sistema](#14-cómo-extender-el-sistema)
15. [Pendientes y limitaciones conocidas](#15-pendientes-y-limitaciones-conocidas)

---

## 1. Idea general

El sistema tiene dos programas que salen del **mismo proyecto de Unity**:

| | Visor | Consola |
|---|---|---|
| Dispositivo | Meta Quest (Android) | PC del consultorio (Windows) |
| Escena de inicio | `Visor_Inicio` | `Consola_Inicio` |
| Quién lo usa | El paciente (solo observa) | El operador (controla todo) |
| Qué hace | Muestra el entorno, mueve al paciente por la ruta, aplica los parámetros | Elige peldaños, ajusta parámetros, ve la vista espejo, registra SUDS y la sesión |

Los **entornos** (Edificio, Rueda de la fortuna, Acantilado y Zona de calma) son escenas aparte. Las dos
escenas de inicio los cargan de forma **aditiva**, así que los dos programas tienen exactamente la
misma geometría.

```
┌──────────────── Quest (Android) ─────────────────┐                 ┌──────────────── PC (Windows) ─────────────────┐
│ Visor_Inicio                                     │   UDP 47801     │ Consola_Inicio                                │
│   ServidorVisor  ── baliza "aquí estoy" (1/s) ───┼────────────────▶│   ClienteConsola (descubre y se conecta)      │
│                  ◀── Comandos ───────────────────┼─── TCP 47800 ───│   ConsolaOperador + interfaz (UI Toolkit)     │
│   SesionVisor    ── EstadoVisor (20/s) ──────────┼────────────────▶│   CamaraReplica → "Vista del paciente"        │
│   RecorridoPaciente (mueve al paciente)          │                 │                                               │
│   + entorno cargado ─ ParametrosEntorno          │                 │   + mismo entorno ─ ParametrosEntorno         │
└──────────────────────────────────────────────────┘                 └───────────────────────────────────────────────┘
```

**Idea clave para la tesis:** no se transmite video. El visor envía la pose de la cabeza del
paciente y los parámetros vigentes; la consola carga el mismo entorno, le aplica esos mismos
valores con **el mismo componente** (`ParametrosEntorno`) y dibuja la escena desde esa pose. Por
eso el operador ve exactamente lo que ve el paciente, con muy poco ancho de banda.

---

## 2. Estructura de carpetas y escenas

```
Assets/
├─ Escenas/
│  ├─ Visor_Inicio.unity          Camera Rig de Meta + PortadorPaciente + SesionVisor
│  ├─ Consola_Inicio.unity        Cámaras + objeto "Consola" con la interfaz
│  └─ Entornos/
│     ├─ Edificio.unity           Nivel 1: balcón de un edificio
│     ├─ RuedaFortuna.unity         Nivel 2: rueda de la fortuna en un parque
│     ├─ Acantilado.unity         Nivel 3: tirolesa entre acantilados
│     ├─ ZonaCalma.unity          Inicio de la sesión y destino de la emergencia
│     └─ Materiales/              Materiales de los entornos
├─ Scripts/
│  ├─ Comun/    VRET.Comun.asmdef     Lo que usan los dos programas
│  ├─ Visor/    VRET.Visor.asmdef     Solo el visor
│  │  └─ Recorrido/                   RecorridoPaciente (movido aquí)
│  └─ Consola/  VRET.Consola.asmdef   Solo la consola
│     ├─ Datos/                       Pacientes, jerarquía, registro de sesión
│     └─ Interfaz/                    Pantallas, controles, Consola.uss, tema y PanelSettings
├─ Modelos/                           RuedaFortuna.fbx, Tirolesa.fbx, ZonaCalma.fbx, Feria.fbx, Paisaje.fbx, Mobiliario.fbx, Cielo.fbx, Fondo.fbx y Fuente~/generar_modelos.py (Blender)
│  └─ Texturas/                       Pasto, Follaje, Corteza, Piedra, Madera, AceroBlanco, AceroAmarillo, Hormigon, RocaEstratos, Lona (PNG repetibles)
├─ Resources/Avatar/                  Personaje.fbx (personaje del equipo, unos 18.000 triángulos), AvatarBase.mat y Fuente~/exportar_personaje.py
├─ Resources/Ambiente/                Bucles WAV: Edificio, RuedaFortuna, Acantilado, ZonaCalma
│  └─ Fuente~/generar_ambiente.py     Sintetiza los cuatro WAV
├─ Resources/Efectos/                 PoleaRodando, Tablas1 a Tablas3, RuedaMotor, RuedaCrujido, Felicitaciones (WAV)
│  └─ Fuente~/generar_efectos.py      Sintetiza los efectos
├─ Pruebas/                           PruebaSesionVisor.cs, PruebaPantallaSesion.cs, PruebaInterpolador.cs, PruebaFelicitacion.cs, PruebaAvatar.cs (PlayMode)
├─ Editor/
│  ├─ ConfiguradorRecorrido.cs        (ya existía) arma PortadorPaciente en una escena
│  └─ ConstructorVRET.cs              (nuevo) menú VRET para crear las escenas
└─ Scenes/SampleScene.unity           (ya existía, sin cambios) escena de pruebas original
```

### Assembly Definitions

Cada carpeta de scripts compila como un ensamblado separado:

```
VRET.Comun   ← no depende de nadie del proyecto (solo Splines y Mathematics)
   ▲   ▲
   │   └── VRET.Consola  (además: Input System, XR Management)
   └────── VRET.Visor    (además: Splines, Mathematics, Input System, UGUI, Oculus.VR)
```

La consola **no puede** usar código del visor ni al revés; solo comparten lo de Común. Así el
límite entre los dos programas queda garantizado por el compilador. Todo el código nuevo está en
el *namespace* `VRET`.

---

## 3. Cómo funciona una sesión, paso a paso

1. **Arranca el visor.** `SesionVisor` carga la **Zona de calma** (a nivel del suelo) con un
   fundido desde negro. `ServidorVisor` abre el puerto TCP 47800 y empieza a enviar una baliza UDP
   cada segundo.
2. **Arranca la consola.** `ConsolaOperador` apaga XR si estaba encendido (la consola nunca debe
   tomar el visor), arma la interfaz y `ClienteConsola` escucha balizas. Estado: *Buscando visor…*
3. **Descubrimiento.** Al recibir la baliza, la consola conoce la IP del visor y se conecta por
   TCP automáticamente. Estado: *Visor conectado · N ms*. Si la red bloquea la difusión, el operador
   puede escribir la IP en *Opciones de conexión*.
4. **Telemetría.** El visor envía 20 veces por segundo un `EstadoVisor`. Con cada uno la consola:
   - carga el mismo entorno si cambió,
   - aplica altura, barandas y transparencia con `ParametrosEntorno`,
   - guarda la muestra en el `InterpoladorEstado`, que en cada `LateUpdate` dibuja el estado con un
     retraso fijo de 0,1 s, interpolando entre las dos muestras que lo rodean. Con ese estado
     interpolado:
     - ubica el vehículo (cabina, polea) en la misma distancia de la ruta,
     - aplica la altura,
     - mueve la `CamaraReplica` a la pose de la cabeza del paciente.
     La cabeza, la altura y el vehículo avanzan juntos y sin saltos, aunque los mensajes lleguen en ráfagas.
5. **El operador inicia la sesión** desde *Pacientes* (o una *Sesión de prueba*). Desde ahí todo
   queda en el registro con su tiempo.
6. **Elige un peldaño.** La consola envía `cargarEntorno` + `altura` + `barandas` + `transparencia`.
   El visor funde a negro, cambia de entorno, aplica los valores mientras está en negro, deja al
   paciente al inicio de la ruta y vuelve a mostrar la imagen.
7. **Ajuste fino y recorrido.** El operador sube o baja la altura (el visor la cambia de forma
   gradual), quita barandas, vuelve el piso transparente, mueve al paciente a un punto de la ruta,
   pausa, regresa, cambia la velocidad.
8. **SUDS.** Cada vez que el paciente reporta su malestar, el operador toca la ficha con el valor y *Registrar*.
   Bajo las fichas ve la descripción (ancla) del valor, que ayuda a unificar criterios entre psicólogos.
   **Felicitación.** El operador puede pulsar *Felicitar al paciente* (pestaña Movimiento). El visor muestra
   una tarjeta "¡Felicitaciones!" con un sonido. También se dispara sola, una vez por entorno, al llegar a la última parada.
9. **Emergencia** (botón rojo o barra espaciadora). El visor detiene al paciente de inmediato y lo
   lleva a la Zona de calma con un fundido corto. Para continuar se elige otro peldaño.
10. **Finalizar sesión.** Se guarda el CSV, se actualizan los datos del paciente (sesiones,
    peldaño máximo, fecha) y se muestra la pantalla *Registro*. Las observaciones cualitativas se
    escriben durante la sesión, en la tarjeta *Observaciones*.
11. **Si se cae la red**, la consola lo detecta (4 s sin telemetría), avisa, lo anota en el registro
    y se reconecta sola cuando el visor vuelve a aparecer. Si es el visor el que deja de oír a la
    consola (1 s sin recibir nada), deja de enviar telemetría y frena al paciente en 0,8 s como máximo.
    Conserva entorno, parámetros y destino: al volver la consola, el operador ve *Pausado* y puede reanudar.

---

## 4. Protocolo de red

Definido completo en `Scripts/Comun/Protocolo.cs`.

| Canal | Puerto | Dirección | Contenido |
|---|---|---|---|
| UDP (difusión) | 47801 | Visor → red local | Texto `VRET-VISOR|<nombre>|47800`, cada 1 s |
| TCP | 47800 | Consola ↔ Visor | Un objeto JSON por línea (terminado en `\n`) |

Cada mensaje TCP tiene un campo `tipo` que indica qué clase es:

| `tipo` | Clase | Sentido | Frecuencia |
|---|---|---|---|
| `comando` | `Comando` | Consola → Visor | Cuando el operador actúa (y un ping cada 0,25 s) |
| `estado` | `EstadoVisor` | Visor → Consola | 20 por segundo |
| `eco` | `Eco` | Visor → Consola | Respuesta inmediata a cada ping |

### Comandos (`Comando.accion`)

| Acción | Campo usado | Qué hace en el visor |
|---|---|---|
| `cargarEntorno` | `texto` = escena | Fundido, cambia de entorno, paciente al inicio de la ruta. Quita la emergencia. Se ignora si el nombre no está en `CatalogoEntornos` |
| `altura` | `valor` (m) | Cambia la altura efectiva de forma gradual. En la rueda de la fortuna lleva la cabina a esa altura por la ruta |
| `barandas` | `activo` | Muestra u oculta los elementos de contención |
| `transparencia` | `valor` (0–1) | Opacidad del piso: 0 opaco, 1 casi invisible |
| `avanzar` | — | Recorre la ruta hasta el final (o en bucle si es cerrada) |
| `pausar` / `reanudar` | — | Frena suave / retoma el mismo destino |
| `irAParada` | `indice` | Viaja con frenado suave hasta esa parada |
| `regresar` | — | Vuelve al inicio de la ruta |
| `velocidad` | `valor` (m/s) | Velocidad de crucero |
| `calibrar` | — | Recentra al paciente sobre la ruta |
| `emergencia` | — | Detención inmediata y zona de calma |
| `felicitar` | — | Muestra la felicitación al paciente con sonido (refuerzo positivo) |
| `ping` | `marca` | Responde un `Eco` con la misma marca (para medir latencia) |

### Telemetría (`EstadoVisor`)

| Campo | Significado |
|---|---|
| `nombreVisor` | Nombre configurado en `ServidorVisor` |
| `entorno` | Escena de entorno cargada (`""` si ninguna) |
| `cargando` | `true` durante un cambio de entorno |
| `emergencia` | `true` mientras dura la pausa de emergencia |
| `cabezaPosicion`, `cabezaRotacion` | Pose del ojo central en coordenadas del mundo |
| `altura`, `barandas`, `transparencia` | Valores **realmente aplicados** en el visor |
| `movimiento` | `detenido`, `avanzando` o `pausado` |
| `distancia`, `longitud` | Metros recorridos y largo total de la ruta |
| `velocidadCrucero` | Velocidad configurada |
| `ultimaParada`, `paradaDestino` | Índices (−1 si no hay) |
| `hz` | Fotogramas por segundo reales del visor |
| `tiempo` | Reloj del visor al enviar el estado (`Time.realtimeSinceStartup`). La consola lo usa para interpolar |
| `felicitaciones` | Contador de felicitaciones mostradas desde que arrancó el visor |
| `felicitacionAutomatica` | `true` si la última felicitación fue automática (llegada a la última parada) |
| `manoIzquierdaPosicion`, `manoIzquierdaRotacion`, `manoIzquierdaVisible` y los tres equivalentes de la mano derecha | Pose de cada mano y si se ve. Con un visor anterior (sin estos campos) los brazos del avatar cuelgan |
| `sueloAltura` | Altura del piso del paciente, para dibujar los pies |

**Latencia:** la consola envía un ping cada 0,25 s con la hora de su reloj; el visor la devuelve
en un `Eco` y la consola calcula el tiempo de ida y vuelta, suavizado. Es el número que aparece en
*Visor conectado · N ms*. El ping es también la señal de presencia de la consola: si el visor pasa
1 s sin recibir nada, la da por perdida (ver `SesionVisor`).

---

## 5. Scripts de Común (`Assets/Scripts/Comun`)

### `Protocolo.cs`
Constantes de red (puertos, prefijo de la baliza, 20 estados por segundo, `SegundosEntrePings` y
`SegundosSinSenal`) y las clases de mensaje
`Comando`, `EstadoVisor` (con `tiempo`, `felicitaciones`, `felicitacionAutomatica`, las manos y la altura del piso) y `Eco`, más las
listas de acciones (`Accion`, que incluye `Felicitar`) y estados de movimiento (`EstadoMovimiento`). Se serializan con `JsonUtility`. `Protocolo.TipoDe(json)` lee solo el campo
`tipo` para saber cómo interpretar el resto.

### `ConexionTcp.cs`
Envuelve una conexión TCP ya abierta y la usan **los dos lados**. Un hilo de fondo lee el socket
línea por línea y deja cada línea en una cola segura (`ConcurrentQueue`). El hilo principal de
Unity las saca con `Recibir()` en su `Update`. Así ningún método de Unity se llama desde otro hilo.
`Enviar()` escribe una línea (con candado para que dos envíos no se mezclen). Usa `NoDelay` para
no agrupar paquetes y bajar la latencia.

### `ParametrosEntorno.cs` — el componente central
Va en la raíz `Entorno` de cada escena de entorno. Aplica los tres parámetros de exposición:

| Parámetro | Cómo se aplica |
|---|---|
| **Altura efectiva** | Pone la posición local Y del objeto **Elevable** (el piso del paciente, el balcón, la ruta) en la altura pedida, y estira los **Soportes** (torre, columnas: objetos de 1 m con pivote en la base) hasta esa altura. Respeta el rango mínimo–máximo de cada entorno. La rueda de la fortuna y el acantilado no usan Soportes. |
| **Barandas** | Activa o desactiva los objetos de la lista **Barandas**. |
| **Transparencia** | Cambia el alfa del color base de las **Superficies** con un `MaterialPropertyBlock` (sin crear materiales nuevos). Con 100 % queda una opacidad mínima (15 %) para que el piso no desaparezca del todo. |

No sabe nada de red ni de cámaras: solo recibe valores y los aplica al instante. El visor decide
*cuándo* y *qué tan rápido* aplicarlos; la consola aplica los que el visor confirma. Por eso el
mismo componente da el mismo resultado en los dos lados.

Propiedades útiles: `PermiteAltura` (verdadero cuando `alturaMaxima > alturaMinima`), `PermiteBarandas`,
`PermiteTransparencia` (la interfaz desactiva el control si el entorno no lo tiene), `AlturaMinima`,
`AlturaMaxima`.

### `RutaEntorno.cs`
Datos del recorrido de cada entorno:
- `Trayectoria`: la `SplineContainer` por la que se mueve el paciente.
- `Paradas`: lista de nombre + metros desde el inicio (p. ej. *Puerta del balcón*, *Cima*).
- `VelocidadSugerida`: velocidad al cargar el entorno.
- `Vehiculo` (opcional): la cabina o la polea. `UbicarVehiculo(distancia)` lo pone sobre la ruta; solo
  cambia su posición. Lo llaman el visor (con la distancia real) y la consola (con la distancia
  de la telemetría), así el vehículo también se ve igual en los dos lados.
- `rotor` y `colgantes` (rueda de la fortuna): en `UbicarVehiculo` el rotor (aro, radios y las otras
  15 cabinas) sigue a la cabina del paciente y las cabinas cuelgan siempre derechas.
- `alturaPorRecorrido` (rueda de la fortuna): la altura es el punto del giro donde se detiene la cabina.
- `Cerrada` (propiedad nueva): indica si la ruta es cerrada (la rueda). El interpolador de la consola la
  usa para interpolar la distancia por el lado corto de la vuelta.

El paciente nunca gira con la ruta: solo se orienta al cargar el entorno.

### `PoleaTirolesa.cs`
Componente de la polea del acantilado, con efecto igual en el visor y en la réplica de la consola.
- Las ruedas (`PoleaRueda`) giran según el avance por el cable.
- El arnés (`PoleaArnes`) se balancea como un péndulo amortiguado al acelerar o frenar (máximo 8°). La
  cámara del paciente no se balancea, solo el arnés que ve.
- Sonido: la polea suena al rodar (bucle `PoleaRodando`, volumen y tono según la velocidad) y las tablas
  crujen al caminar por la plataforma (`Tablas1` a `Tablas3`, un crujido cada 0,6 m). El viento es el
  bucle ambiental que ya existía.
- La réplica de la consola no tiene oyente de audio, por eso allí no suena.
- Los efectos son sintéticos (`Assets/Resources/Efectos`) y no se han escuchado para validarlos.

### `SonidoRueda.cs`
Sonido de la rueda de la fortuna. Va en el rotor y mueve dos bucles: `RuedaMotor` (volumen máximo 0,45,
tono de 0,85 a 1,1) y `RuedaCrujido` (0,5). Suben con la rapidez del aro (plenos a 1,2 m/s) y callan con
la rueda quieta. Solo suena donde hay oyente de audio (el visor), no en la consola. Son sintéticos y no se
han escuchado.

Se rehicieron el 21/11 porque sonaban irreales (antes eran un zumbido de 60 Hz con armónicos y crujidos metálicos).
`RuedaMotor.wav` (bucle de 8 s, RMS −27 dBFS) es la rodadura lejana del motor de la base: ruido grave de 35 a 300 Hz
sin tono, con golpes suaves de las juntas del aro cada 1,6 s aproximadamente (irregulares) y una capa tenue de aire.
`RuedaCrujido.wav` (bucle de 10 s, RMS −29,5 dBFS) es la cabina colgando y meciéndose: tres crujidos lentos de fricción
(ruido filtrado cuyo tono se desliza, sin senoides), dos chasquidos tenues y un fondo de viento.

### `AvatarPaciente.cs`
Cuerpo del paciente en primera persona. Carga el personaje del equipo (`Resources/Avatar/Personaje.fbx`: ropa y manos de `PersonajeRig2.blend`, con su esqueleto de Mixamo; simplificado de unos 460.000 a unos 18.000 triángulos con `Resources/Avatar/Fuente~/exportar_personaje.py`).
Mueve los huesos del esqueleto (no usa animaciones): mide al cargar el largo de cada hueso, la altura de los ojos y
la del tobillo, oculta la cabeza escalando su hueso y tiñe el material `AvatarBase` con el color de cada parte del FBX.
Si el mando queda fuera del alcance del brazo, alarga el brazo hasta un 35 % y la mano conserva su tamaño. Corre en el visor y
en la réplica de la consola.

- **Brazos**: cinemática inversa de dos huesos. Las manos siguen a `LeftHandAnchor` y `RightHandAnchor` del
  Camera Rig cuando el mando está rastreado (`OVRInput.GetControllerPositionTracked`). Si no, los brazos cuelgan
  y se balancean al caminar. En la consola, las manos vienen del `EstadoVisor`.
- **Torso**: cuelga del cuello, 15 cm detrás y 11 cm debajo de los ojos (más atrás que en una persona real, para
  que al mirar hacia abajo el pecho no tape la vista). El cuerpo gira con la cabeza cuando esta se aparta más de 35°.
- **Piernas**: los pies se apoyan en el piso y dan un paso (0,3 s, arco de 7 cm) cuando el cuerpo se aleja más
  de 17 cm. En el edificio, donde el paciente camina, da pasos al recorrer la ruta. En la rueda y la tirolesa los
  pies se apoyan en el vehículo y no caminan cuando este se mueve. Colgado del cable de la tirolesa, las piernas
  cuelgan y se mecen.
- **Tamaño**: según la mayor altura de ojos vista (el modelo mide 1,70 m con ojos a 1,58 m), entre 0,8 y 1,2 veces.
- No proyecta sombras, para no gastar en el visor.
- **Arnés**: el arnés de la tirolesa sigue al cuerpo: el cinturón queda en la cintura del avatar y mira hacia donde mira el cuerpo; las cintas van del gancho de la polea hasta ahí y se estiran o acortan un poco (`PoleaTirolesa.SeguirCuerpo`). Sin avatar, el arnés se balancea solo como antes. Lo llaman `SesionVisor` y `ConsolaOperador` después de colocar el avatar.
- El largo de brazos y piernas se ajusta solo por la altura: con otras proporciones, la mano puede verse separada del mando.

### `CatalogoEntornos.cs`
Nombres de las escenas de entorno (`Edificio`, `RuedaFortuna`, `Acantilado`, `ZonaCalma`), su
carpeta y su nombre visible en la interfaz ("Rueda de la fortuna", "Zona de calma"…).

### `CargadorEntornos.cs`
Carga la escena de entorno pedida en modo aditivo y descarga la anterior; solo hay una a la vez.
Si llegan varios pedidos mientras carga, atiende solo el último. Al terminar:
- la deja como **escena activa** (así el cielo y la luz ambiental son los del entorno),
- busca su `ParametrosEntorno` y su `RutaEntorno`,
- dispara el evento `alCambiarEntorno`.

En el editor, si un entorno no está en la lista de escenas del build, igual lo carga desde su ruta
(`EditorSceneManager.LoadSceneAsyncInPlayMode`), para poder probar sin configurar perfiles.

---

## 6. Scripts del Visor (`Assets/Scripts/Visor`)

### `ServidorVisor.cs`
- Abre un `TcpListener` en el puerto 47800. Un hilo de fondo acepta conexiones; si llega una
  consola nueva, reemplaza a la anterior.
- Cada segundo envía la baliza UDP a: la difusión general (255.255.255.255), la difusión de cada
  red local (p. ej. 192.168.1.255, calculada con la máscara de red) y el propio equipo (127.0.0.1,
  para probar todo en un PC). Recalcula las redes cada 15 balizas por si cambia el Wi-Fi.
- Responde los ping al instante y entrega el resto de los comandos por el evento `alRecibirComando`.
- `ConsolaConectada` se calcula dentro de `Update`, después de leer los mensajes recibidos, para que
  un fotograma lento del visor no cuente como silencio de la consola.
- `Enviar(objeto)` manda un mensaje a la consola si hay una conectada.

### `SesionVisor.cs`
El "cerebro" del visor. Necesita en el mismo objeto `ServidorVisor` y `CargadorEntornos`.

- **Al iniciar:** carga la Zona de calma.
- **Comandos de parámetros:** guarda el valor *pedido* (`alturaPedida`, `barandasPedidas`,
  `transparenciaPedida`). En cada `Update` los aplica al entorno actual. La altura se acerca al
  valor pedido a **1,5 m/s como máximo**, sin saltos. Si el pedido llega durante un cambio de
  entorno, se aplica de golpe mientras la vista está en negro. En la rueda de la fortuna, la altura
  lleva la cabina por la ruta con arranque y frenado suaves, y la telemetría informa la altura real
  de la cabina en cada momento.
- **Cambio de entorno:** corrutina `Transicion`: fundido a negro (0,5 s) → carga → aplica los
  valores pedidos → paciente al inicio de la nueva ruta → fundido desde negro. Durante la
  transición ignora órdenes de movimiento (la ruta todavía sería la del entorno anterior). Si se
  pide otro peldaño del mismo entorno, igual reinicia la ruta.
- **Consola perdida:** si pasa `Protocolo.SegundosSinSenal` (1 s) sin recibir nada de la consola,
  deja de enviar telemetría y frena al paciente en 0,8 s como máximo (queda detenido antes de 2 s
  desde la pérdida). Conserva entorno, parámetros y destino.
- **Entorno desconocido:** ignora un `cargarEntorno` con un nombre que no esté en `CatalogoEntornos`.
- **Emergencia:** `DetenerEmergencia()` en el recorrido (sin rampa de frenado), marca
  `emergencia = true` y lleva a la Zona de calma con un fundido corto (0,2 s).
- **Telemetría:** 20 veces por segundo llena un `EstadoVisor` (pose del `CenterEyeAnchor`,
  parámetros aplicados, estado del recorrido, Hz suavizados, reloj `tiempo` y datos de felicitación)
  y lo envía.
- **Felicitación:** atiende el comando `felicitar` y, una vez por entorno cargado, la dispara sola cuando
  el paciente llega a la última parada del recorrido (no en la zona de calma, ni durante una transición
  o una pausa de emergencia). Incrementa `felicitaciones` y fija `felicitacionAutomatica`.
- **Vehículo:** cada fotograma llama `RutaEntorno.UbicarVehiculo` con la distancia del recorrido.
- **Sonido ambiental:** crea un `AudioSource` sin espacializar. Al cambiar de entorno carga con
  `Resources.Load` el bucle de `Assets/Resources/Ambiente` que se llama igual que la escena. El
  volumen (`volumenAmbiente`, 0,6 por defecto) baja a cero durante las transiciones y vuelve después.
  Solo suena en el visor; la consola no reproduce sonido. Para cambiar un sonido basta reemplazar el
  WAV con el mismo nombre.

Valores ajustables en el Inspector: entorno inicial, velocidad de cambio de altura, duración de los
fundidos, volumen ambiental.

### `VeloVisor.cs`
El velo negro para los fundidos. Se crea en tiempo de ejecución como hijo de la cámara del
paciente: un Canvas en espacio de mundo a 15 cm de los ojos con una imagen negra. (Los Canvas en
espacio de pantalla no se ven en el visor.) `Fundir(opacidad, duración)` es una corrutina; con
opacidad 0 el Canvas se apaga para no gastar GPU.

### `FelicitacionVisor.cs`
Refuerzo positivo visual y sonoro. Se crea en tiempo de ejecución, como `VeloVisor`: un Canvas en
espacio de mundo, hijo de la cámara del paciente, a 1,2 m al frente. Muestra "¡Felicitaciones!" y
debajo "Lo lograste", sobre una tarjeta redondeada con degradado verde azulado y borde dorado. Lleva
tres estrellas doradas que aparecen una tras otra, un halo dorado suave y 60 piezas de confeti que estallan
detrás de la tarjeta y caen despacio. Entra con un pequeño rebote (0,45 s), se ve 2,4 s y se desvanece en
0,6 s; sin destellos ni movimientos bruscos. Mide unos 80 cm a 1,2 m delante del paciente. Las imágenes se
dibujan por código. El sonido es `Resources/Efectos/Felicitaciones.wav`: arpegio do-mi-sol-do con timbre de
campanas, un acorde suave de fondo y un destello agudo (2,0 s, volumen 0,8). La prueba `PruebaFelicitacion`
la muestra delante de la cámara y se apaga sola (con `VRET_CAPTURAS` guarda capturas).

### `Recorrido/RecorridoPaciente.cs` (ya existía)
Mueve al paciente (el `PortadorPaciente` con el Camera Rig) por la spline, con aceleración y frenado
suaves, paradas y calibración. Ver la sección 12 para lo que se cambió. No tiene campos serializados
de trayectoria ni de paradas ni eventos `UnityEvent`: los recibe de `RutaEntorno` al cargar el entorno,
a través de `SesionVisor`. Métodos públicos: `CambiarTrayectoria(trayectoria, paradas)`, `Avanzar`,
`IrAParada`, `IrADistancia`, `RegresarAlInicio`, `Pausar`, `FrenarEn(segundos)`, `Reanudar`,
`DetenerEmergencia`, `FijarVelocidadCrucero` y `Calibrar`. En una ruta cerrada, `RegresarAlInicio`
vuelve por el lado más corto.

---

## 7. Scripts de la Consola (`Assets/Scripts/Consola`)

### `ClienteConsola.cs`
- Escucha balizas en UDP 47801 (hilo de fondo) y guarda los visores vistos en los últimos 5 s.
- Si está en modo automático, se conecta al visor más reciente; si no hay balizas, reintenta la
  última IP conocida. Reintenta cada 2 s. El intento de conexión espera como máximo 3 s y corre en
  otro hilo para no congelar la interfaz.
- Conectado: envía un ping cada 0,25 s desde un temporizador en un hilo aparte, para que un
  congelamiento breve de la ventana no haga creer al visor que perdió la consola. Recibe `EstadoVisor` y `Eco`, calcula la latencia.
- Si pasan 4 s sin telemetría, da la conexión por perdida.
- Estados (`Fase`): `Buscando`, `Conectando`, `Conectado`. Eventos: `alConectar`, `alDesconectar`,
  `alRecibirEstado`.
- `Conectar(ip)` (manual) y `Desconectar()` (deja de reconectar solo).

### `CamaraReplica.cs`
Cámara que dibuja la vista del paciente en una `RenderTexture` de 1280×720. `FijarPose()` recibe la
pose que entrega el `InterpoladorEstado` y coloca la cámara ahí, sin suavizar por su cuenta (el campo
de suavizado se quitó). Se apaga cuando no hay visor o no hay entorno cargado.

### `InterpoladorEstado.cs`
Elimina los saltos de la vista réplica. El visor envía su reloj en cada estado (`EstadoVisor.tiempo`).
El interpolador guarda las muestras y, en `LateUpdate` de `ConsolaOperador`, entrega el estado con un
retraso fijo de 0,1 s (dos períodos de telemetría), interpolando entre las dos muestras que lo rodean:
posición y rotación de la cabeza, altura y distancia sobre la ruta. En una ruta cerrada (la rueda) la
distancia se interpola por el lado corto de la vuelta (`RutaEntorno.Cerrada`). Antes, la cámara se
suavizaba sola mientras el entorno saltaba cada 50 ms, y por eso los objetos parecían moverse de forma
errática. Si el visor se reinicia, cambia el entorno o se pierde la conexión, el interpolador se vacía.

### `ConsolaOperador.cs`
Punto de entrada de la escena `Consola_Inicio`. Requiere `UIDocument`, `ClienteConsola` y
`CargadorEntornos` en el mismo objeto.

- `Awake`: apaga XR si estaba activo, crea el almacén de pacientes y se suscribe a los eventos del
  cliente.
- `Start`: arma la interfaz (barra lateral con Sesión, Pacientes, Registro y Cerrar aplicación + tres pantallas + pila de alertas) y aplica `Consola.uss`.
- **Telemetría** (`AlRecibirEstado`): carga el entorno del visor, guarda la muestra en el
  `InterpoladorEstado` y anota en el registro cuando el paciente llega a una parada, termina la
  emergencia o el visor muestra una felicitación (tipo `Refuerzo`). En `LateUpdate` toma el estado
  interpolado, aplica los parámetros con `ParametrosEntorno.Aplicar`, ubica el vehículo y mueve la
  cámara réplica.
- **Acciones** que usan las pantallas: `Ordenar` (envía y opcionalmente anota), `IrAPeldano`,
  `Emergencia`, `Felicitar`, `RegistrarSuds`, `IniciarSesion`, `FinalizarSesion`, `Avisar`, `MostrarVista`.
- **Atajo:** barra espaciadora = emergencia, salvo si hay un campo de texto con el foco.
- **Cerrar aplicación:** cuarta opción del menú. Cierra la consola; si hay una sesión en curso se
  finaliza y se guarda antes (`OnApplicationQuit`). En el editor detiene el modo Play.
- Refresca la interfaz 15 veces por segundo.

### `Datos/Pacientes.cs`
`Paciente` (código, edad, sesiones, peldaño máximo, fecha de la última sesión) y `AlmacenPacientes`,
que los guarda en `pacientes.json`. **No se guardan nombres**: el paciente se identifica con un
código como `M-014`.

### `Datos/JerarquiaExposicion.cs`
Los 7 peldaños por defecto. Cada `Peldano` es un entorno con valores concretos:

| # | Entorno | Título | Altura | Barandas | Piso |
|---|---|---|---|---|---|
| 1 | Edificio | Piso 2 · 6 m | 6 m | Sí | Opaco |
| 2 | Edificio | Piso 4 · 12 m | 12 m | Sí | Opaco |
| 3 | Edificio | Piso 4 · 12 m | 12 m | No | Opaco |
| 4 | Edificio | Piso 8 · 24 m | 24 m | No | Vidrio (80 %) |
| 5 | Rueda de la fortuna | Rueda de la fortuna · 15 m | 15 m | Sí | Opaco |
| 6 | Rueda de la fortuna | Rueda de la fortuna · 30 m | 30 m | No | Opaco |

En la rueda de la fortuna, los 15 m y 30 m son la altura a la que sube y se detiene la cabina.
| 7 | Acantilado | Acantilado · 40 m | 40 m | No | Opaco |

Son un punto de partida para calibrar con los profesionales; se cambian en este archivo.

### `Datos/EscalaSuds.cs`
Once anclas descriptivas para unificar el criterio entre psicólogos. Son una propuesta del equipo, no se
validaron con la asesora clínica. Ningún tramo de la escala va marcado (las marcas de 40 a 60 se quitaron el 21/11/2026).

| SUDS | Ancla |
|---|---|
| 0 | Calma total, sin ansiedad |
| 10 | Alerta mínima, apenas perceptible |
| 20 | Ansiedad leve, no interfiere |
| 30 | Ansiedad leve a moderada, se nota pero se tolera |
| 40 | Ansiedad moderada, incomodidad clara |
| 50 | Ansiedad moderada, malestar evidente pero manejable |
| 60 | Ansiedad moderada a alta, cuesta concentrarse |
| 70 | Ansiedad alta, deseo de escapar |
| 80 | Ansiedad muy alta, dificultad para pensar con claridad |
| 90 | Ansiedad extrema, cerca del límite |
| 100 | La peor ansiedad imaginable |

### `Datos/RegistroSesion.cs`
Registro temporal de la sesión. Cada evento tiene: segundos desde el inicio, tipo (`Sesión`,
`Entorno`, `Ajuste`, `Recorrido`, `SUDS`, `Emergencia`, `Conexión`, `Refuerzo`, `Observación`), detalle
y SUDS (si aplica). El detalle del evento SUDS incluye el ancla y la altura real del paciente
(`ConsolaOperador.AlturaPaciente`, que en la tirolesa baja con el cable). Las observaciones del
terapeuta son eventos de tipo `Observación` con su tiempo, como los demás. `GuardarCsv()` reemplaza
los punto y coma y saltos de línea del detalle para que cada evento ocupe una sola fila.
Calcula SUDS inicial, máximo y último, y el peldaño máximo. `GuardarCsv()` escribe un CSV separado
por `;` (abre bien en Excel en español) con codificación UTF-8:

```
paciente;fecha;tiempo_s;tiempo;tipo;detalle;suds
M-014;2026-10-09;16.0;00:16;SUDS;SUDS 50 · Ansiedad moderada, malestar evidente pero manejable (Edificio, 12 m, peldaño 2);50
M-014;2026-10-09;41.5;00:41;Observación;Mira hacia abajo y respira hondo antes de avanzar;
```

### Dónde quedan los datos

`%USERPROFILE%\AppData\LocalLow\<Company Name>\<Product Name>\Datos\`
- `pacientes.json`
- `Sesiones\<código>_<aaaa-MM-dd_HH-mm-ss>.csv`

El código se limpia de caracteres no válidos para nombre de archivo y de `;`. Al cerrar la consola
con una sesión en curso, la sesión se finaliza y se guarda sola. Si `pacientes.json` no se puede
leer, se deja una copia `pacientes.json.ilegible` antes de que un guardado lo sobrescriba. Si ni
siquiera se puede copiar (está abierto en otro programa), la consola no lo sobrescribe: antes de
guardar lo vuelve a leer y le suma los pacientes creados mientras tanto.

Al crear un paciente, el código solo admite letras, números, guion y guion bajo (máximo 20
caracteres), para que el CSV se llame igual que el paciente. Si el CSV no se puede escribir (carpeta
sin permiso, archivo abierto en otro programa), la consola muestra una alerta de error; la sesión
sigue en memoria y se puede volver a guardar desde Registro.

El botón *Abrir carpeta* de la pantalla Registro abre esa carpeta.

---

## 8. Interfaz de la consola

Hecha con **UI Toolkit** (el sistema recomendado en Unity 6). Los elementos se crean en C# y su
aspecto sale de `Interfaz/Consola.uss`, una hoja de estilos tipo CSS con los colores y medidas del
sistema de diseño de Figma (*VRET · Consola del operador v2 (Parcial 2)* → página *Sistema de diseño*).

### Archivos

| Archivo | Para qué |
|---|---|
| `Ui.cs` | Fábrica de elementos y los controles propios (ver tabla siguiente) |
| `PantallaSesion.cs` | Pantalla principal de la sesión |
| `PantallaPacientes.cs` | Lista de pacientes y formulario de alta |
| `PantallaRegistro.cs` | Resumen y lista de eventos de la sesión, exportar CSV |
| `Consola.uss` | Estilos (colores en variables al inicio del archivo) |
| `TemaConsola.tss` | Tema base de Unity (necesario para campos de texto y barras de desplazamiento) |
| `PanelConsola.asset` | PanelSettings: escala la interfaz con la ventana (referencia 1440×900) |

### Componentes de Figma → código

| Componente en Figma | En el código | Clase USS |
|---|---|---|
| Botón · 4 estilos × 4 estados | `Ui.Boton(texto, EstiloBoton, acción)` | `.boton--primario/secundario/peligro/fantasma` |
| Botón de emergencia · 3 estados | Botón en el encabezado de Sesión | `.emergencia` |
| Interruptor | `Interruptor` | `.interruptor`, `.interruptor--activo` |
| Ficha SUDS | Botones 0–100 en Sesión (40, 50 y 60 marcadas) | `.ficha-suds`, `--seleccionada` |
| Estado del visor | `EstadoVisorUI` (verde / ámbar / rojo) | `.estado-visor--conectado/desconectado` |
| Ítem de navegación | Barra lateral | `.item-nav`, `--activo` |
| Fila de paciente | `PantallaPacientes` | `.fila-paciente` |
| Peldaño · Completado / Actual / Pendiente / Hover | Lista de la jerarquía | `.peldano--hecho/--actual`, `.peldano__ir` |
| Ajuste fino | `Deslizante` | `.ajuste` |
| Alerta · Info / Éxito / Advertencia / Error | `Alerta`, `PilaAlertas` | `.alerta--info/exito/advertencia/error` |
| Punto del recorrido · Visitado / Actual / Siguiente | Filas numeradas en la pestaña Movimiento | `.punto--visitado/actual/siguiente` |
| Vista espejo del visor | Imagen con la RenderTexture + pastillas | `.vista`, `.vista__sin-senal` |

### Pantallas

**Sesión** (la que se usa durante la terapia)
- Encabezado: código del paciente, cronómetro, estado del visor, *Finalizar sesión* y el botón rojo
  *Pausa de emergencia* (ESPACIO). Si no hay sesión, un aviso con *Elegir paciente* / *Sesión de prueba*.
- Izquierda arriba: **Vista del paciente · en vivo**, con el lugar, la altura y los Hz del visor.
  Sin visor muestra *Sin señal del visor*; al cambiar de entorno, *Cambiando de entorno…*.
- Derecha: una columna `.lateral` de 360 px con tres tarjetas plegables, **Recorrido · <entorno>**
  arriba, **Malestar (SUDS)** en medio y **Observaciones** abajo. Es un acordeón: solo una está
  abierta. Abrir una con un clic en su cabecera cierra las otras (evento `Colapsable.alAbrir`,
  conectado en `PantallaSesion`). Todas pueden quedar cerradas para ver solo al paciente. Al empezar está abierta Recorrido. La
  tarjeta abierta mide lo que su contenido; si no cabe en la ventana se encoge y su cuerpo se
  desplaza (`ScrollView`).
- **Recorrido** tiene tres pestañas y muestra una sección a la vez:
  - *Peldaños*: la jerarquía de exposición (7 filas; clic para ir). Es la que se ve al abrir.
  - *Movimiento*: distancia y barra de progreso, puntos de parada, Avanzar / Pausar / Regresar,
    velocidad y *Recalibrar* como botón de texto arriba a la derecha. Incluye *Felicitar al paciente*
    (habilitado solo con el visor conectado). Muestra una nota si no hay visor o si el entorno no
    tiene recorrido.
  - *Ajuste fino*: altura, barandas, transparencia del piso.
  Los controles se desactivan si el entorno no los tiene.
- **Malestar (SUDS)**: las 11 fichas van en dos filas, de seis y cinco. El botón dice el valor que
  va a registrar (*Registrar 50*) y está deshabilitado hasta elegir una ficha. Tras registrar con
  una sesión en curso, la tarjeta Malestar se cierra y se abre Recorrido.
  Debajo de las fichas se muestra el ancla del valor
  elegido o del valor que tiene el puntero encima; sin valor elegido dice "Elija el valor que mejor
  describe lo que reporta el paciente."
- **Observaciones**: campo de texto de varias líneas y botón *Anotar*. Cada nota se guarda como
  evento `Observación` con el tiempo de la sesión y se lista debajo, la más reciente arriba. Sin
  sesión en curso el campo y el botón están inactivos.

**Pacientes**: tabla con código, edad, sesiones, peldaño máximo, última sesión e *Iniciar sesión →*.
*Nuevo paciente* pide código y edad (5 a 99) y no deja repetir códigos.

**Registro**: duración, SUDS inicial / máximo / último, peldaño máximo y la lista de eventos (lo más
reciente arriba; las emergencias resaltadas en rojo). Las observaciones aparecen en esa lista con su
tiempo. Las felicitaciones se anotan con el tipo
`Refuerzo`: "Felicitación al paciente" o "Felicitación automática al llegar a <parada>".

### Detalles de comportamiento
- **Valores pendientes:** mientras el operador arrastra un control, o el visor todavía no confirma
  el valor pedido (la altura cambia de a poco), el control muestra lo que pidió el operador, no lo
  que llega por telemetría. Así no "salta hacia atrás". Pasados 15 s sin confirmación, vuelve a
  mostrar el valor del visor.
- **Registro sin ruido:** los deslizantes envían órdenes mientras se arrastran, pero se anota en el
  registro una sola vez, al soltar.
- **Los botones no toman el foco del teclado**, para que la barra espaciadora siempre active la
  emergencia y nunca "presione" el último botón usado.
- **Puntos del recorrido:** cada punto lleva su número en un círculo, como los peldaños. El estado
  es "Paciente aquí" si está a menos de 35 cm de la parada, "Visitado" si ya la pasó, "En camino…"
  si va hacia ella, "Mover aquí" en las demás (clic para ir). La barra de progreso se oculta si no
  hay ruta.
- **Deslizantes:** muestran el valor y la unidad a la derecha de la etiqueta, sin línea de rango.
- **Colapsable:** su constructor es `Colapsable(titulo, abierto, clases)`, sin subtítulo. Toda la
  cabecera es el botón de plegar y tiene estados hover y pulsado.
- **Adaptación al tamaño:** USS no tiene consultas de medios. `ConsolaOperador` escucha
  `GeometryChangedEvent` en la raíz y pone la clase `consola--estrecha` cuando el ancho lógico baja
  de 1250 px (ventanas cuadradas o verticales; una pantalla 4:3 no llega a activarla). En ese modo
  la columna derecha mide 312 px, se ocultan el subtítulo de la marca y la etiqueta ESPACIO del
  botón de emergencia, y los avisos de la izquierda se estrechan a 320 px.

---

## 9. Escenas de entorno

Las del edificio (sin cambios en esta versión) y el paisaje de fondo de la rueda y la tirolesa son greybox (figuras simples), como
en la fase 1 del plan de trabajo. Cada una tiene un
objeto raíz `Entorno` con `ParametrosEntorno` y `RutaEntorno`, una luz direccional y su cielo.
No tienen cámara ni red.

| Entorno | Altura (mín–máx, inicial) | Elevable / Soportes | Barandas | Superficie | Ruta | Paradas | Vehículo |
|---|---|---|---|---|---|---|---|
| **Edificio** | 0–40 m, 12 m | `Planta` (habitación + balcón) / `Torre` | Barandas del balcón | Piso del balcón | 6 m recta | Interior · Puerta del balcón · Borde del balcón, 0,6 m/s | — |
| **Rueda de la fortuna** | 1–41 m, 1 m (embarque); es el punto del giro donde se detiene la cabina | — / — | Baranda superior de la cabina del paciente | Piso de la cabina del paciente | Circunferencia por el piso de las cabinas (~125,6 m) | Embarque · Cima · Descenso, 1,2 m/s | Cabina del paciente |
| **Acantilado** | 15–80 m, 40 m | `Cumbre` (acantilados, plataformas, cable, ruta) / — | Barandas de las dos plataformas | Piso de las dos plataformas | 68,6 m, 2,96 m bajo el cable | Plataforma · Borde del acantilado · Mitad de la tirolesa · Otro lado, 1,2 m/s | Polea y arnés |
| **Zona de calma** | fija en 0 | — | — | — | 1,5 m | Zona de calma, 0,5 m/s | — |

Detalles:
- **Edificio:** ciudad alrededor (calle con líneas, árboles, autos, edificios, horizonte); la torre
  se estira con la altura y la planta del paciente sube encima. La habitación inicial está amueblada
  (`Mobiliario.fbx`, 2.278 triángulos, dentro de `Planta`: sofá, mesa de centro, alfombra, sillón, librero,
  mueble con televisor, mesa de comedor con dos sillas, lámpara de pie, planta, tres cuadros y lámpara de
  techo). El pasillo del paciente (|x| < 1,1 m) y su inicio quedan libres. La "Luz del techo" es en tiempo
  real, sin sombras, alcance 7 m, porque los muebles suben con la planta y no se pueden hornear. El balcón sobresale de la fachada,
  así que con el piso transparente se ve la calle debajo.
- **Rueda de la fortuna:** modelo de tamaño fijo (eje a 23,5 m, radio 20 m, 16 cabinas) con las piezas
  de `Assets/Modelos/RuedaFortuna.fbx` (Rotor, Soporte, Cabina, CabinaPiso, CabinaBarandas). El
  paciente va dentro de su cabina: la ruta pasa por el piso de las cabinas, 2,5 m bajo el aro. La
  rueda gira: el rotor sigue a la cabina del paciente y las cabinas cuelgan siempre derechas. No hay
  `Elevable` ni `Soportes`. El modelo tiene 96 bombillas en la cara exterior de los dos aros (material
  `Bombilla`, sin iluminación, color cálido) y asientos de madera con respaldo y patas en cada cabina.
  Texturas repetibles: AceroBlanco (estructura), AceroAmarillo (aros), Hormigon (bases y andén) y Madera
  (andén y asientos). El rotor pasa de 6.652 a 8.572 triángulos y cada cabina de 632 a 704.
  Alrededor hay una feria (`Feria.fbx`, todo fijo y horneado, con el sendero libre): carrusel
  (FeriaCarrusel, 2.852 triángulos), sillas voladoras, torre de caída y tazas giratorias (FeriaAtracciones,
  2.854), y 6 a 8 puestos con toldos a rayas, bancas, papeleras, taquilla, cercas y banderines
  (FeriaPuestos, 5.028). Ocho faroles (pieza Farol, 198 triángulos cada uno) flanquean el sendero, cada uno
  con una luz puntual cálida horneada (alcance 8 m, intensidad 2,5): no cuesta nada en el visor. Las nubes
  (`Cielo.fbx`, 3.360 triángulos) son fijas y no se hornean, igual que un plano de pasto de 3 km bajo el
  suelo que evita ver el borde desde la cima. Se quitaron los árboles provisionales que caían encima de un
  juego. El rotor lleva `SonidoRueda`. Triángulos añadidos: unos 15.700 (cálculo del modelo).
- **Acantilado:** piezas de `Assets/Modelos/Tirolesa.fbx` (Roca, PlataformaPiso, PlataformaEstructura,
  PlataformaBarandas, Torre, Cable, Polea). Los acantilados son hijos de `Cumbre` y suben o bajan
  enteros con la altura; lo que sobra queda bajo el suelo del valle. El cable baja 3 m entre los
  pórticos y cuelga 1,5 m en el centro; la plataforma de llegada queda 2,67 m más abajo que la de
  salida. Desde la plataforma el paciente cruza colgado del cable hasta el otro acantilado.
  La polea se separó en tres piezas: `Polea` (cuerpo), `PoleaRueda` (se usa dos veces, con su pivote en
  el eje) y `PoleaArnes` (pivote en el gancho). El arnés tiene cinturón y dos perneras. Lleva el
  componente `PoleaTirolesa` (movimiento y sonido). Texturas: roca con Piedra (6 m por repetición),
  cima del acantilado con Pasto, plataforma y barandas con Madera, pórtico y piezas metálicas con
  AceroBlanco, bases con Hormigon. Las paredes de los acantilados usan la textura RocaEstratos
  (estratos horizontales y grietas) en lugar de Piedra.
  `Paisaje.fbx` reemplaza las esferas que hacían de árboles y montañas: ValleArboles (16.088 triángulos; 60
  a 90 árboles de dos estilos y arbustos fuera de la franja del río), ValleDetalles (4.298; rocas, puente de
  madera, cabaña con porche, mesa de picnic, postes de cerca y flores), Montanas (3.520; anillo de montañas
  facetadas, fijas y sin hornear) y CumbreDetalles (3.200; se coloca en las dos cumbres y gira media vuelta
  en la de llegada: árboles pequeños, arbustos, rocas, banca, letrero, dos faroles con vidrio luminoso sin
  luz real y una caseta del operador; viaja con la cumbre y usa luz en tiempo real). Más las nubes de
  `Cielo.fbx`. Triángulos añadidos: unos 33.700 (valle 23.906, detalles de cumbre 6.400, nubes 3.360).
- **Zona de calma:** usa `Assets/Modelos/ZonaCalma.fbx` (piezas Terreno, Arboles, Rocas, Banco, Lago),
  con todo el paisaje ya colocado en el modelo. Terreno de 220 x 220 m, plano en un radio de 9 m
  alrededor del paciente y con lomas hacia el borde que cierran el horizonte. Tiene 42 árboles de dos
  tipos, 16 rocas, un banco y un lago. Materiales con textura: Pradera, Follaje, Corteza, Piedra y Madera.
- Los objetos que no se mueven (ciudad, parque, paisaje) están marcados como estáticos para el
  *batching*; lo que sube con la altura no, porque se mueve.

Los materiales están en `Escenas/Entornos/Materiales`. Los del piso son URP/Lit **transparentes**,
que es lo que necesita `ParametrosEntorno` para cambiar la opacidad. Los materiales `Colina` y `Sol`
se borraron. `Acero` y `Bombilla` se crearon aparte para no cambiar los que comparte el edificio
(`Baranda`, `Piso de madera`). Materiales nuevos: Lona roja y Lona blanca (textura Lona), Madera oscura
(textura Madera), Roca montana (textura RocaEstratos) y los de color plano de los modelos nuevos (Pintura
azul, verde y rosa, Tela, Tela verde, Alfombra, Nube, Pantalla, Ceramica). `Mat(..., tenir: true)` conserva
el color como tinte sobre una textura clara. Los objetos fijos lejanos (montañas, nubes, pasto lejano) se
marcan con `MarcarEstatico(grupo, horneado: false)`: se agrupan al dibujar pero no tienen mapa de luz.

---

## 10. Herramientas de editor (menú VRET)

`Assets/Editor/ConstructorVRET.cs` agrega al menú **VRET**:

| Opción | Qué hace |
|---|---|
| 1. Crear entornos de prueba (greybox) | Crea los entornos que no existan. **No toca** los que ya existen. La rueda y la tirolesa se arman con las piezas de `Assets/Modelos` (función `Pieza`) y los materiales del proyecto que se llaman igual. |
| 2. Crear escena del visor | Si no existe, copia `Scenes/SampleScene` a `Escenas/Visor_Inicio` y quita la ruta de prueba y la luz. Siempre agrega o completa el objeto `SesionVisor` y activa el permiso de Internet de Android. |
| 3. Crear escena de la consola | Crea `Consola_Inicio` con sus cámaras, el `PanelSettings` y el objeto `Consola`. No toca una que ya exista. |
| 4. Hornear iluminación de los entornos | Hornea los mapas de luz de lo que no se mueve en los cuatro entornos (modo mixto sustractivo, ajustes en `Escenas/Entornos/Iluminacion.lighting`). Lo que sube, gira o viaja con el paciente sigue con luz en tiempo real. Repetirlo después de regenerar un entorno. `HornearIluminacion` acepta una lista de entornos; el menú sigue horneando los cuatro. |
| 6. Amueblar la habitación del edificio | Agrega o reemplaza el mobiliario (`Mobiliario.fbx`) y la "Luz del techo" en la escena Edificio sin regenerarla. También corrige los marcos de la puerta: la cara interior de cada jamba coincidía con el canto de la fachada (x = ±0,60 m) y parpadeaba por z-fighting; ahora los marcos entran 3 cm en el vano (centro en ±0,615 m, ancho de 9 cm; el vano queda de 1,14 m). Si se regenera el edificio desde cero, el constructor también lo amuebla y trae los marcos corregidos. |
| Escenas del build → Visor (Android) / Consola (Windows) | Deja la lista global de escenas con la escena de inicio + los 4 entornos (alternativa a los Build Profiles). |

Las escenas ya están creadas; el menú sirve para regenerarlas si se borran. Para regenerar una
escena de entorno hay que borrar su archivo `.unity` con Unity cerrado, conservando el `.meta`, y
volver a ejecutar el menú; después hay que comprobar que la escena sigue en la lista de escenas del
build (*VRET → Escenas del build*). La opción *Configurar recorrido del paciente*
(`ConfiguradorRecorrido.cs`) ya no crea ruta de prueba ni marcadores: solo arma `PortadorPaciente`,
`AjusteCalibracion` y `Camera Rig`.

### Modelos (Blender)

Las piezas de la rueda, la tirolesa, la zona de calma, la feria, el paisaje, el mobiliario, el cielo, el fondo de la rueda y el avatar se generan con Blender sin interfaz:

```
blender --background --python Assets/Modelos/Fuente~/generar_modelos.py -- Assets/Modelos
```

El mismo script genera los PNG de `Assets/Modelos/Texturas` (los ocho anteriores más RocaEstratos y Lona). Todas las piezas de los FBX llevan
UV por proyección (2 m por repetición; 5 m en el terreno; 6 m en la roca). En `ConstructorVRET`,
`Mat(nombre, color, textura: "X")` asigna la textura y deja el color base en blanco. Usan texturas la
zona de calma, la rueda y la tirolesa; el edificio no. Las escenas RuedaFortuna y Acantilado se
regeneraron y se hornearon de nuevo; Edificio y ZonaCalma no se regeneraron.

`Pieza` acepta también FBX de una sola malla (`Cielo`, `Mobiliario`): Unity pone la malla en la raíz del
FBX, no como hija. El FBX de Blender no trae el color de los materiales, así que los materiales sin textura
de los modelos nuevos toman su color de la tabla `ColoresModelosNuevos` en `ConstructorVRET`, que debe
coincidir con `COLORES` en `generar_modelos.py`. `Fondo.fbx` trae `Panorama` (banda circular de 420 m de radio con la silueta de colinas, bosques, campos y dos pueblos, uno con iglesia y otro con tanque de agua; 1.440 triángulos; textura `Panorama.png` de 4096 × 512 pintada con bruma; material Unlit teñido #C9D3CC y escalado 1,7 veces en altura para distinguirlo del cielo; no se hornea) y `Bosque` (arboledas sueltas entre 140 y 260 m; 5.768 triángulos; no se hornea). `ParqueArboles`, en `Feria.fbx`, son 60 árboles y 14 arbustos entre 45 y 120 m, lejos de los juegos y del sendero (7.530 triángulos, horneado); reemplaza a los árboles provisionales. La rueda quedó en unos 51.700 triángulos (cálculo del modelo). `Avatar.fbx` está en `Assets/Resources/Avatar`, no en `Modelos`, porque el código lo carga por nombre.
Al hornear la rueda se generan UV de luz también para
`Feria.fbx`; al hornear el acantilado, para `Paisaje.fbx`.

Los cuatro bucles de sonido se sintetizan con `Assets/Resources/Ambiente/Fuente~/generar_ambiente.py`,
que se ejecuta con el Python de Blender. Son WAV mono de 32 kHz y 24 s. Los efectos
(`PoleaRodando`, `Tablas1` a `Tablas3`, `RuedaMotor`, `RuedaCrujido`, `Felicitaciones`) se sintetizan con
`Assets/Resources/Efectos/Fuente~/generar_efectos.py`, también con el Python de Blender.

Unity no importa las carpetas `Fuente~` (terminan en `~`). Las medidas de la rueda y del cable están
repetidas en el script de Blender y en `ConstructorVRET.cs`: si se cambian, hay que cambiarlas en los dos.

### Qué contiene cada escena de inicio

**Visor_Inicio**: todo lo de `SampleScene` (Camera Rig de Meta, `PortadorPaciente` →
`AjusteCalibracion` → Camera Rig, `Global Volume`) menos `_PruebaRecorrido` y la luz, más el objeto
`SesionVisor` con `ServidorVisor`, `CargadorEntornos` y `SesionVisor` (referencias a
`RecorridoPaciente` y al `CenterEyeAnchor`).

**Consola_Inicio**:
- `CamaraPantalla`: solo pinta el fondo de la ventana (no dibuja objetos).
- `CamaraReplica`: cámara con `CamaraReplica` (campo de visión 75°, plano cercano 5 cm).
- `Consola`: `UIDocument` (con `PanelConsola`), `ConsolaOperador` (con `Consola.uss` y la cámara
  réplica asignadas), `ClienteConsola` y `CargadorEntornos`.

---

## 11. Decisiones de diseño y su justificación

| Decisión | Por qué |
|---|---|
| Un proyecto, escenas separadas por programa, entornos aditivos | No se duplican entornos ni código; la réplica no se desincroniza; nada de "si soy el visor, haz esto". |
| Un mismo componente aplica los parámetros en los dos lados | Garantiza que el operador vea lo mismo que el paciente; fácil de argumentar en la tesis. |
| Réplica por pose + parámetros, no por video | Muy poco ancho de banda en la red local, sin carga extra de codificación en el Quest, imagen nítida en el PC. |
| La consola aplica lo que el visor **confirma**, no lo que pidió | Si una orden se pierde o el visor la aplica gradualmente, la réplica sigue siendo fiel. |
| Descubrimiento automático por UDP + IP manual | El operador no tiene que saber la IP del visor; si la red bloquea la difusión, queda la opción manual. |
| TCP con un JSON por línea | Fácil de leer, depurar y documentar; entrega ordenada y confiable de las órdenes. |
| Lectura en hilo de fondo + cola | Las llamadas a Unity siempre en el hilo principal; la red no congela la imagen del visor. |
| Altura gradual (1,5 m/s) y fundidos al cambiar de entorno | Evitar saltos bruscos de la vista, que provocan cibermareo. |
| Emergencia: detención sin rampa + zona de calma | Prioriza cortar el estímulo; el paciente queda en un lugar a nivel del suelo. |
| Arranque en la zona de calma | El paciente se pone el visor en un entorno tranquilo antes de la exposición. |
| Pacientes solo con código y edad | No guardar datos personales identificables. |
| Assembly Definitions por carpeta | El compilador impide que la consola dependa del visor y viceversa. |
| La consola apaga XR al arrancar | Si el build de PC tiene OpenXR activo (para probar con Link), la consola no toma el visor. |
| UI Toolkit + USS | Recomendado en Unity 6 para interfaces de escritorio; los estilos se parecen a CSS y se mapean directo al Figma. |

---

## 12. Cambios en archivos que ya existían

| Archivo | Cambio |
|---|---|
| `Scripts/Recorrido/` → `Scripts/Visor/Recorrido/` | Movido con `git mv` (conserva historial y GUID; las escenas no pierden referencias). |
| `RecorridoPaciente.cs` | 1) Se eliminó el enum `ModoRotacion`: el paciente nunca gira con la ruta. 2) Sin campos serializados de trayectoria ni paradas, ni eventos `UnityEvent`. 3) Nuevas propiedades de solo lectura para la telemetría: `Avanzando`, `TieneDestinoPendiente`, `ParadaDestino`, `UltimaParada`. |
| `Plugins/Android/AndroidManifest.xml` | Se agregó `<uses-permission android:name="android.permission.INTERNET" />` para poder abrir sockets en el Quest. |
| `Scenes/SampleScene.unity` | Sin cambios (sigue siendo la escena de pruebas original). |

No se hizo ningún commit.

---

## 13. Cómo se verificó

1. **Compilación:** el proyecto se copió (sin la carpeta Library) y se compiló con Unity
   6000.3.23f1 en modo batch: 0 errores y 0 advertencias en el código nuevo.
2. **Construcción de escenas:** el menú VRET se ejecutó en esa copia y generó las 6 escenas sin errores.
3. **Prueba de extremo a extremo en un PC:** se compilaron ejecutables de Windows del visor y de la
   consola y se corrieron a la vez. La consola encontró sola al visor por la baliza UDP, se conectó
   por TCP y, controlada por un script de prueba (que **no** está en el proyecto), recorrió:
   peldaño 2 → mover al borde del balcón → SUDS 55 → peldaño 4 (24 m, vidrio) → subir la altura a
   34 m (se vio el cambio gradual) → rueda de la fortuna avanzando → acantilado hacia la mitad de la
   tirolesa → emergencia → pantalla Pacientes → finalizar sesión (CSV guardado) → Registro.
   Se revisaron capturas de cada paso.

### Pruebas

`Assets/Pruebas/PruebaSesionVisor.cs` (PlayMode) hace de consola por TCP contra `Visor_Inicio` y
comprueba que la cabina sube a 15 m y se detiene, que el visor frena al callar la consola, que
ignora un entorno desconocido, que la emergencia lleva a la zona de calma, que se carga el sonido del
entorno y que, con el `ClienteConsola` real, un congelamiento de 1,5 s del programa no frena al
paciente. Se ejecuta en
*Window → General → Test Runner → PlayMode*, sin el visor puesto. `PruebaDatosConsola.cs`, en la
misma carpeta, comprueba qué códigos de paciente se aceptan, el nombre del CSV, que una observación
con saltos de línea ocupe una fila, que un CSV abierto en otro programa falle con `IOException` y que
un `pacientes.json` bloqueado no se pierda.
`PruebaPantallaSesion.cs` (PlayMode) carga `Consola_Inicio` y comprueba el acordeón de tres tarjetas
y las tres pestañas. Con la variable de entorno `VRET_CAPTURAS` apuntando a una carpeta guarda además capturas
PNG de la consola en 1440x900, 1920x1080, 1024x768, 900x900 y 2560x1080.
`PruebaSesionVisor` comprueba además la felicitación pedida por el terapeuta y la automática al llegar
a la última parada del edificio. `PruebaInterpolador.cs` (3 pruebas) comprueba mensajes en ráfagas sin
saltos, la ruta cerrada por el lado corto y el reinicio del visor. `PruebaFelicitacion.cs` muestra la felicitación delante de la cámara y se apaga sola. `PruebaAvatar.cs` comprueba el largo de los huesos, las manos en los mandos, los pies en el piso, los pasos al moverse y el arnés en la cintura. Son 20 pruebas en total
y todas pasan (21/11/2026).

**Lo que todavía no se probó:**
- Un build en el Quest con seguimiento real de la cabeza (en la prueba el visor corrió en el PC
  sin casco, con la cabeza fija a 1,6 m).
- Una red Wi-Fi real entre el Quest y el PC (y el permiso del firewall de Windows).
- El rendimiento en el Quest contra el presupuesto de la tesis (500.000 triángulos, 200 llamadas de
  dibujo, tasa de refresco estable), con los modelos nuevos de la rueda, la tirolesa, la feria, el paisaje, las nubes y el mobiliario (72 FPS).
- El avatar no se ha visto en el visor real (solo en capturas; en el simulador no se probó), ni se ha medido su costo en el Quest 2 junto con el fondo de la rueda.
- Los efectos de sonido (polea, tablas, rueda, felicitación) no se han escuchado, incluida la rueda rehecha el 21/11. Las tablas se rehicieron
  (el pico espectral bajó de 546 a 681 a 42 a 78), pero sigue sin haber escucha.
- El costo de la luz de techo en tiempo real del edificio.
- La felicitación rediseñada solo se vio en captura, no en el visor.
- Las anclas de la escala SUDs no se validaron con la asesora clínica.
- La vista réplica sin saltos se probó con pruebas automáticas, no con el visor real.

---

## 14. Cómo extender el sistema

**Agregar una orden nueva** (por ejemplo, viento):
1. Añadir la constante en `Accion` (`Protocolo.cs`).
2. Si el visor debe informar su valor, añadir el campo en `EstadoVisor`.
3. En `SesionVisor.Ejecutar`, atender la acción.
4. En la consola, un control que llame `consola.Ordenar(new Comando(Accion.X) { ... })`.

**Reemplazar un entorno greybox por el modelo final:** mantener la raíz `Entorno` con
`ParametrosEntorno` y `RutaEntorno` y reasignar *Elevable*, *Soportes* (pivote en la base, 1 m de
alto), *Barandas*, *Superficies* (material transparente) y la ruta con sus paradas. Hornear la
iluminación en esa escena.

**Agregar un entorno:** crear la escena en `Escenas/Entornos`, registrarla en `CatalogoEntornos`
(nombre y nombre visible), agregarla a las listas de escenas de los dos perfiles y usarla en
`JerarquiaExposicion`.

**Cambiar la jerarquía:** editar el arreglo `Peldanos` en `JerarquiaExposicion.cs`.

**Cambiar colores o medidas de la interfaz:** variables al inicio de `Consola.uss`
(`--teal`, `--rojo`, `--fondo`, etc.).

---

## 15. Pendientes y limitaciones conocidas

- La rueda, la tirolesa y la zona de calma ya tienen modelo propio, con feria, paisaje y nubes. En greybox queda el edificio (la habitación inicial sí está amueblada). La iluminación de lo que no se mueve está horneada (menú 4); lo que sube, gira o viaja con el paciente usa luz en tiempo real. Faltan las texturas en los demás entornos.
- El avatar ajusta brazos y piernas solo por la altura: con proporciones distintas, la mano puede verse separada del mando.
- El sonido ambiental y los efectos no están espacializados ni validados al oído.
- La vista réplica va 0,1 s detrás del visor por el interpolador.
- El edificio solo cambió en la habitación inicial amueblada y su luz de techo (a pedido del autor, 21/11). La ciudad sigue intacta.
- La jerarquía de 7 peldaños y los rangos de altura son valores iniciales para calibrar.
- La conexión no tiene autenticación: cualquier consola en la misma red puede conectarse al visor.
  Para un consultorio en una red privada es aceptable; si se usa en una red compartida, conviene
  agregar un código de emparejamiento.
- Un visor acepta una sola consola a la vez (la nueva reemplaza a la anterior).
- La vista espejo es una cámara de 75° en una ventana 16:9, no el campo de visión completo del Quest.
- La "Hz" que informa el visor es el promedio de fotogramas; no reemplaza la medición instrumentada
  con las herramientas de Meta para el capítulo de pruebas de rendimiento.
