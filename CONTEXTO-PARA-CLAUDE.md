# Contexto para retomar el trabajo (VRET-TESIS)

Documento para pegar o adjuntar al inicio de una sesión nueva con Claude. Resume el proyecto, las decisiones tomadas, cómo se trabaja, el estado al 22/11/2026 y lo pendiente. Lo que ya está en `DOCUMENTACION-CONSOLA-Y-VISOR.md`, `COMO-USAR-CONSOLA.md` y `NOTAS-PARA-LA-TESIS.md` se nombra pero no se repite.

## 1. El proyecto

- Tesis de Ingeniería Multimedia (Universidad de San Buenaventura, Cali): "Diseño y desarrollo de un prototipo de realidad virtual para la exposición gradual en acrofobia como herramienta de apoyo a la terapia cognitivo-conductual".
- Autores: Santiago Ramírez Posso (usuario de esta sesión; en git, `whthfc`) y Angie Nathalia Guevara (en git, `nath`). La asesora clínica que figura en la tesis es Natalia Ramírez.
- Prototipo VRET: el paciente usa un Meta Quest 2 en modo autónomo (APK Android) y el terapeuta controla la sesión desde una consola en Windows. Un solo proyecto Unity con dos destinos de compilación.
- Unity 6000.3.23f1, URP 17.3.0, OpenXR 1.16.1, Meta XR Core SDK 205.0.0, Meta XR Audio SDK 85.0.0, Input System 1.20.0, Splines 2.9.1. Android usa Vulkan y Single Pass Instanced.
- Repositorio: `https://github.com/nathhh075/VRET-TESIS` (Git LFS para FBX, PNG, WAV y otros binarios).

## 2. Arquitectura en una página

- **Escenas**: `Assets/Escenas/Visor_Inicio.unity` (Camera Rig, `ServidorVisor`, `SesionVisor`, `RecorridoPaciente`) y `Consola_Inicio.unity` (UI Toolkit, `ConsolaOperador`, `ClienteConsola`, `CamaraReplica`). Los entornos se cargan aditivos desde `Assets/Escenas/Entornos/`: `Edificio`, `RuedaFortuna`, `Acantilado` y `ZonaCalma` (inicio de la sesión y destino de la pausa de emergencia).
- **Red**: una conexión TCP (puerto 47800), un objeto JSON por línea. UDP (puerto 47801) solo para el anuncio del visor, una vez por segundo. La consola envía un ping cada 0,25 s desde un hilo propio, que además es la señal de presencia. El visor envía `EstadoVisor` 20 veces por segundo, con su reloj (`tiempo`), la pose, los parámetros, el recorrido, el contador de felicitaciones, los FPS, la posición, la rotación y si se ve cada mano, y la altura del piso.
- **Pérdida de enlace**: si el visor pasa 1 s sin recibir nada, frena al paciente en 0,8 s como máximo y conserva entorno, parámetros y destino.
- **Vista réplica**: la consola carga el mismo entorno y dibuja una cámara con la pose recibida, sin video. `InterpoladorEstado` la presenta con 0,1 s de retraso, interpolando cabeza, manos, altura del piso, altura y distancia (en la rueda, por el lado corto de la vuelta).
- **Recorrido**: `RecorridoPaciente` mueve al paciente por la spline del entorno (`RutaEntorno`) y nunca lo gira con la ruta. `ParametrosEntorno` aplica altura, barandas y transparencia en el visor y en la réplica.
- **Avatar del paciente**: `Scripts/Comun/AvatarPaciente.cs` dibuja en primera persona, sin cabeza, el personaje del equipo (`Resources/Avatar/Personaje.fbx`: ropa y manos de `PersonajeRig2.blend`, con su esqueleto de Mixamo; simplificado de unos 460.000 a unos 18.000 triángulos con `Resources/Avatar/Fuente~/exportar_personaje.py`). Mueve sus huesos (brazos con cinemática inversa de dos huesos que siguen a los mandos si están rastreados; piernas con pasos; no proyecta sombras). Corre en el visor y en la réplica de la consola, que recibe las manos y la altura del piso en `EstadoVisor` y las interpola con la cabeza. Con un visor anterior (sin manos) los brazos cuelgan. En la tirolesa el arnés sigue la cintura del avatar (`PoleaTirolesa.SeguirCuerpo`).
- **Rueda**: la altura es el punto del giro donde se detiene la cabina (`alturaPorRecorrido`, de 1 a 41 m). Eje a 23,5 m, radio 20 m, 16 cabinas. El rotor gira con la cabina del paciente y las cabinas cuelgan niveladas.
- **Tirolesa**: el cable tiene caída y flecha (fórmula `AlturaCable`, repetida en `generar_modelos.py` y en `ConstructorVRET.cs`). `PoleaTirolesa` hace girar las ruedas y produce los sonidos de la polea y las tablas. El arnés sigue la cintura del avatar (`SeguirCuerpo`, las cintas se estiran o acortan); sin avatar se balancea como un péndulo.
- **Datos (consola)**: pacientes en `pacientes.json` (código y edad), sesiones en CSV `<código>_<aaaa-MM-dd_HH-mm-ss>.csv` con separador `;`. Tipos de evento: Sesión, Entorno, Ajuste, Recorrido, SUDS, Emergencia, Conexión, Refuerzo y Observación.
- **Jerarquía**: 7 peldaños en `JerarquiaExposicion.cs` (edificio 6, 12, 12 sin barandas y 24 m con piso de vidrio; rueda 15 y 30 m; acantilado 40 m).

