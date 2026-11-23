# Consola del operador y visor — cómo está armado y cómo usarlo

Un solo proyecto, con escenas distintas para el visor (Quest, Android) y la consola (PC, Windows).
Los entornos son escenas aparte que ambos cargan de forma aditiva, así que la consola muestra
exactamente lo mismo que ve el paciente.

## Estructura

```
Assets/Escenas/
  Entornos/           Edificio, RuedaFortuna, Acantilado, ZonaCalma
                      (geometría, ruta y ParametrosEntorno; sin cámara ni red)
  Visor_Inicio        Camera Rig + PortadorPaciente + SesionVisor (servidor TCP, baliza, telemetría)
  Consola_Inicio      Cámara réplica + interfaz + cliente TCP

Assets/Scripts/
  Comun/    (VRET.Comun)    Protocolo, ConexionTcp, ParametrosEntorno, RutaEntorno, CargadorEntornos, PoleaTirolesa, SonidoRueda, AvatarPaciente
  Visor/    (VRET.Visor)    ServidorVisor, SesionVisor, VeloVisor, FelicitacionVisor, Recorrido/RecorridoPaciente
  Consola/  (VRET.Consola)  ClienteConsola, CamaraReplica, InterpoladorEstado, ConsolaOperador, Datos/, Interfaz/
```

Cada carpeta es un Assembly Definition: Visor y Consola dependen de Común, pero no entre sí.
**ParametrosEntorno** (Común) es el componente que aplica altura, barandas y transparencia; corre
igual en el visor y en la réplica de la consola.

## Cómo viajan los datos

1. El visor anuncia su presencia cada segundo por UDP (puerto **47801**).
2. La consola escucha, encuentra la IP y se conecta por TCP (puerto **47800**).
3. La consola envía órdenes (`Comando`): cargar entorno, altura, barandas, transparencia, avanzar, parada, emergencia, felicitar…
4. El visor responde 20 veces por segundo con `EstadoVisor`: pose de la cabeza, entorno, parámetros, posición en la ruta, Hz,
   su reloj (`tiempo`), el contador de felicitaciones, la posición, la rotación y si se ve cada mano, y la altura del piso.
5. La consola carga el mismo entorno, le aplica esos valores con ParametrosEntorno y pone su cámara réplica en la pose de la cabeza. Con las manos y la altura del piso dibuja el mismo avatar que ve el paciente.
   Dibuja el estado con 0,1 s de retraso, interpolando entre muestras (`InterpoladorEstado`), para que la vista no dé saltos.
   No se transmite video.

Todo está en `Scripts/Comun/Protocolo.cs`. Cada mensaje es una línea de JSON.

## Probar

- **Visor**: abrir `Visor_Inicio` y dar Play con el Quest por Link. Arranca en la zona de calma.
- **Consola**: abrir `Consola_Inicio` y dar Play. Busca el visor sola; si no lo encuentra, en
  *Opciones de conexión* se escribe la IP del Quest (Ajustes → Wi-Fi → detalles de la red).
- Los dos en el mismo PC: compilar uno de los dos (p. ej. la consola para Windows) y correr el otro en el editor.
- Windows pide permiso de firewall la primera vez que abre la consola: permitir en **redes privadas**.

El visor y la consola tienen que estar en la misma red Wi-Fi.

### Pruebas

`Assets/Pruebas/PruebaSesionVisor.cs` hace de consola por TCP contra `Visor_Inicio`. Se ejecuta en
*Window → General → Test Runner → PlayMode*, sin el visor puesto. `Assets/Pruebas/PruebaPantallaSesion.cs`
carga `Consola_Inicio` y comprueba el acordeón de tres tarjetas y las tres pestañas; con la variable de entorno
`VRET_CAPTURAS` apuntando a una carpeta guarda además capturas PNG de la consola en cinco tamaños.
`PruebaSesionVisor` comprueba también la felicitación (pedida y automática). `Assets/Pruebas/PruebaInterpolador.cs`
comprueba la vista réplica sin saltos. `Assets/Pruebas/PruebaDatosConsola.cs` comprueba los códigos de paciente,
el CSV (observaciones con saltos de línea, archivo abierto en otro programa) y que un `pacientes.json` bloqueado no se pierda. `Assets/Pruebas/PruebaFelicitacion.cs` muestra la felicitación delante de la cámara y se apaga sola (con `VRET_CAPTURAS` guarda capturas). `Assets/Pruebas/PruebaAvatar.cs` comprueba el largo de los huesos del avatar, las manos en los mandos, los pies en el piso, los pasos al moverse y que el arnés lleve el cinturón a la cintura. Son 20 pruebas en total.

