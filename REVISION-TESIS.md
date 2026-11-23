# Revisión de la tesis contra el proyecto

Versión revisada: `Descargas\VRET - Tesis-1.pdf` (la que tiene 70 referencias, Figuras 3.1 a 3.7 y Tablas hasta la 3.19). Fecha: 23/11/2026. Estado del proyecto: el de `CONTEXTO-PARA-CLAUDE.md` (avatar, observaciones durante la sesión, felicitación, feria, paisaje, fondo, 20 pruebas).

Cómo se hizo: se extrajo el texto del PDF y se comparó cada afirmación con el código, la documentación y las notas. Las tablas salieron desalineadas en la extracción (sobre todo 2.2, 3.1, 3.3, 3.7 a 3.11, 3.14 y 3.15): lo marcado "verificar en el PDF" puede ser solo efecto de la extracción. Las figuras se juzgaron por su pie y el texto que las describe. No se verificaron las cifras de las fuentes bibliográficas.

**Estado al 23/11:** se aplicaron al Word (`Descargas\VRET - Tesis (corregida).docx` y la copia con los cambios resaltados) 69 correcciones que no requerían decisión del autor, y se renumeraron las referencias para que la [19] (glTF) quede en el orden de su primera cita (ahora [64]; las antiguas [20]–[64] bajan un número). No se tocaron: capítulo 4, figuras y sus pies, marcadores `X min`/`[COMPLETAR]`/`[VALIDAR]` y las decisiones de la sección 6. Tampoco lo que pide filas o párrafos nuevos (sección 5).

Gravedad: **alta** = contradice el proyecto, es falso o queda un marcador sin completar; **media** = desactualizado, impreciso o incompleto; **baja** = forma, numeración o redacción.

## Lo más urgente

1. Siete marcadores sin completar (`X min`, `[COMPLETAR]`, `[VALIDAR]`), ver sección 1.
2. El capítulo 4 está vacío (solo títulos), y la sección 4.5 también.
3. La felicitación existe en el prototipo, pero C10, RCI-07 y la sección 1.6 dicen que no hay recompensas. Decisión del autor.
4. El criterio de cibermareo se contradice: la Tabla 3.9 dice "SSQ ≤ 20" y la sección 3.4.2 lo cambia a "mediana ≤ 2 por ítem".
5. El pipeline de arte describe desplegado UV, horneado de mapas, atlas y modelado a partir de referencias. En realidad los modelos se generan por script, con UV proyectadas y texturas repetibles.
6. La consola descrita (paneles Recorrido, Jerarquía y Malestar) ya no es la actual (tres tarjetas en acordeón, con Observaciones). Las Figuras 3.3 y 3.5 y la Tabla 3.14 están desactualizadas.
7. Se repite que el visor "solo procesa la cabeza" y que por la red "solo circula la pose de la cabeza". Ahora también se leen los mandos y se envían las manos, para el avatar.
8. La referencia [19] (glTF) se cita por primera vez después de la [20] y de la [64]: el orden IEEE no se cumple. Además, el proyecto no usa glTF.
9. La prueba piloto con cinco bomberos está en pasado. Si se hizo, faltan sus datos; si no, va en futuro.
10. La entrevista al psicólogo del 19/11/2026 ya se hizo y no aparece en ninguna parte.

## 1. Marcadores sin completar (alta)

| Dónde | Texto | Qué falta |
|---|---|---|
| Tabla 3.9, RNF-04 | "Conexión estable durante una sesión completa de X min" | La duración (la misma de la Tabla 3.18) |
| Tabla 3.18 | "[COMPLETAR] min" | La misma duración |
| 3.4.2, latencia | "secuencia fija de [COMPLETAR: número] órdenes" | El número de órdenes |
| Tabla 3.16, fila "Mensaje de felicitación" | "[VALIDAR: …]" | Depende de la decisión sobre la felicitación |
| 3.4.2, RNF-05 | "[VALIDAR: añadir una lista de tareas…]" | La lista de tareas del SUS |
| 3.4.2, criterios de exclusión | "[VALIDAR: confirmar estos criterios…]" | Confirmarlos con la asesora |
| 3.4.2, consentimiento | "[VALIDAR: en la prueba piloto el consentimiento fue verbal…]" | Decir si fue verbal o escrito |
| Capítulo 4 (4.1 a 4.5) | Solo títulos | Todo (ver sección 7) |