## 3. Arte y audio

- Modelos de la rueda, la tirolesa, la zona de calma y, nuevos al 21/11, `Feria.fbx` (rueda), `Paisaje.fbx` (acantilado), `Mobiliario.fbx` (habitación del edificio) y `Cielo.fbx` (nubes), `Fondo.fbx` (panorama lejano y `Bosque` de la rueda) `Assets/Modelos/Fuente~/generar_modelos.py` (Blender 5.3, sin interfaz) exporta FBX en metros y texturas repetibles de 512 px en `Assets/Modelos/Texturas`. `ConstructorVRET` copia las piezas por nombre (`Pieza`) y les asigna los materiales del proyecto que se llaman igual.
- Materiales compartidos con el edificio, que no hay que modificar: `Baranda` y `Piso de madera`. Para la rueda y la tirolesa se crearon `Acero`, `Bombilla` y se usa `Madera`.
- Edificio: lo trabaja Nathalia. Tiene su propio pipeline (`Ciudad.fbx`, modelos en `Assets/Modelos/MODELOS EDIFICIOS`, menú "VRET → 5. Colocar ciudad"). **No tocar la ciudad ni sus modelos.** Excepción pedida por el autor el 21/11: la habitación inicial amueblada (`Mobiliario.fbx`, "Luz del techo" en tiempo real, menú "VRET → 6. Amueblar la habitación del edificio"). La escena no se regeneró.
- El FBX de Blender no trae el color de los materiales: los sin textura de los modelos nuevos toman el color de `ColoresModelosNuevos` en `ConstructorVRET` (debe coincidir con `COLORES` en `generar_modelos.py`).
- Los objetos fijos lejanos (montañas, nubes, pasto lejano) usan `MarcarEstatico(grupo, horneado: false)`: sin mapa de luz.
- Sonidos sintéticos: ambiente por entorno en `Assets/Resources/Ambiente` (`generar_ambiente.py`) y efectos en `Assets/Resources/Efectos` (`generar_efectos.py`: PoleaRodando, Tablas1 a 3, Felicitaciones, RuedaMotor, RuedaCrujido). Se generan con el Python de Blender. Nunca se han escuchado para validarlos. Incluyen `SonidoRueda` (Scripts/Comun, rodadura lejana y crujidos de la rueda, rehechos el 21/11 porque sonaban irreales; solo en el visor) y las tablas rehechas sin tono. La guía de sonidos (dónde están y cómo cambiarlos) está en `COMO-USAR-CONSOLA.md`.
- Iluminación: mixta. Lo estático está horneado (modo sustractivo); lo que sube, gira o viaja con el paciente es luz en tiempo real.

## 4. Consola (interfaz)

- A la derecha, tres tarjetas en acordeón (abrir una cierra las otras): Recorrido, con las pestañas Peldaños, Movimiento y Ajuste fino; Malestar (SUDs); y Observaciones.
- SUDs: once fichas con una descripción por valor (`EscalaSuds.cs`), sin ningún tramo marcado (las marcas de 40 a 60 se quitaron a pedido del usuario). El botón dice el valor que registra. El evento guarda la altura real del paciente (`ConsolaOperador.AlturaPaciente`).
- Movimiento: Avanzar, Pausar, Regresar, velocidad, Recalibrar y "Felicitar al paciente".
- Observaciones: durante la sesión, campo de texto y botón Anotar; cada nota es un evento `Observación` con su tiempo (ya no hay campo al final de la sesión).
- Menú: Sesión, Pacientes, Registro y Cerrar aplicación (si hay sesión, la guarda).
- Ventanas angostas (menos de 1250 px lógicos): clase `consola--estrecha`.
- Barra superior: "Elegir paciente" y "Sesión de prueba" separados 12 px (22/11).