### Prueba de desconexión y latencia (sección 3.4.2 de la tesis)

- **Latencia**: cada vez que el paciente llega a una parada, la consola anota en el registro (tipo `Recorrido`) el tiempo de ida y vuelta del ping, por ejemplo `Llegó a Cima · ida y vuelta 34 ms`. Queda en el CSV.
- **Desconexión**: con el visor conectado por USB, leer sus mensajes con `adb logcat -s Unity | grep VRET`. Al perder la consola aparecen dos líneas: `Pérdida de consola detectada X s después de la última recepción` y `Paciente detenido Y s después de la última recepción`. El criterio es X cercano a 1 s y Y menor de 2 s. Si el paciente ya estaba quieto, la segunda línea sale enseguida.

## Avatar del paciente

El paciente ve su cuerpo en primera persona: torso, brazos, manos, piernas y pies, sin cabeza (la cámara es la cabeza). Lo dibuja `Scripts/Comun/AvatarPaciente.cs` con el personaje del equipo (`Resources/Avatar/Personaje.fbx`: ropa y manos de `PersonajeRig2.blend`, con su esqueleto de Mixamo; simplificado de unos 460.000 a unos 18.000 triángulos con `Resources/Avatar/Fuente~/exportar_personaje.py`) y el material `AvatarBase`, que toma el color de cada parte del FBX. Si el mando queda más lejos de lo que alcanza el brazo del personaje, el brazo se alarga hasta un 35 % para que la mano quede en el mando. Para regenerarlo: `blender --background --disable-autoexec PersonajeRig2.blend --python Assets/Resources/Avatar/Fuente~/exportar_personaje.py -- Assets/Resources/Avatar/Personaje.fbx vista.png 15000`.

- **Brazos**: las manos siguen a los mandos cuando el mando está rastreado. Si no, los brazos cuelgan y se balancean al caminar.
- **Piernas**: los pies se apoyan en el piso y dan un paso cuando el cuerpo se aleja más de 17 cm. En el edificio da pasos al recorrer la ruta. En la rueda y la tirolesa los pies se apoyan en el vehículo y no caminan. Colgado del cable, las piernas cuelgan y se mecen.
- **Torso**: cuelga del cuello, 15 cm detrás y 11 cm debajo de los ojos, y gira con la cabeza cuando esta se aparta más de 35°.
- **Tamaño**: se ajusta por la mayor altura de ojos vista, entre 0,8 y 1,2 veces. No proyecta sombras.
- **Arnés**: el arnés de la tirolesa sigue al cuerpo: el cinturón queda en la cintura del avatar y mira hacia donde mira el cuerpo; las cintas van del gancho de la polea hasta ahí y se estiran o acortan un poco (`PoleaTirolesa.SeguirCuerpo`). Sin avatar, el arnés se balancea solo como antes.
- **Consola**: la réplica muestra el mismo cuerpo. Con un visor anterior (sin manos), los brazos cuelgan.
- El largo de brazos y piernas se ajusta solo por la altura: con otras proporciones, la mano puede verse separada del mando. No se ha visto en el visor real.

## Felicitación, escala SUDs y observaciones

- **Felicitar al paciente**: botón en la pestaña *Movimiento* del panel Recorrido (activo solo con el visor conectado).
  El visor muestra una tarjeta redondeada verde azulada con borde dorado, "¡Felicitaciones!" y "Lo lograste", tres estrellas, un halo y confeti que cae despacio, con un arpegio de campanas (2,0 s). También sale sola, una vez por entorno, al llegar a la última parada.
  Queda anotada en el registro como `Refuerzo`.
- **SUDs**: bajo las fichas aparece la descripción del valor (al pasar el puntero, la de esa ficha). Las descripciones
  son una propuesta del equipo, sin validar con la asesora clínica (`Scripts/Consola/Datos/EscalaSuds.cs`).
  El registro guarda el valor, su descripción, el entorno, la altura real del paciente y el peldaño.
- **Observaciones**: tercera tarjeta de la derecha, debajo de Malestar (abrirla cierra las otras dos). Durante la sesión
  se escribe lo que se observa en el paciente y se pulsa *Anotar*. Cada nota queda en el registro con su tiempo
  (tipo `Observación`), se lista debajo del campo y aparece en la vista *Registro* y en el CSV. Sin sesión en curso
  no se puede anotar. No escribir nombres ni documentos del paciente. Mientras se escribe, Espacio no activa la emergencia.

## Compilar

Con Build Profiles (Unity 6), crear dos perfiles:

| Perfil | Plataforma | Escenas |
|---|---|---|
| Visor | Android | `Visor_Inicio` + los 4 entornos |
| Consola | Windows | `Consola_Inicio` + los 4 entornos |

Sin perfiles: menú **VRET → Escenas del build → Visor (Android)** o **Consola (Windows)** deja la lista de escenas lista.

- En el build de la consola, desactivar OpenXR en *XR Plug-in Management → pestaña PC*. Si quedó activo,
  la consola igual lo apaga al arrancar, para no tomar el visor.
- Como dice la guía del equipo: conviene que cada uno tenga su copia del repositorio en una plataforma fija
  (uno en Android con el visor, otro en Windows con la consola), porque cambiar de plataforma reimporta todo.

## Menú VRET

- **1. Crear entornos de prueba (greybox)**: crea los entornos que falten. No toca los que ya existen.
- **2. Crear escena del visor**: copia `Scenes/SampleScene` a `Visor_Inicio`, quita la ruta de prueba y agrega SesionVisor.
- **3. Crear escena de la consola**.
- **4. Hornear iluminación de los entornos**: hornea los mapas de luz de lo que no se mueve en los cuatro entornos. Tarda uno o dos minutos. Hay que repetirlo después de regenerar un entorno. `HornearIluminacion` acepta una lista de entornos; el menú hornea los cuatro.

Las escenas ya están creadas; el menú sirve para regenerarlas si se borran. Para regenerar una escena
de entorno, borrar su `.unity` con Unity cerrado (conservar el `.meta`) y ejecutar el menú; luego
comprobar que sigue en *VRET → Escenas del build*.
- **6. Amueblar la habitación del edificio**: agrega o reemplaza el mobiliario (`Mobiliario.fbx`) y la "Luz del techo" en la escena Edificio sin regenerarla. También corrige los marcos de la puerta (que parpadeaban por z-fighting con la fachada). Si se regenera el edificio desde cero, el constructor también lo amuebla.

La rueda, la tirolesa y el edificio usan las piezas de `Assets/Modelos`, que se generan con Blender (FBX nuevos: `Feria` en la rueda, `Paisaje` en el acantilado, `Mobiliario` en el edificio y `Cielo` en la rueda y el acantilado, y `Fondo` en la rueda; el avatar está en `Assets/Resources/Avatar/Avatar.fbx`):
`blender --background --python Assets/Modelos/Fuente~/generar_modelos.py -- Assets/Modelos`.
Las medidas de la rueda y del cable están en el script y en `ConstructorVRET.cs`: si se cambian,
cambiarlas en los dos. La zona de calma, la rueda y la tirolesa usan texturas de `Assets/Modelos/Texturas`
(Pasto, Follaje, Corteza, Piedra, Madera, AceroBlanco, AceroAmarillo, Hormigon, RocaEstratos, Lona), generadas por el mismo script. El FBX de Blender no trae el color de los materiales: los de los modelos nuevos sin textura toman su color de la tabla `ColoresModelosNuevos` en `ConstructorVRET.cs`, que debe coincidir con `COLORES` en `generar_modelos.py`.
La rueda tiene 96 bombillas y asientos en las cabinas; en la tirolesa la polea es de tres piezas (`Polea`,
`PoleaRueda`, `PoleaArnes`) y lleva el componente `PoleaTirolesa`. Los materiales `Acero` y `Bombilla` son nuevos.
`Fondo.fbx` trae el `Panorama` (banda de 420 m con colinas, bosques y dos pueblos, textura `Panorama.png`, material sin iluminación, sin hornear) y el `Bosque` (arboledas entre 140 y 260 m, sin hornear). `ParqueArboles` está en `Feria.fbx` y sí se hornea.

## Sonidos: dónde están y cómo cambiarlos

Todos los sonidos suenan solo en el visor; la consola no reproduce nada (la réplica no tiene oyente de audio).
Son archivos WAV dentro de `Assets/Resources`, y el código los busca **por nombre**: para cambiar uno basta con
reemplazar el archivo por otro WAV **con el mismo nombre** (mono, 44,1 o 32 kHz, 16 bits). No hay que tocar código
ni escenas. Después de reemplazarlo, volver a compilar el visor.