## 2. Contradicciones con el proyecto

### Capítulo 1

- **1.6, restricción narrativa** ("no presentan mecánicas de recompensa ni personajes"). Hay felicitación manual ("Felicitar al paciente") y automática, con mensaje, estrellas, confeti y sonido, y queda en el registro como `Refuerzo`. **Alta**, decisión del autor: quitar la felicitación o redefinir la restricción como "sin puntos, niveles ni recompensas que condicionen el avance; solo un refuerzo puntual que el terapeuta decide". Lo mismo en C10 (Won't) y RCI-07. El avatar es el cuerpo del propio paciente, no un personaje; conviene aclararlo.
- **1.4, "la interacción del paciente es únicamente perceptual" y "bucle acción-percepción del seguimiento de cabeza"**. Las manos siguen a los mandos para dibujar el avatar. **Media**. Corrección: "seguimiento de cabeza y manos, que solo mueve su propio cuerpo virtual y no altera el entorno".
- **1.4, "la consola renderiza a partir de la pose de su cabeza"**. La réplica usa la cabeza, las manos, la altura del piso, la altura y la distancia, y se presenta con 0,1 s de retraso para que no salte. **Media**.
- **1.4, "la iluminación se precalcula mediante mapas de luz horneados"**. La iluminación es mixta: lo fijo está horneado; lo que sube, gira o viaja con el paciente (planta del edificio, cabinas, cumbres, arnés, luz de techo de la habitación) va en tiempo real. **Media**. La misma frase se repite en C03, en las Tablas 3.3 y 3.5 (R1) y en 3.1.2 y 3.3.1.
- **1.6, "el resto del entorno se construye con geometría simple"**. Ya hay feria, paisaje, montañas, nubes, fondo, mobiliario y ciudad, todo de bajo número de triángulos y con texturas repetibles. **Media**. Corrección: "el mayor detalle se concentra en el estímulo central; el resto usa pocos triángulos y texturas repetibles".

### Capítulo 2

- **Tabla 2.2 y 2.3, "registro de sesión protegido como datos de salud"**. Los datos se guardan en local (código y edad en `pacientes.json`, sesiones en CSV), sin cifrado. Las observaciones son texto libre y pueden contener datos identificables. **Alta** si se afirma una protección que no existe. Corrección: "registro local seudonimizado (código del paciente), sin identificadores directos".
- **Tabla 2.2, "compatibilidad con otros visores Meta Quest"**. Solo se ha usado el Quest 2 (y el simulador). **Media**. Corrección: "pensado para portarse mediante OpenXR; probado solo en Meta Quest 2".

### Sección 3.1

- **3.1.2, paso 3, "Desplegado UV, texturizado y horneado de mapas"**. No hay desplegado: las UV se proyectan por cara en `generar_modelos.py` y las texturas son repetibles de 512 px generadas con ruido. No se hornean mapas de textura. **Alta**.
- **3.1.2, pasos 1 y 2, "Modelado en Blender a partir de referencias" y "reducción de geometría"**. Los modelos de la rueda, la tirolesa, la zona de calma, la feria, el paisaje, el fondo, el mobiliario y el avatar se generan con un script de Python en Blender 5.3, ya con pocos triángulos; no hay decimación ni LOD. La ciudad del edificio es trabajo de Nathalia. **Media**: corregido en el Word (23/11) en lo que era falso.
- **3.1.2, "integración continua"**. No hay servidor de CI: hay GitHub con Git LFS y 20 pruebas PlayMode que se corren a mano. **Media**. Corrección: "verificación antes de cada integración".
- **Tabla 3.5, R3, "marcas de tiempo en consola y visor"**. Lo que se mide es la latencia de ida y vuelta del ping (y el visor manda su reloj para interpolar). No hay registro de "orden enviada frente a orden aplicada". **Media**. Lo mismo en RNF-02, RNF-08 y la Tabla 3.11.

### Sección 3.2

- **RF-08, "detiene la exposición y reduce su intensidad sin cambiar de escenario"**. La pausa de emergencia lleva al paciente a la zona de calma, que es otro entorno. No hay una acción aparte para "reducir intensidad" (se hace con altura, barandas o Pausar). **Alta**. Corrección: separar "pausar el recorrido" y "pausa de emergencia: detiene al paciente y lo lleva a la zona de calma, conservando la sesión".
- **RF-10, "SUDs en cada punto de parada"**. Se puede registrar en cualquier momento; el evento guarda el tiempo, el valor con su descripción, el entorno, la altura real y el peldaño. **Media**. Si se quiere obligar en cada parada, es un pendiente del prototipo; si no, corregir el texto. Lo mismo en 3.2.1 ("pide el reporte en cada punto de parada") y en la fila SUDs de la Tabla 3.11.
- **RF-12, acceso con registro personal (Could)**. No existe inicio de sesión. **Media**. Pasarlo a trabajos futuros o quitarlo.
- **RNF-12 y RCI-07, "listas de verificación"**. No existen. **Media**. Crearlas o cambiar el instrumento.
- **Tabla 3.11, "10 repeticiones por escenario, I3"** y criterios parecidos. No se han hecho; solo hay pruebas automáticas en el computador. **Media**. No redactarlo como cumplido.

### Sección 3.3

- **3.3.1, "el visor solo procesa el seguimiento de la cabeza"** y **"lo único que circula por la red son… la pose de la cabeza"**. El visor lee los mandos (`OVRInput`) y envía las manos y la altura del piso en el estado. **Alta**. Corrección: "aunque el paciente no opera controles, el visor lee la posición de los mandos solo para dibujar su cuerpo; no producen ninguna orden".
- **3.3.1, "desacopla el prototipo del kit propietario [18]"**. El visor usa el SDK de Meta (`OVRInput`, `OVRManager`) para los mandos y el recentrado. **Media**. Corrección: "reduce la dependencia del kit propietario, que se usa solo para los mandos y el recentrado" (RNF-11, "sin depender en exclusiva", sí es correcto).
- **Tabla 3.12**:
  - Anuncio: "identificador y dirección del visor". Envía `VRET-VISOR|nombre|puerto`; la consola toma la IP del remitente. **Media**.
  - Faltan los mensajes Felicitar, Recalibrar y el eco del ping. **Media**.
  - "Pose y avance": faltan las manos, la altura del piso, el reloj del visor y el contador de felicitaciones. **Media**.
  - "Cambio a uno de los tres entornos": son cuatro con la zona de calma. **Baja**.
- **3.3.2, Tabla 3.13 y principio 2, "cada color tiene un solo significado"**. El coral no es exclusivo de la pausa: también marca "desconectado", las alertas de error, los botones de peligro y la fila de emergencia del registro. Los colores "Selección #D8DDD8" y "Texto de ayuda #A29F9C" no existen en el código; el texto secundario es la tinta con 60 % y 75 % de opacidad. La fila con contraste 2,28:1 no cumple el 4,5:1 que la misma sección exige. **Alta** en los valores, **media** en el principio.
- **3.3.2, "texturas agrupadas en atlas"**. No hay atlas. **Media**.
- **3.3.2, "materiales con el modelo de glTF 2.0 [19]"** y **"desde Blender, en la unidad de glTF"**. El proyecto exporta solo FBX y usa URP Lit. El FBX no trae colores: los asigna el constructor. El segundo canal UV para mapas de luz lo genera Unity al importar, no Blender. **Baja**.
- **3.3.2, audio**. Describe solo un bucle por entorno. Hay efectos: polea, pasos en las tablas, rueda (rodadura y crujidos) y felicitación. Dice que "el flujo tiene cuatro pasos" y enumera tres. Dice que los niveles se revisan con la asesora, pero ningún sonido se ha escuchado aún. **Media**.
- **3.3.2, "animaciones solo en el estímulo"**, "sin personas" y "sin elementos de juego". Hay avatar con pasos y felicitación. **Alta** junto con la decisión de 1.6.
- **3.3.2, "el modelo low poly del edificio es provisional"**. Parte del edificio ya es la ciudad de Nathalia y la habitación está amueblada. **Media**.

### Sección 3.4

- **Tabla 3.9 y su párrafo, RNF-06, "puntaje total ponderado del SSQ ≤ 20"**, frente a 3.4.2, que lo reformula como "mediana de cada ítem ≤ 2" y dice que "el cambio se refleja también en RNF-06 y en la Tabla 3.11". En la Tabla 3.9 no se aplicó. **Alta**.
- **Tabla 3.16**:
  - "Se carga el sonido de cada entorno": la prueba solo comprueba el ambiente de la rueda. **Media**.
  - Falta que la prueba de sesión también cubre la felicitación pedida y la automática. **Media**.
  - "La consola avisa en lugar de perder la sesión": la prueba comprueba que guardar falla con `IOException`, no el aviso en pantalla. **Baja**.
  - Las capturas en cinco resoluciones solo se generan con la variable `VRET_CAPTURAS`. **Baja**.
  - Faltan las pruebas nuevas: avatar (3) y felicitación (1). Son 20 en total. **Media**.
- **3.4.1, "con la cabeza del paciente fija a 1,6 m"**. En las pruebas no aparece ese valor. **Baja**, verificar de dónde sale.
- **Tabla 3.17**:
  - "VRET, 0.1.0" para la consola: el identificador de Windows sigue siendo el de la plantilla (`com.Unity-Technologies.com.unity.template.urp-blank`). **Baja**: cambiarlo en el proyecto o en el texto.
  - "XR: ninguno; la consola desactiva XR al iniciar" contradice 3.3.1, que dice que OpenXR está "activo solo en el destino Android". El destino de Windows tiene XR configurado y la consola lo apaga al arrancar. **Baja**.
- **3.4.2, "el primero fue una prueba piloto con cinco bomberos"**. Está en pasado. **Alta**, verificar: si se hizo, faltan los datos en 4.2; si no, pasarlo a futuro.
- **3.4.2 y Tabla 3.19, validación con psicólogos**. Usa I-CVI y S-CVI desde 3 expertos. La entrevista que ya se hizo fue con un solo psicólogo: con uno se reporta porcentaje de acuerdo. Verificar que la Parte A tenga "doce elementos" (la entrevista usa puntos del 1 al 10). **Media**.
- **3.4.2, latencia**. El valor que muestra la consola es un promedio suavizado del ping, no el valor crudo. **Baja**: decirlo, o guardar el crudo.
- **Limitaciones**. Falta decir que la vista replicada lleva 0,1 s de retraso fijo, lo que interactúa con el criterio de 100 ms. **Media**, decisión del autor.

## 3. Coherencia interna

- **Referencias**: la [19] (glTF) aparece por primera vez después de la [20] y la [64] (orden 62, 63, 18, 64, 19). Hay que renumerar, o citarla antes. Todas las referencias de la 1 a la 70 están citadas y no hay citas a números inexistentes. **Alta** (formato IEEE).
- **Tabla 2.1**: la [28] aparece entre la [33] y la [34]. **Baja**, verificar en el PDF.
- **Formato de referencias**: **baja**. Lo que hay que unificar:
  - "Consultado / Disponible" antes y después del DOI ([3], [15], [23]).
  - Punto o coma tras el autor ([6] frente a [1]).
  - La [31] sin autor (RFC 9293, W. Eddy).
  - Normas y leyes sin un formato común ([12], [39], [41], [43] a [46]).
  - "artno" en vez de "Art. no.".
  - Dominios de Unity mezclados (docs.unity3d.com y docs.unity.com).
- **[65]** es MDN, no el estándar WCAG del W3C. **Baja**: citar WCAG 2.1.
- **[70]** es un artículo de una revista educativa, citado para el umbral I-CVI de 0,78. **Baja**: una fuente metodológica estándar sería más sólida.
- **"Zona de descanso"** (lista de módulos de 3.3.1 y RF-17) frente a **"zona de calma"** (resto de la tesis y el código). **Baja**: unificar.
- **"Los tres entornos"** en varios lugares (3.1.2 y Tabla 3.12) frente a cuatro escenas, con la zona de calma. **Baja**: decir "tres entornos de exposición y una zona de calma".
- **Tabla 3.1 frente a Tabla 3.2**: C08 parece estar en I3 en una e I6 en la otra. **Baja**, verificar en el PDF.
- **Tabla 3.7 y su texto**: "solo Amelia VR, C2Care y Fornix conservan al profesional", pero la fila de Fornix parece decir autoexposición. **Media**, verificar en el PDF.
- **Tabla 2.2**: las filas parecen desplazadas (Compatibilidad y Eficiencia de desempeño con descripciones cruzadas). **Media**, verificar en el PDF.
- **Tabla 2.1, fila Azimisefat**: "solo un 9,8 %" no dice de qué es el porcentaje. **Media**.
- **Redacción que cambia el sentido**:
  - 1.2: "esa reorganización realiza afectaciones" debería decir "produce".
  - 3.3.1: frases sin punto final y un fragmento suelto ("Por lo que este apartado…").
  - **Baja**.

## 4. Figuras

- **Figura 3.2** (arquitectura): verificar que muestre la pose por TCP y que mencione FBX, no "glTF o FBX". La versión redibujada está en `Descargas\Figuras tesis VRET\Figura 3.2.png`, pero no muestra las manos.
- **Figura 3.3** (vista Sesión) y **Figura 3.5** (pie: "paneles de recorrido, jerarquía de exposición y malestar"): desactualizadas. Hoy son tres tarjetas en acordeón: Recorrido (con las pestañas Peldaños, Movimiento y Ajuste fino), Malestar con la descripción de cada valor, y Observaciones. Hay que recapturar y cambiar el pie.
- **Figura 3.4** (menú): verificar que tenga "Cerrar aplicación".
- **Figuras 3.6 y 3.7** (Pacientes y Registro): verificar que la Figura 3.7 no muestre la antigua tarjeta "Observación cualitativa" del final de la sesión.
- Las Figuras 3.2, 3.6 y 3.7 aparecen solo en su pie y no se citan en el texto. Verificar.
- Las capturas se pueden generar con `PruebaPantallaSesion` y `VRET_CAPTURAS`.

## 5. Qué falta añadir

En el texto:

- **Zona de calma** como cuarto entorno (inicio de la sesión y destino de la pausa de emergencia), en 1.4 y en los requisitos.
- **Jerarquía de 7 peldaños** con sus valores (edificio 6, 12, 12 sin barandas y 24 m con piso de vidrio; rueda 15 y 30 m; acantilado 40 m) y la acción "ir a peldaño". Además, los rangos de altura de cada entorno: edificio de 0 a 40 m, rueda de 1 a 41 m, acantilado de 15 a 80 m.
- **Avatar del paciente**: cuerpo en primera persona sin cabeza, brazos que siguen a los mandos, pasos, piernas colgando en la tirolesa y arnés que sigue la cintura. La réplica de la consola muestra el mismo cuerpo. La tesis no tiene ningún avatar. Lugar sugerido: 3.3.1 y 3.3.2, y una línea en 1.4. En `NOTAS-PARA-LA-TESIS.md`, Parte 11, hay un párrafo propuesto.
- **Observaciones durante la sesión**: cada nota es un evento con su tiempo. Va como requisito funcional y en RF-13.
- **Tipos de evento del CSV**: Sesión, Entorno, Ajuste, Recorrido, SUDS, Emergencia, Conexión, Refuerzo y Observación. Separador `;`.
- **Escala SUDs con descripción por valor** (once fichas, sin tramos marcados), en 2.1.6 y 3.3.2. Indicar que las descripciones son propias y no están validadas.
- **Felicitación** (manual y automática), como requisito, si se mantiene.
- **Interpolación de la réplica** (0,1 s de retraso), en 3.3.1, y su relación con el criterio de 100 ms.
- **Pérdida de enlace**: tras 1 s sin la consola, el visor frena al paciente en 0,8 s como máximo. Está en la Tabla 2.2, pero no en C12, C13 ni en el planteamiento.
- **Audio**: los efectos y que todo es sintético.
- **Iluminación mixta**, con el motivo: lo que se mueve no se puede hornear.
- **Tabla de versiones**: Unity 6000.3.23f1, URP 17.3.0, OpenXR 1.16.1, Meta XR Core 205.0.0, Meta XR Audio 85.0.0, Input System 1.20.0, Splines 2.9.1, Test Framework 1.6.0 y Blender 5.3.
- **Constructor de escenas** (`ConstructorVRET`): arma los entornos, coloca los modelos y hornea desde el menú VRET.
- **TCP en 2.1.10**: falta decir para qué se usa en el prototipo, como sí se hace con UDP.
- **2.1.8**: la consola reconstruye la vista del paciente sin transmitir video.
- **Segunda entrevista** (psicólogo TCC, 19/11/2026) y los cambios que produjo, en 3.2.2 y en el capítulo 4.
- **Uso de asistentes de IA**, en 4.5.
- **Triángulos**: rueda, unos 51.700; el avatar (personaje del equipo) suma unos 18.000 en cada entorno. Es un cálculo del modelo, no una medición.

En el prototipo (si se quiere que el texto actual sea cierto):

- Pedir el SUDs al llegar a cada parada (hoy es libre).
- Inicio de sesión del terapeuta (RF-12).
- Listas de verificación (RNF-12, RCI-07).
- Identificador propio del build de Windows.

## 6. Decisiones del autor

1. Felicitación: mantenerla y cambiar C10, RCI-07 y 1.6, o quitarla.
2. Retraso de 0,1 s de la réplica frente al criterio de 100 ms: aclarar si el criterio aplica al visor (no cambia) o a lo que ve el terapeuta.
3. Prueba piloto con bomberos: ¿se hizo?
4. Cómo contar el pipeline de modelos (corregido en el Word lo que era falso; queda a criterio del autor si ampliarlo).
5. Duración de la sesión para RNF-04 y la Tabla 3.18, y el número de órdenes de la prueba de latencia.
6. Barandas y altura en E2 y E3: el texto dice "sin contención", pero el prototipo permite barandas y cambiar la altura en ambos.
7. Validación con un solo experto: porcentaje de acuerdo en lugar de I-CVI.
8. Mantener o retirar RF-12 (inicio de sesión).

## 7. Capítulo 4: qué escribir

- **4.1 Verificación técnica**:
  - Las 20 pruebas PlayMode pasan (lógica de la sesión y la red, interpolación, datos de la consola, interfaz, felicitación y avatar). Aclarar que corren en el computador, sin el visor ni una red real.
  - Pendiente de medir en el Quest 2: 72 FPS por entorno (OVR Metrics Tool), cuadros atrasados, latencia orden-efecto, pérdida de conexión y detención en el visor real, y la estabilidad de la red durante una sesión.
  - Los triángulos son cálculos del modelo.
- **4.2 Validación**:
  - Entrevista con un psicólogo TCC (19/11/2026): un solo experto, porcentaje de acuerdo.
  - Prioridad de rediseño en los recorridos predefinidos y la escala SUDs (adecuación 2).
  - Implementados: puntos 2, 3, 8, 9 y 10. No implementados: 1 y 7. No se repitió la valoración tras los cambios.
  - Piloto de bomberos, psicólogos y participantes (SUS, IPQ, SSQ): solo si hay datos.
- **4.3 Conclusiones**: relacionar cada objetivo de 1.5.2 con lo verificado, sin afirmar lo que no se ha medido (72 FPS, 100 ms).
- **4.4 Trabajos futuros**:
  - Audio espacial (el paquete ya está instalado).
  - Autonomía del paciente (punto 7) y revisión del edificio (punto 1).
  - Validar las descripciones SUDs con la asesora.
  - Mostrar el tiempo frente al estímulo (parte B de la entrevista).
  - Probar el avatar con personas de proporciones distintas.
  - Inicio de sesión (RF-12).
- **4.5 Declaración de uso de IA**: uso de asistentes de IA en el código, los scripts de modelos y sonidos, y la documentación; qué revisó el equipo.

## 8. Lo que sí coincide

- Quest 2 autónomo y 72 Hz como objetivo.
- TCP en el puerto 47800 para todo y UDP en el 47801 solo para el anuncio.
- Ping cada 0,25 s, estado a 20 Hz, pérdida a 1 s y frenado en 0,8 s.
- Unity 6000.3.23f1, URP, OpenXR, Vulkan y Single Pass Instanced.
- Cuatro ensamblados y Git LFS.
- Tabla 3.17: Vulkan con GLES3 de respaldo, IL2CPP ARM64, API 32 y 34, `com.PDG.vret`.
- Contrastes calculados de la Tabla 3.13 (salvo los dos colores que no existen).
- Las cinco resoluciones de las capturas.
- Que todas las referencias estén citadas.
- La versión de OpenXR en la [63] (1.16).