## 5. Cómo se trabaja aquí

### Preferencias del usuario

- Todo en español. Respuestas directas.
- Cambios mínimos y completos. No reescribir lo que funciona.
- **Interfaz**: no cambiarla sin preguntar, salvo que el pedido la incluya.
- **Delegar** las tareas sencillas (lecturas largas, documentación, generación de sonidos) a modelos más baratos (Haiku o Sonnet) y reservar el modelo principal para lo complejo.
- **Commits**: no hacer commit hasta que el usuario lo pida. Hasta ahora siempre respondió "Todavía no".
- **Tesis (Word)**: cambiar solo lo que no coincide con el proyecto o es incoherente, en la redacción del autor, sin tocar imágenes salvo pedido. Sin metadatos de autoría ni caracteres ocultos. Antes de cualquier cambio a la tesis, comparar con el PDF.
- **Entrevista al psicólogo**: implementar solo lo que el usuario indique. El punto 7 (autonomía del paciente) se excluyó a propósito.
- Preguntar lo que sea necesario cuando una observación admite varias lecturas.

### Herramientas y comandos (Windows, Git Bash)

- Unity: `"/c/Program Files/Unity/Hub/Editor/6000.3.23f1/Editor/Unity.exe"`. Antes de usarlo en batch, comprobar que el usuario no tiene el editor abierto con el proyecto: `unity status --format json --project-path "M:/ProyectosUnity/VRET-TESIS"` (debe dar `"count": 0`). Si lo tiene abierto, pedirle que lo cierre.
- Pruebas PlayMode: 20 (con `PruebaFelicitacion` y `PruebaAvatar`). Las 20 pasan al 21/11. La ejecución dentro del editor abierto se colgó una vez; lo fiable es pedir al usuario que cierre Unity y correrlas en batch. Con el editor cerrado:

  ```bash
  "/c/Program Files/Unity/Hub/Editor/6000.3.23f1/Editor/Unity.exe" -batchmode -projectPath "M:/ProyectosUnity/VRET-TESIS" -runTests -testPlatform PlayMode -testResults resultados.xml -logFile unity.log
  ```

- Capturas de la consola: con la variable `VRET_CAPTURAS` apuntando a una carpeta, `PruebaPantallaSesion` guarda PNG en varios tamaños.
- Para lo que no cubre una prueba (regenerar escenas, capturas de modelos), escribir un script temporal en `Assets/Editor` y ejecutarlo con `-batchmode -quit -executeMethod Clase.Metodo`; después borrarlo junto con su `.meta`.
- Blender 5.3: `"/m/SteamLibrary/steamapps/common/Blender/blender.exe" --background --python <script> -- <salida>`. Genera modelos, texturas y sonidos (su Python trae numpy).
- Regenerar un entorno: borrar su `.unity` (conservar el `.meta`), ejecutar `ConstructorVRET.CrearEntornos()` y luego `ConstructorVRET.HornearIluminacion(<entornos>)` (acepta una lista; el menú hornea los cuatro).
- Pillow está instalado en un entorno aparte del scratchpad, que se borra entre sesiones. Si hace falta, crear otro venv e instalarlo.
- Word: `pandoc` y LibreOffice no están instalados. Microsoft Word sí (COM desde PowerShell: abrir en solo lectura, exportar a PDF y contar páginas).
- La herramienta Read no abre PDF en este equipo (falta `pdftoppm`); `pdftotext` sí funciona.

### Trampas conocidas