| Sonido | Archivo | Cuándo suena | Dónde se ajusta el volumen |
|---|---|---|---|
| Ambiente del edificio | `Resources/Ambiente/Edificio.wav` | En bucle mientras está cargado el entorno | `SesionVisor` → campo *Volumen Ambiente* (Inspector de `Visor_Inicio`) |
| Ambiente de la rueda | `Resources/Ambiente/RuedaFortuna.wav` | Ídem | Ídem |
| Ambiente del acantilado | `Resources/Ambiente/Acantilado.wav` | Ídem | Ídem |
| Ambiente de la zona de calma | `Resources/Ambiente/ZonaCalma.wav` | Ídem | Ídem |
| Rodadura de la rueda (motor lejano) | `Resources/Efectos/RuedaMotor.wav` | En bucle mientras la rueda gira; ruido grave con golpes suaves de las juntas; el volumen sube con la rapidez | `Scripts/Comun/SonidoRueda.cs` (0,45 de volumen máximo) |
| Crujidos de las cabinas | `Resources/Efectos/RuedaCrujido.wav` | En bucle mientras la rueda gira; la cabina colgando y meciéndose | `SonidoRueda.cs` (0,5) |
| Polea de la tirolesa | `Resources/Efectos/PoleaRodando.wav` | En bucle mientras el paciente va por el cable | `Scripts/Comun/PoleaTirolesa.cs` (0,8) |
| Pasos en las tablas | `Resources/Efectos/Tablas1.wav`, `Tablas2.wav`, `Tablas3.wav` | Uno al azar cada 0,6 m caminados por la plataforma | `PoleaTirolesa.cs` (0,7); la distancia, en el campo *Paso Tablas* |
| Felicitación | `Resources/Efectos/Felicitaciones.wav` | Con el mensaje de felicitación | `Scripts/Visor/FelicitacionVisor.cs` (0,8) |

Notas:

- Un **bucle** (ambiente, motor, crujidos, polea) debe empezar y terminar igual para que no se oiga el corte.
  Los efectos cortos (tablas, felicitación) conviene que empiecen y terminen en silencio.
- Para **quitar** un sonido sin borrar código, se puede reemplazar el WAV por uno en silencio; si el archivo
  falta, el visor simplemente no lo reproduce.
- Para cambiar un sonido **en un solo entorno**, el ambiente usa el nombre de la escena: `Ambiente/<Escena>.wav`.
- Los sonidos actuales son **sintéticos**, generados con dos scripts que se ejecutan con el Python de Blender:
  `Assets/Resources/Ambiente/Fuente~/generar_ambiente.py` (ambientes) y
  `Assets/Resources/Efectos/Fuente~/generar_efectos.py` (efectos). Si se reemplaza un WAV a mano y luego se vuelve a
  correr el script, el script lo sobrescribe.

  ```bash
  blender --background --python Assets/Resources/Efectos/Fuente~/generar_efectos.py -- Assets/Resources/Efectos
  ```
- No se han escuchado en el visor para validarlos: conviene probarlos con auriculares y ajustar el volumen.

## Reemplazar un entorno greybox por el modelo final

Mantener en la raíz `Entorno` los componentes **ParametrosEntorno** y **RutaEntorno**, y reasignar:

- **Elevable**: lo que sube con la altura (piso del paciente, balcón, ruta).
- **Soportes**: objetos de 1 m de alto con el pivote en la base (torre, columnas); se estiran hasta la altura. La rueda y el acantilado no los usan.
- **Barandas**: los objetos de contención que se prenden y apagan.
- **Superficies**: el piso bajo el paciente, con material URP/Lit en *Surface Type = Transparent*.
- **RutaEntorno**: la spline del recorrido, las paradas con nombre y, si hay, el vehículo (carro, polea).

La iluminación se hornea en cada escena de entorno y la usan los dos builds.

## Datos que guarda la consola

En `%USERPROFILE%\AppData\LocalLow\<Company Name>\<Product Name>\Datos\`:

- `pacientes.json`: código, edad, sesiones, peldaño máximo (sin nombres).
- `Sesiones\<código>_<aaaa-MM-dd_HH-mm-ss>.csv`: cada orden, evento, SUDS (con su descripción y la altura), felicitación (`Refuerzo`) y observación (`Observación`) con su tiempo (separado por `;`).

Si `pacientes.json` está abierto en otro programa al iniciar la consola, la consola no lo sobrescribe: ciérrelo y los
pacientes creados mientras tanto se suman al guardar. Si un CSV no se puede escribir, la consola avisa y se puede
reintentar con *Guardar CSV* en la vista *Registro*.

La jerarquía de 7 peldaños se edita en `Scripts/Consola/Datos/JerarquiaExposicion.cs`.

## Cerrar la consola

La cuarta opción del menú, *Cerrar aplicación*, cierra la consola. Si hay una sesión en curso, se
finaliza y se guarda antes. En el editor detiene el modo Play.

## Atajo

**Espacio** = pausa de emergencia (detiene al paciente y lo lleva a la zona de calma), salvo mientras se escribe en un campo de texto.