- Al regenerar escenas, Unity quita entradas de `Assets/Settings/Build Profiles/*.asset` y a veces cambia el GUID del `.meta` de la escena. Restaurarlos con `git checkout -- "Assets/Settings/Build Profiles" <escena>.unity.meta`.
- Unity en batch reescribe a veces `OpenXRPackageSettings.asset`, `GraphicsSettings.asset`, `ProjectSettings.asset` y `m_CurrentDeploymentTargetId` en `Visor_Inicio.asset`. Si no son cambios buscados, restaurarlos.
- `VRET.Consola` no referencia Unity.Splines: usar `RutaEntorno.Cerrada` en vez de tocar la spline desde la consola.
- Los objetos creados en una prueba nacen en la escena activa (el entorno) y se destruyen al cambiar de entorno: usar `DontDestroyOnLoad`.
- En Git Bash, un heredoc de Python con comillas simples dentro de la orden falla. Escribir el script en un archivo y ejecutarlo.
- La salida de Python en la consola es cp1252: usar `PYTHONIOENCODING=utf-8`.
- Al regenerar una escena de entorno su `.meta` cambia de GUID: restaurarlo con git ANTES de hornear (hornear con el GUID temporal deja los datos de luz apuntando al GUID equivocado). Orden: borrar el `.unity`, `CrearEntornos`, restaurar el `.meta` y los Build Profiles, y recién entonces `HornearIluminacion`.
- `WaitForEndOfFrame` nunca llega en modo batch: una prueba que lo use se cuelga.
- Unity importa un FBX de una sola malla con la malla en la raíz, no como hija.
- El FBX de Blender no trae colores de material.
- USS: con la misma especificidad gana la regla que va más abajo en `Consola.uss`. `.consola .boton { margin: 0 }` anulaba los márgenes de la barra superior; hubo que nombrar `.boton` en el selector.
- Las pruebas PlayMode dentro del editor abierto (`unity command test run --async-tests`) se colgaron con la escena vacía: correrlas en batch con el editor cerrado.

## 6. Estado al 21/11/2026

- Último commit: `d3964a0` (Nathalia: entorno Ciudad y modelos de edificios).
- **Sin commit**, unos 50 archivos con los cambios de la entrevista al psicólogo:
  - Scripts nuevos: `InterpoladorEstado.cs`, `EscalaSuds.cs`, `FelicitacionVisor.cs`, `PoleaTirolesa.cs`.
  - Scripts cambiados: `Protocolo.cs`, `SesionVisor.cs`, `ConsolaOperador.cs`, `CamaraReplica.cs`, `RegistroSesion.cs`, `RutaEntorno.cs`, `PantallaSesion.cs`, `PantallaRegistro.cs`, `Consola.uss` y `ConstructorVRET.cs`.
  - Prueba nueva `PruebaInterpolador.cs`; `PruebaSesionVisor.cs` ampliada.
  - Modelos `RuedaFortuna.fbx` y `Tirolesa.fbx`, tres texturas nuevas y `Resources/Efectos` (5 WAV).
  - Escenas `RuedaFortuna` y `Acantilado` regeneradas y horneadas, con materiales nuevos o texturizados.
  - Documentación actualizada.
  - Cambios del 21/11, también sin commit: `Feria.fbx`, `Paisaje.fbx`, `Mobiliario.fbx`, `Cielo.fbx`, texturas RocaEstratos y Lona, `SonidoRueda`, sonidos de la rueda y de las tablas, felicitación rediseñada, `PruebaFelicitacion`, menú 6, y las escenas RuedaFortuna y Acantilado regeneradas y horneadas de nuevo (Edificio sin regenerar). Ver `NOTAS-PARA-LA-TESIS.md`, Parte 10.
  - Después, el mismo día: avatar del paciente (`AvatarPaciente.cs`, `Avatar.fbx`, `AvatarBase.mat`, `PruebaAvatar`), fondo y parque de árboles de la rueda (`Fondo.fbx`, `ParqueArboles` en `Feria.fbx`), sonido de la rueda rehecho, y corrección de los marcos de la puerta del edificio (menú 6). Escena RuedaFortuna regenerada y horneada otra vez. Ver Parte 11.
  - Al final: el arnés de la tirolesa sigue la cintura del avatar (prueba en `PruebaAvatar`) y los botones de la barra superior quedaron separados. 20 pruebas, todas pasan.
  - El protocolo cambió (manos y piso en `EstadoVisor`): hay que recompilar el visor y la consola juntos.
- En la raíz hay carpetas sin seguimiento que no creó el asistente: `CONSOLA/` (parece un build de la consola) y `.idea/` (del editor). `DevAgentSettings.asset` y `UniversalRenderPipelineGlobalSettings.asset` los modificó el editor del usuario.
- 23/11: el avatar pasó a ser el personaje del equipo (`Personaje.fbx`, exportado de `Documentos\Ing Multimedia - USB\...\Animacion Personaje\PersonajeRig2.blend` con `Resources/Avatar/Fuente~/exportar_personaje.py`, que abre el .blend con `--disable-autoexec`); se retiró el avatar geométrico de `generar_modelos.py`. La armadura está oculta en el .blend: el script la muestra antes de exportar o el FBX sale sin esqueleto. 20 pruebas, todas pasan.
- 23/11: tesis corregida en `Descargas\VRET - Tesis (corregida).docx` y `... (corregida, cambios resaltados).docx`, a partir de `Descargas\VRET - Tesis.docx` (69 correcciones sin decisión del autor y referencias renumeradas). Lo hecho y lo pendiente está en `REVISION-TESIS.md`. El capítulo 4 queda para después.
- Documentos de la tesis fuera del repositorio: ver `NOTAS-PARA-LA-TESIS.md`, Parte 8 (Word corregido, versión con cambios resaltados, figuras 3.2 a 3.5 en `Descargas\Figuras tesis VRET`).
- `NOTAS-PARA-LA-TESIS.md`:
  - Parte 1: UDP y TCP.
  - Parte 2: otros cambios en el texto.
  - Parte 3: qué se puede añadir.
  - Parte 4: decisiones del autor.
  - Parte 5: interfaz de la consola.
  - Parte 6: iluminación horneada.
  - Parte 7: entrevista al psicólogo.
  - Parte 8: estado del Word y las figuras.
  - Parte 9: hallazgos de la revisión de código del 16/11.
  - Parte 10: entornos ampliados, sonidos y felicitación.
  - Parte 11: avatar, fondo de la rueda, sonido de la rueda y marco de la puerta.
- `REVISION-TESIS.md`: revisión completa de la tesis (PDF del 23/11) contra el proyecto, con lo ya aplicado al Word.

## 7. Entrevista al psicólogo (19/11/2026)

- Entrevistado: Juan Pablo Valencia, psicólogo con enfoque TCC (autorizó grabación y nombre). Archivo: `Descargas\Entrevista_psicologo_TCC1.docx`.
- Parte A, implementado: puntos 2 (modelos de la rueda), 3 (modelos, polea y sonidos de la tirolesa), 8 (SUDs con descripciones; el rango 40 a 60 se marcó y luego se quitó), 9 (vista réplica sin saltos y observaciones durante la sesión) y 10 (felicitación manual y automática).
- No implementado: punto 1 (edificio) y punto 7 (autonomía del paciente), por decisión del usuario. Tampoco las respuestas de la parte B (por ejemplo, mostrar cuánto tiempo lleva el paciente frente a un estímulo).
- Aclaración del usuario: el "mareito" del punto 9 era el movimiento errático de los objetos en la pantalla de la consola, no en el visor.

## 8. Pendientes

- Probar en el Meta Quest 2: 72 FPS con todo lo nuevo (feria, paisaje, nubes, fondo, mobiliario; unos 51.700 triángulos en la rueda; el avatar suma unos 18.000 en todos los entornos), el costo de la luz de techo en tiempo real, cuadros atrasados, latencia orden-efecto y la vista réplica por Wi-Fi real.
- Ver el avatar y el arnés en el simulador y en el visor real con el paciente moviéndose (solo se verificaron en capturas y pruebas). El largo de brazos y piernas se ajusta solo por la altura: con otras proporciones, la mano puede verse separada del mando.
- Escuchar y ajustar los sonidos (ambiente y efectos, incluidos los nuevos de la rueda y las tablas). La felicitación nueva solo se vio en captura, no en el visor.
- Validar las descripciones de la escala SUDs con la asesora clínica.
- Decisiones del autor para la tesis:
  - Felicitación frente a C10, RCI-07 y la sección 1.6.
  - Disparo automático de la felicitación.
  - Retraso de 0,1 s de la réplica frente al criterio de 100 ms.
  - El resto, en la Parte 4 de las notas.
- Recapturar las Figuras 3.3 y 3.5 (no muestran los cambios de la entrevista) e insertar las figuras nuevas en el Word, con sus pies.
- Tesis: RNF-04 ("X min"), sección 4.5 (declaración de uso de IA), resumen, abstract y glosario vacíos. La observación cualitativa es texto libre y podría contener datos identificables.
- Revisión de código del 16/11: atendida el 21/11 (ver `NOTAS-PARA-LA-TESIS.md`, Parte 9). `SampleScene` conserva `_PruebaRecorrido` a propósito: no va en ningún build y "Crear escena del visor" lo quita al copiarla.
- El edificio sigue con geometría provisional en la parte que no reemplazó la ciudad (lo trabaja Nathalia), salvo la habitación inicial amueblada.
