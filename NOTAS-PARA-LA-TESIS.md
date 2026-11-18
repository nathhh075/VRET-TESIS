# Notas para la tesis: diferencias entre el texto y la implementación

Este archivo compara el texto de la tesis (PDF de 73 páginas, extraído a texto) con lo que hace el proyecto de software en su estado actual. Reúne los cambios que el autor debe hacer en el documento.

Reglas de lectura:

- Cuando la tesis y la implementación difieren, se toma la implementación como correcta.
- Las páginas son las del PDF (numeración impresa en el encabezado).
- El PDF se leyó como texto extraído. Las tablas salieron desalineadas. Donde una lectura de tabla es dudosa, se avisa.
- Los textos de reemplazo están en registro académico y listos para pegar. Las explicaciones al autor van en frases cortas.
- Nada de lo que está marcado como "no verificado" se midió o validó. Ver la lista al final del archivo.

---

## Parte 1. UDP y TCP

### Resumen del cambio

La implementación usa una sola conexión TCP (puerto 47800) para todo lo que viaja entre consola y visor. UDP se usa solo para el anuncio del visor en la red local (difusión, puerto 47801, una vez por segundo, siempre, también con consola conectada).

Lo que la tesis dice hoy y ya no es cierto:

- La pose viaja por UDP. Ahora viaja por TCP dentro del mensaje de estado.
- Hay dos canales para los mensajes de trabajo. Ahora hay uno.
- Existe un mensaje de "confirmación de estado" aparte. Ahora el estado periódico cumple esa función.
- Hay un número de secuencia en la pose. No existe, porque TCP ya entrega en orden.
- La señal de presencia va por UDP a 72 Hz. Ahora es un ping por TCP a 4 Hz (cada 0,25 s).
- Las órdenes llevan marca de tiempo. Solo la lleva el ping.
- El anuncio del visor se envía "mientras no hay consola conectada". Ahora se envía siempre.

### Justificación breve de por qué todo va por TCP (para usar en la tesis)

1. La pérdida de una orden es inaceptable. Detener el recorrido o activar la pausa de emergencia no puede depender de que un datagrama llegue.
2. El estado periódico trae pocos valores. A 20 Hz no compromete los 72 Hz de renderizado del visor.
3. En una red local dedicada (decisión ya tomada en R2 y RNF-04) la retransmisión de TCP es rara, así que su costo en latencia es bajo.
4. Un solo canal simplifica la reconexión: hay una sola conexión que abrir, vigilar y restablecer.

### Limitación honesta (para usar en la tesis)

Con una red de mala calidad, TCP retiene los mensajes siguientes hasta reenviar el que se perdió. La vista del terapeuta puede congelarse un instante. Un canal UDP exclusivo para la pose, como el que describía el diseño inicial, queda como trabajo futuro.

### Pasajes a corregir

#### 1.1 Página 16, sección 1.4, párrafo "El modelo técnico..."

Dice hoy: "comunicado con un computador de escritorio mediante un protocolo de mensajería de baja latencia sobre red local."

Es correcto pero impreciso. Reemplazo:

> El visor en ejecución autónoma se comunica con un computador de escritorio mediante una conexión TCP sobre red local, por la cual circulan mensajes de texto en formato JSON, uno por línea.

#### 1.2 Página 21, sección 2.1.9, "Protocolos UDP"

Dice hoy: "Por ello resulta adecuado para datos que se renuevan de forma continua, como la pose de la cabeza en este prototipo."

Reemplazo de la última oración:

> Por ello resulta adecuado para datos que se renuevan de forma continua y cuya pérdida ocasional es tolerable. En este prototipo se emplea únicamente para el anuncio periódico del visor en la red local, mediante difusión, que permite a la consola descubrirlo sin que el operador conozca su dirección. La pose de la cabeza no viaja por este protocolo, sino por la conexión TCP descrita en la sección 3.3.1.

#### 1.3 Páginas 21 y 22, sección 2.1.10, "Protocolo TCP"

Dice hoy: "TCP numera los datos para facilitar la detección de información perdida, volviéndola a enviar ordenadamente esperando un aviso de recibido [31]."

La definición es correcta. Añadir al final del apartado (página 22, después de "[31]."):

> En el prototipo, este protocolo transporta la totalidad de las órdenes de la consola y del estado del visor, dado que garantiza la entrega y el orden de los mensajes sin que la aplicación deba numerarlos ni reenviarlos.

#### 1.4 Página 44, nota posterior a la Tabla 3.9

Dice hoy: "La elección entre UDP [30] y TCP [31] para cumplir RNF-02 y RNF-08 se justifica en la sección 3.3.1."

Reemplazo:

> La elección de TCP [31] como protocolo de la comunicación entre consola y visor, y el uso de UDP [30] solo para el anuncio del visor, se justifican en la sección 3.3.1 y responden a RNF-02 y RNF-08.

#### 1.5 Página 47, sección 3.3.1, párrafo inicial

Dice hoy: "lo único que circula por la red son mensajes con órdenes, confirmaciones de estado y la pose (posición y orientación) de la cabeza del paciente"

Reemplazo:

> lo único que circula por la red son mensajes con las órdenes del operador, el estado del visor (que incluye la pose, es decir, la posición y la orientación de la cabeza del paciente) y la señal de presencia de la consola.

#### 1.6 Página 48, sección 3.3.1, párrafo "El visor actúa como fuente de verdad..."

Dice hoy: "Si una orden se pierde o llega tarde, la pantalla del terapeuta no indica algo distinto de lo que ocurre dentro del visor."

Con TCP las órdenes no se pierden. Reemplazo:

> Como la consola muestra el estado que el visor informa 20 veces por segundo, la pantalla del terapeuta no indica algo distinto de lo que ocurre dentro del visor, aun cuando una orden tarde en aplicarse.

#### 1.7 Páginas 48 y 49, Figura 3.2 y su pie

Dice hoy (p. 49): "La línea discontinua indica el canal UDP; las flechas que parten del proyecto de Unity indican los dos destinos de compilación."

No se puede ver la figura en el texto extraído. El autor debe rehacerla así:

- Una conexión TCP bidireccional entre consola y visor. Etiqueta: "TCP, puerto 47800". Hacia el visor: órdenes y ping (4 Hz). Hacia la consola: estado (20 Hz, incluye la pose) y respuesta al ping.
- Una línea discontinua solo para el anuncio del visor: "UDP por difusión, puerto 47801, 1 vez por segundo", del visor a la red local.
- Quitar la flecha UDP de la pose.

Pie de figura y texto de apoyo:

> La línea continua indica la conexión TCP, por la que viajan las órdenes de la consola y el estado del visor; la línea discontinua indica el anuncio UDP del visor en la red local; las flechas que parten del proyecto de Unity indican los dos destinos de compilación.

#### 1.8 Página 49, lista de módulos del visor, ítem 4

Dice hoy: "4. Módulo de red: Recibe órdenes, devuelve la confirmación de estado y transmite la pose"

Reemplazo:

> 4. Módulo de red: Recibe las órdenes y el ping de la consola, informa el estado completo del visor 20 veces por segundo (incluida la pose) y anuncia su presencia en la red local.

#### 1.9 Página 49, párrafo "La vista replicada..."

Dice hoy: "El visor envía solo unos pocos valores por paquete, lo que preserva los 72 Hz"

Reemplazo:

> El visor envía su estado 20 veces por segundo, con unos pocos valores por mensaje: entorno, indicador de transición, emergencia, posición y rotación de la cabeza, altura, barandas, transparencia, estado del movimiento, distancia recorrida y longitud de la ruta, velocidad de crucero, última parada, parada destino y fotogramas por segundo. Esta frecuencia, inferior a la del visor, no compromete los 72 Hz.

Nota para el autor: "lo que preserva los 72 Hz" es una afirmación de diseño. No se midió en el Meta Quest 2. Si se mantiene, cita la medición cuando exista (ver RNF-03).

El mismo párrafo dice que la imagen es "monoscópica": es correcto. Se puede añadir la resolución: la consola dibuja una cámara monoscópica de 1280 x 720 con la pose recibida.

#### 1.10 Página 50, sección 3.3.1, párrafo "Comunicación entre consola y visor"

Dice hoy: "Los mensajes se reparten entre dos canales según su exigencia. Las órdenes y confirmaciones viajan por TCP... La pose viaja por UDP [30]..."

Reemplazar el párrafo completo por:

> Comunicación entre consola y visor: Toda la comunicación de trabajo viaja por una única conexión TCP [31] (puerto 47800), en la que cada mensaje es un objeto JSON en una línea. TCP garantiza la entrega y el orden de los mensajes, condición necesaria porque la pérdida de una orden como detener el recorrido resulta inaceptable. Del visor a la consola circula un mensaje de estado completo 20 veces por segundo, que contiene la pose de la cabeza y los demás valores que la consola necesita para mostrar lo que ocurre en el visor; por ello no se requiere un mensaje de confirmación aparte ni un número de secuencia. El estado periódico trae pocos valores, de modo que a esa frecuencia no compromete los 72 Hz del visor, y en una red local dedicada la retransmisión de TCP es poco frecuente. Un solo canal, además, simplifica la reconexión. UDP [30] se usa únicamente para el anuncio del visor en la red local, que se envía por difusión (puerto 47801) una vez por segundo; la consola lo escucha y se conecta sola, y la conexión manual por dirección IP queda como respaldo. Los mensajes se resumen en la Tabla 3.12.
>
> Como limitación, ante una red de mala calidad TCP retiene los mensajes siguientes hasta reenviar el perdido, de modo que la vista del terapeuta puede congelarse un instante. Un canal UDP para la pose queda como trabajo futuro.

#### 1.11 Páginas 50 y 51, Tabla 3.12 "Mensajes entre la consola y el visor"

Lectura dudosa. En el texto extraído la columna "Canal" y la columna "Momentos de envío" de las últimas tres filas están mezcladas. Se leen estas filas: Anuncio del visor (UDP por difusión), Cambio de parámetro (TCP), Control de desplazamiento (TCP), Pausa de emergencia (TCP), Cambio de entorno (TCP), Confirmación de estado (TCP, "Después de aplicar cada orden y al reconectar"), Señal de presencia (UDP, "A frecuencia fija de 72 Hz") y Pose y avance (UDP, "De forma periódica", con "número de secuencia"). La asignación de UDP a "Pose y avance" se confirma con el texto de la página 50.

Tabla completa corregida (pegar en lugar de la actual, con el título "Tabla 3.12. Mensajes entre la consola y el visor."):

| Mensaje | Dirección | Canal | Momentos de envío | Contenido |
|---|---|---|---|---|
| Anuncio del visor | Visor a red local | UDP por difusión (puerto 47801) | Una vez por segundo, siempre, también con una consola conectada | Prefijo de identificación, nombre del visor y puerto TCP. La dirección la toma la consola del propio datagrama |
| Cambio de parámetro | Consola a visor | TCP (puerto 47800) | Al accionar un control o elegir un peldaño | Parámetro (altura, barandas o transparencia) y valor nuevo |
| Control de desplazamiento | Consola a visor | TCP | Al avanzar, pausar, reanudar, ir a una parada, regresar, cambiar la velocidad o calibrar | Acción y, según el caso, parada de destino o velocidad |
| Pausa de emergencia | Consola a visor | TCP | Al pulsar el botón o la barra espaciadora | Orden de pausa de emergencia |
| Cambio de entorno | Consola a visor | TCP | Al elegir un peldaño de la jerarquía (cada peldaño pertenece a uno de los tres entornos) | Nombre del entorno solicitado |
| Ping (señal de presencia) | Consola a visor | TCP | A 4 Hz (cada 0,25 s), desde un hilo propio de la consola | Marca de tiempo |
| Respuesta al ping | Visor a consola | TCP | Después de cada ping | Respuesta que permite medir la latencia de ida y vuelta, que la consola muestra |
| Estado del visor | Visor a consola | TCP | A 20 Hz (20 veces por segundo) | Entorno, transición en curso, emergencia, posición y rotación de la cabeza, altura, barandas, transparencia, estado del movimiento, distancia recorrida y longitud de la ruta, velocidad de crucero, última parada, parada destino y fotogramas por segundo del visor |

Cambios respecto de la tabla actual, para que el autor los revise:

- Se quitan las marcas de tiempo de las órdenes (solo la lleva el ping).
- Las filas "Confirmación de estado" y "Pose y avance" se funden en "Estado del visor". Desaparece el número de secuencia.
- "Señal de presencia" pasa de UDP a 72 Hz a TCP a 4 Hz. Ya no lleva "identificador de la consola".
- Se añade "Respuesta al ping".
- "Cambio de entorno": la consola lo envía al elegir un peldaño. A la zona de calma se llega con la pausa de emergencia, no con este mensaje. Comprobado en el código.
- La fila "Cambio de parámetro" conserva "o elegir un peldaño": al elegirlo, la consola envía el cambio de entorno y después la altura, las barandas y la transparencia de ese peldaño. Comprobado en el código.
- El anuncio es el texto "VRET-VISOR|nombre|puerto". No lleva la dirección: la consola usa la del remitente. Comprobado en el código.

#### 1.12 Página 51, párrafo "Dos aspectos complementan la tabla..."

Dice hoy: "La pausa de emergencia comparte el canal TCP, pero el visor la procesa con prioridad sobre cualquier otra orden."

Hoy no hay cola de prioridad. Reemplazo del párrafo completo:

> Dos aspectos complementan la tabla. La pausa de emergencia viaja por la misma conexión TCP y el visor la atiende en el orden de llegada, en el mismo fotograma en que la lee; no existe una cola de prioridad. Detiene el recorrido de inmediato y lleva al paciente a la zona de calma con un fundido a negro de 0,2 s. Ante una pérdida de conexión, el visor, tras 1 s sin recibir nada de la consola, deja de enviar estado y frena al paciente en 0,8 s como máximo, de modo que queda detenido en menos de 2 s desde la pérdida. Conserva el entorno, los parámetros vigentes y el destino, pues un cambio brusco podría resultar más ansiógeno que la propia interrupción. La consola indica la desconexión y, al restablecerse el enlace, adopta el estado que informa el visor; a partir de ese momento el operador puede reanudar el recorrido.

Nota: el original dice que la consola adopta el estado "antes de aceptar nuevas órdenes". La lista de hechos no dice que haya un bloqueo de órdenes. Se eliminó esa condición. Si existe en el código, restituirla.

---

## Parte 2. Otros cambios en el texto

Orden por página. Cada ítem indica qué dice la tesis y qué poner. Donde la tesis ya coincide con la implementación no se lista.

### P2-01. Página 16, sección 1.4, descripción de E2

Dice: "una rueda de la fortuna en un parque de diversiones, cuya cabina asciende a velocidad constante y se detiene a la altura que defina el terapeuta."

Precisar. Reemplazo:

> El segundo (E2) es una rueda de la fortuna de 40 m de diámetro, con 16 cabinas abiertas con techo, en la que el paciente va dentro de su cabina. La rueda gira con la cabina y todas las cabinas cuelgan niveladas. La cabina se detiene en el punto del giro que defina el terapeuta, entre 1 m (embarque) y 41 m (cima) de altura, a una velocidad de crucero de 1,2 m/s ajustable entre 0,2 y 3 m/s, con aceleración y frenado de 0,5 m/s².

"En un parque de diversiones": la lista de hechos no describe un parque. Ver P2-27.

### P2-02. Página 16, sección 1.4, descripción de E3

Dice: "sin estructuras de contención a su alrededor"

Es cierto por defecto, pero la implementación permite añadir barandas a las plataformas. Ver Parte 4, punto 2. Mientras el autor decide, reemplazar por:

> sin estructuras de contención a su alrededor en su configuración inicial

### P2-03. Página 16, sección 1.4, flujo de activos

Dice: "El flujo de trabajo de activos parte de Blender, con exportación en glTF 2.0 para geometría y materiales de renderizado basado en física [19], y en FBX en caso tal de ser requerido..."

La implementación exporta solo FBX, en metros, desde un script de Python que corre en Blender 5.3 sin interfaz. Reemplazo:

> El flujo de trabajo de activos parte de Blender 5.3: los modelos de la rueda de la fortuna, la tirolesa y la zona de calma se generan mediante un script de Python ejecutado sin interfaz y se exportan en FBX, en metros.

La referencia [19] (glTF 2.0) deja de usarse en este punto. Revisar si se conserva en otros.

### P2-04. Páginas 16 y 17, sección 1.4, iluminación

Dice: "La iluminación se precalcula mediante mapas de luz horneados, procedimiento que traslada el costo de la simulación lumínica al tiempo de compilación..."

La iluminación no está horneada. Reemplazo:

> La iluminación se resuelve en tiempo real con una luz direccional con sombras suaves y luz ambiental de tres tonos. Su costo se controla limitando la complejidad de cada escena.

Nota: esto no está verificado en el visor. Ver Parte 4, punto 4. Si el autor decide hornear la luz, este cambio no aplica.

### P2-05. Página 17, sección 1.5.2, objetivos específicos

Dice: "con una tasa sostenida de 72 cuadros por segundo en el visor y sin cuadros atrasados" y "pruebas de rendimiento instrumentado sobre el dispositivo, evaluación de usabilidad ... seis profesionales ... quince participantes".

No hay cambio de texto si son objetivos. Aviso: no se ha medido nada en el Meta Quest 2 ni se han hecho pruebas con psicólogos o participantes. El capítulo 4 no puede afirmar cumplimiento hasta tenerlas.

### P2-06. Página 19, sección 1.6, restricción de entorno

Dice: "No se contempla la generación procedural de escenarios, la variación climática dinámica ni la incorporación de entornos adicionales"

Sigue siendo cierto en tiempo de ejecución, pero la generación por script puede leerse como procedural. Añadir aclaración:

> No se contempla la generación procedural de escenarios en tiempo de ejecución: los modelos se producen en la etapa de desarrollo mediante un script de Python en Blender y se incorporan como archivos fijos.

### P2-07. Página 19, sección 1.6, activos preexistentes

Dice: "el resto del entorno se construye a partir de activos preexistentes, para no comprometer el presupuesto de renderizado"

Contradice la implementación. La rueda, la tirolesa y la zona de calma son modelos propios completos, generados por script. E1 sigue en cajas provisionales. Reemplazo:

> El desarrollo de mayor complejidad se concentra en el estímulo central de cada entorno. Los modelos de la rueda de la fortuna, la tirolesa y la zona de calma son de elaboración propia y de bajo número de triángulos (aproximadamente 18.000 la rueda, 11.500 la tirolesa y 16.600 la zona de calma); el edificio del primer entorno permanece en geometría provisional.

Las cifras de triángulos son cálculos del modelo, no mediciones en el visor. La rueda desglosa así: rotor 6.652, soporte 1.516, 16 cabinas de 632 cada una.

Este cambio arrastra a Tabla 3.15 (P2-26), RCI-08 (P2-19) y p. 57 (P2-24).

### P2-08. Página 25, Tabla 2.2 (lectura dudosa)

Fila de Compatibilidad / Fiabilidad: "Optimización y rendimiento de las escenas y la transmisión de datos" y "Estado seguro al perder conexión y aviso de detección del visor integrado en la consola". Coinciden con la implementación. Sin cambio. La tabla salió muy desalineada: confirmar en el PDF original qué fila acompaña a cada característica.

### P2-09. Páginas 28 y 29, Tabla 3.1 (lectura dudosa en columnas)

Las filas se leen bien por identificador. Cambios:

- C03: criterio "Iluminación prehorneada; 72 FPS promedio y sin cuadros atrasados". Cambiar "prehorneada" por "en tiempo real" (ver P2-04).
- C05: "Reflejo de comandos en menos de 100 ms". Sin cambio de texto. No medido.
- C09 "Audio espacial", Could: la implementación incluye cuatro bucles ambientales sin espacializar (ver P2-23). Renombrar la característica a "Audio ambiental" y decidir qué pasa con "espacial" (Parte 4, punto 5).
- C13: criterio "Ante 1 s sin señal de la consola, el visor frena de forma gradual y conserva los parámetros". Coincide. Añadir: "queda detenido en menos de 2 s desde la pérdida".
- C14: "velocidad por tramo, retroceso, recalibración y zona de descanso". La implementación tiene una velocidad de crucero ajustable (0,2 a 3 m/s), no una velocidad por tramo. Reemplazar "velocidad por tramo" por "velocidad de crucero". Verificar en el código si existe ajuste por tramo.
- C15: "El registro se exporta en CSV a una carpeta local, sin nombre ni documento del paciente". Añadir que se guarda también la edad del paciente (ver P2-18).

### P2-10. Página 31, Tabla 3.3, fila de equipo de desarrollo

Dice: "montaje de entornos e iluminación prehorneada". Cambiar a "montaje de entornos e iluminación en tiempo real". Lectura de la fila razonablemente clara.

### P2-11. Página 33, sección 3.1.2, fase de planificación

Dice: "72 Hz sostenidos e iluminación prehorneada" como límites técnicos.

Quitar "iluminación prehorneada" y dejar "72 Hz sostenidos y presupuesto de triángulos por escena".

También dice: "Unity 6000.3.23f1 con URP, OpenXR y renderizado Single Pass Instanced sobre Vulkan, y Blender para el modelado." Coincide. Se pueden completar las versiones:

> Unity 6000.3.23f1 con URP 17.3.0, el complemento OpenXR 1.16.1, Meta XR Core SDK 205.0.0, Meta XR Audio SDK 85.0.0, Input System 1.20.0 y Splines 2.9.1, y Blender 5.3 para el modelado.

Single Pass Instanced y Vulkan: la lista de hechos no los confirma ni los desmiente. Verificar en la configuración del proyecto.

### P2-12. Página 33, sección 3.1.2, pipeline de producción (lista de seis pasos)

Dice: "2. Reducción de geometría y niveles de detalle (LOD)... 3. Desplegado UV, texturizado y horneado de mapas. 4. Exportación en glTF 2.0 o FBX. 5. Importación en Unity, configuración de materiales URP y horneado de iluminación."

La implementación no hace LOD (no hay dato), no hornea mapas ni iluminación, y exporta solo FBX. Reemplazo de la lista:

> 1. Modelado en Blender mediante un script de Python que se ejecuta sin interfaz, a partir de referencias visuales de cada entorno.
> 2. Control del número de triángulos por escena, ajustado a la capacidad del dispositivo.
> 3. Generación de cinco texturas repetibles de 512 px con ruido periódico, usadas solo en la zona de calma; el resto de los modelos usa colores planos.
> 4. Exportación en FBX, en metros.
> 5. Importación en Unity y configuración de materiales URP; la iluminación se resuelve en tiempo real.
> 6. Verificación del rendimiento antes de integrar la escena a la rama principal: triángulos y draw calls con el módulo Rendering de Unity Profiler, y tasa de cuadros con OVR Metrics Tool.

El paso 6 es el plan, no un resultado. No se ha hecho en el visor.

### P2-13. Página 33, sección 3.1.2, montaña rusa

Dice: "se descartó una montaña rusa como segundo entorno... y se reemplazó por una rueda de la fortuna."

Coincide con la implementación. La montaña rusa se eliminó del código. Sin cambio. Se repite en la página 38 (sección 3.2.2, "el reemplazo de la montaña rusa por la rueda de la fortuna"), también correcta. No hay otras menciones de la montaña rusa en el texto. Tampoco hay mención de los modos de rotación del paciente, que también se eliminaron.

### P2-14. Página 34, sección 3.1.2, "la iluminación se hornea porque..."

Dice: "la iluminación se hornea porque calcularla en tiempo real resulta una tarea costosa para el procesador del dispositivo objetivo."

Eliminar la oración o convertirla en riesgo asumido. Reemplazo:

> La iluminación se resuelve en tiempo real con una sola luz direccional, decisión que se verificará en el visor frente al presupuesto de 72 Hz.

### P2-15. Página 34, Tabla 3.5, riesgos

- R1: mitigación "iluminación prehorneada". Quitar.
- R3: mitigación "Registro de marcas de tiempo en la consola y en el visor". En la implementación, solo el ping lleva marca de tiempo. La latencia de ida y vuelta se mide con el ping y la consola la muestra. Reemplazo: "Medición de la latencia de ida y vuelta con el ping, que la consola muestra, y registro en cada compilación desde I3". Lectura de tabla razonablemente clara.
- R6: "Mantener Unity 6000.3.23f1 y las versiones de paquetes". Coincide.

### P2-16. Página 41, Tabla 3.8, requisitos funcionales (lectura dudosa)

En esta tabla las columnas Prioridad, Característica y Origen salieron desalineadas de las filas. Se leyeron los textos de requisito en orden y se numeraron RF-01 a RF-18. Revisar contra el PDF original antes de aplicar.

- RF-10 (registro de SUDs): "en cada punto de parada, con marca de tiempo, escenario y parámetros activos". La implementación guarda marca de tiempo, entorno y peldaño. Reemplazo: "con marca de tiempo, entorno y peldaño de la jerarquía". Verificar si se restringe a puntos de parada.
- RF-09 (pérdida de señal): coincide. Añadir "queda detenido en menos de 2 s desde la pérdida".
- RF-12 ("El terapeuta accede a la consola mediante un registro personal", Could): la lista de hechos no menciona ningún inicio de sesión del terapeuta. Verificar si existe. Si no, dejarlo como no implementado.
- RF-14: "El operador ajusta la velocidad". Añadir el rango: 0,2 a 3 m/s, por defecto 1,2 m/s.
- RF-18 (pacientes por código, sin nombre ni documento): añadir que el registro de paciente guarda código y edad (ver P2-18).

### P2-17. Página 43, Tabla 3.9, RNF-08 y RNF-09 (lectura dudosa)

- RNF-08: "Ningún comando del operador se pierde ni se aplica dos veces; 100 % de coincidencia entre comandos enviados y aplicados; Registro de comandos en consola". Con TCP no hay pérdida ni duplicación en el canal. El registro de la consola guarda eventos de tipo Ajuste, Recorrido, Entorno y Emergencia, pero la lista de hechos no dice que registre cada comando enviado y su aplicación. Verificar que el instrumento exista como está redactado.
- RNF-09: "Ningún nombre ni número de documento en los archivos". Coincide (código y edad).
- RNF-02 (p. 42) y fila de la Tabla 3.11 (p. 46): instrumento "Marcas de tiempo en consola y visor". Cambiar por "Latencia de ida y vuelta medida con el ping (la consola la muestra) y marcas de tiempo del registro". No está medido todavía.
- RNF-04 (p. 42): la métrica dice "sesión completa de X min". Es un valor sin completar. Fijarlo o dejar claro que es provisional.

### P2-18. Páginas 41 y 49, datos que se registran

Texto de la tesis (p. 41 y p. 49): registros "identificados por código del paciente", exportados en CSV a una carpeta local.

La implementación fija estos datos. Añadir donde convenga (ver Parte 3):

- Pacientes: solo código y edad (sin nombre ni documento), en un archivo JSON local, con número de sesiones, peldaño máximo y fecha de la última sesión. El código admite letras, números, guion y guion bajo, hasta 20 caracteres.
- SUDs de 0 a 100 en pasos de 10 (once fichas), con marca de tiempo, entorno y peldaño.
- La edad se almacena. La tesis dice "sin nombre ni documento", que sigue siendo cierto, pero el autor debe decidir si la edad exige mencionarse en la sección de datos de salud y en la Ley 1581.

### P2-19. Páginas 44 y 45, Tabla 3.10, requisitos de contenido interactivo (lectura dudosa)

La Tabla 3.10 salió con filas mezcladas. Se leyeron RCI-01 a RCI-09 por el texto de requisito.

- RCI-01 (E1): "estructura edificada con ventanas amplias, balcones y bordes definidos". E1 es geometría provisional (cajas). Altura de 0 a 40 m, cambia de forma gradual a 1,5 m/s, con barandas y transparencia del piso del balcón y paradas Interior, Puerta del balcón y Borde del balcón. Añadir paradas y rango.
- RCI-02 (E2): añadir rango de alturas 1 a 41 m y paradas Embarque, Cima y Descenso.
- RCI-03 (E3): "sin contención alrededor". Ver P2-02 y Parte 4, punto 2. Añadir paradas: Plataforma, Borde del acantilado, Mitad de la tirolesa y Otro lado.
- RCI-08 (detalle concentrado, "el resto se construye con activos preexistentes y los modelos provisionales de las pruebas se sustituyen en la versión final"): cambiar según P2-07. Solo E1 sigue provisional.
- RCI-09 (audio espacial, Could): ver P2-23.

### P2-20. Página 46 y 47, Tabla 3.11 (lectura dudosa)

La tabla salió con celdas desordenadas. Fila a fila:

- Fila "Confiar en el sistema ante fallas técnicas", parámetro "Respuesta ante una desconexión y comandos perdidos o duplicados", umbral "Pérdida detectada a 1 s, frenado iniciado de inmediato y detención completa en menos de 2 s desde la pérdida; 0 comandos perdidos", instrumento "Prueba de desconexión con registro del visor, 10 repeticiones por escenario, I3". El diseño coincide con la implementación. Lo verificado hasta hoy es una prueba automática en el editor de Unity en un PC (ver Parte 3) y no las diez repeticiones por escenario en el visor. No redactar como cumplido.
- Fila "Modificar la intensidad sin demoras perceptibles" (menos de 100 ms): sin medir.
- Fila "Atribuir el malestar a la altura y no al cibermareo" (72 FPS, 0 cuadros atrasados, SSQ): sin medir.
- Fila "Proteger los datos de salud del paciente" (ningún nombre ni documento): coincide.

### P2-21. Página 47, sección 3.3.1, descripción de Android

Dice: "Para el visor se genera un paquete Android (APK) con OpenXR, Vulkan y renderizado Single Pass Instanced; para la consola, se genera un ejecutable de Windows". Coincide con los dos destinos del proyecto (Android y Windows). Vulkan y Single Pass Instanced: ver P2-11.

### P2-22. Página 49, sección 3.3.1, Meta Quest 2 y consola

- "El Meta Quest 2 integra un Snapdragon XR2, 6GB de memoria y una pantalla LCD de 1832x1920 píxeles por ojo [62]". La lista de hechos no trata este dato. Sin cambio.
- "Consola: La consola organiza la operación en tres vistas... la pausa de emergencia permanece siempre visible, activándose también con la barra espaciadora." Coincide. Añadir: "El menú incluye la opción Cerrar aplicación; si hay una sesión en curso, esta se finaliza y se guarda".
- "El visor se detecta automáticamente en la red local, con conexión manual como respaldo." Coincide. Precisar: la conexión manual es por dirección IP.
- "Los registros ... se exportan en CSV a una carpeta local". Precisar el formato (ver Parte 3, formato del CSV). Si el archivo no se puede escribir, la consola avisa y permite reintentar.

### P2-23. Página 58, sección 3.3.2, "Pipeline de audio"

Es el cambio más grande del apartado. Dice hoy: "El audio espacial tiene prioridad Could... Lo que sigue es, por tanto, el criterio y el flujo previstos, no un componente comprometido. El paquete Meta XR Audio se mantiene instalado..."

La implementación ya incluye sonido ambiental, pero no espacial. Detalles de los hechos:

- Cuatro bucles ambientales sintéticos (mono, 32 kHz, 24 s), uno por entorno, sin espacializar.
- Solo suenan en el visor y se atenúan durante los cambios de entorno.
- Zona de calma: brisa y trinos de pájaros. Edificio: rumor lejano de ciudad y viento leve. Rueda: viento moderado. Acantilado: viento fuerte y racheado.
- No hay voces ni música.
- Meta XR Audio SDK 85.0.0 está instalado.
- Los sonidos no se han validado al oído.

Reemplazo del apartado "Pipeline de audio":

> Pipeline de audio. El prototipo incluye cuatro bucles ambientales sintéticos, uno por entorno, de 24 s de duración, en mono a 32 kHz y sin espacialización. Solo suenan en el visor y se atenúan durante los cambios de entorno. La zona de calma reproduce brisa y trinos de pájaros; el edificio, un rumor lejano de ciudad y viento leve; la rueda de la fortuna, viento moderado; y el acantilado, viento fuerte y racheado. Por la restricción narrativa de la sección 1.6 no se emplean música ni voces. Los sonidos se generaron de forma sintética y no se obtuvieron de bibliotecas externas. Su validación auditiva y el ajuste de niveles con la asesora clínica están pendientes. El paquete Meta XR Audio SDK 85.0.0 permanece instalado para una eventual espacialización de fuentes puntuales, que queda como trabajo futuro.

Cambios que esto arrastra:

- Página 58: sacar del texto "el mecanismo de la rueda o la polea sobre el cable" como sonidos admitidos. No existen en la implementación.
- Página 58: quitar el flujo de cuatro pasos ("bibliotecas con licencia para uso académico", "inventario de activos", "pista estéreo sin posición", "fuentes puntuales en mono", "medir con OVR Metrics Tool antes y después"). No describen lo que se hizo.
- Página 29, C09, y RCI-09 (p. 45): ver P2-09 y Parte 4.
- La medición de la tasa de cuadros con el audio activo no se ha hecho.

### P2-24. Páginas 56 y 57, sección 3.3.2, "Lenguaje visual de los entornos"

- "Los modelos low poly actuales son provisionales; la versión final usa geometría y texturas más detalladas en los elementos cercanos al paciente." Solo E1 es provisional. Reemplazo: "El modelo del edificio del primer entorno es provisional; los de la rueda de la fortuna, la tirolesa y la zona de calma son los definitivos de esta versión."
- "La ambientación es neutra: escenas diurnas, cielo despejado y una sola dirección de luz solar, sin clima dinámico ni personas o animales en movimiento." La luz direccional única coincide. Los trinos de pájaros en la zona de calma son sonido, no animales visibles. Ver Parte 4, punto 3.
- La tesis no describe la zona de calma. Ver P2-26 y Parte 3.

### P2-25. Página 57, sección 3.3.2, materiales y texturas

Dice: "Los materiales siguen el modelo de renderizado basado en física de metal y rugosidad de glTF 2.0 [19], con sombreadores de URP. Las texturas de objetos de una misma escena se agrupan en atlas cuando es posible..." (continúa en p. 58).

La implementación usa colores planos en la rueda, la tirolesa y el edificio, y cinco texturas repetibles de 512 px (pasto, follaje, corteza, piedra, madera) solo en la zona de calma. No hay dato sobre atlas ni sobre el modelo PBR de glTF. Reemplazo:

> Los materiales son de URP. La rueda de la fortuna, la tirolesa y el edificio usan colores planos. La zona de calma usa cinco texturas repetibles de 512 px (pasto, follaje, corteza, piedra y madera), generadas con ruido periódico.

### P2-26. Página 57, Tabla 3.15 "División del trabajo de arte por entorno" (lectura dudosa)

Las celdas salieron con filas mezcladas. Se lee así: E1 Edificio (estímulo: balcón, ventanas amplias, borde de la losa y fachada inmediata; parametrizables: piso de parada, barandas y transparencia del piso del balcón; resto con activos preexistentes: edificios vecinos, calles, vehículos y vegetación); E2 Rueda de la fortuna (estímulo: cabina, estructura de la rueda y mecanismo de giro; parametrizables: altura de parada y transparencia del piso; resto: parque de diversiones, otras atracciones y terreno); E3 Acantilados y tirolesa (estímulo: borde del primer acantilado, cable, polea y arnés; parametrizables: punto de parada sobre el cable, sin elementos de contención; resto: valle, vegetación, terreno lejano y cielo). Confirmar contra el PDF.

Cambios:

- E1: el estímulo central sigue en cajas provisionales. La columna "Resto del entorno" no tiene respaldo en la lista de hechos. Verificar si hay edificios vecinos, calles y vehículos en la escena.
- E2: añadir como parametrizable "quitar la baranda superior de la cabina". Modelo propio de tamaño fijo con eje a 23,5 m y radio 20 m. Estímulo: doble aro con celosía, radios, soportes en A, andén de embarque con escaleras y motores de fricción. "Parque de diversiones, otras atracciones": no hay respaldo en la lista de hechos.
- E3: parametrizables según la implementación: punto de parada, altura del conjunto (15 a 80 m, inicial 40 m), barandas de las plataformas y transparencia de su piso. Ver Parte 4, punto 2. Estímulo propio: dos acantilados de roca de 120 m de ancho, plataforma de madera en voladizo de 3 m con tablones separados, pórtico de anclaje con tensores, cable de 71,2 m entre pórticos con 3 m de caída y 1,5 m de flecha, polea con arnés. La plataforma de llegada queda 2,67 m más abajo que la de salida. Las columnas "Resto del entorno (activos preexistentes)" no corresponden: valle y terreno son parte del modelo propio. Verificar cuál es el estado real de vegetación y cielo.
- Añadir una cuarta fila: Zona de calma (zona de descanso). Modelo propio. Ver Parte 3.

### P2-27. Página 58, sección 3.3.2, transparencia

Dice: "La transparencia se limita a la superficie de apoyo... por eso los demás vidrios se resuelven con materiales opacos que simulan reflejo. El parámetro de transparencia modifica la opacidad de un único material sin cambiar la geometría".

La lista de hechos no confirma ni contradice estos detalles. Sin cambio, salvo que la transparencia aplica al piso del balcón (E1), al piso de la cabina (E2) y al piso de las plataformas (E3). Verificar los detalles del material.

### P2-28. Página 66, referencia [63]

Dice: "Unity Technologies. «Meta Quest Support». OpenXR Plugin, versión 1.18".

La implementación usa el complemento OpenXR 1.16.1. Hay una diferencia entre la versión citada y la instalada. Citar la documentación de 1.16 o aclarar en el texto que la referencia corresponde a una versión posterior.

### P2-29. Valores que la tesis deja sin especificar y la implementación ya fija

Reunidos para no repetirlos. El autor puede incluirlos en el cuerpo o en el Anexo B.

| Dato | Valor en la implementación | Lugar sugerido |
|---|---|---|
| Puerto TCP de comunicación | 47800 | Sección 3.3.1 |
| Puerto UDP de anuncio | 47801, una vez por segundo | Sección 3.3.1 |
| Formato de mensajes | Un objeto JSON por línea | Sección 3.3.1 |
| Frecuencia del estado | 20 Hz | Sección 3.3.1 |
| Frecuencia del ping | 4 Hz (0,25 s), hilo propio | Sección 3.3.1 |
| Pérdida de enlace | 1 s sin recibir nada, frena en 0,8 s como máximo, detenido en menos de 2 s | Sección 3.3.1 |
| Fundido de cambio de entorno | 0,5 s | Sección 3.3.2 |
| Fundido de emergencia | 0,2 s | Sección 3.3.1 |
| Cámara de la consola | Monoscópica, 1280 x 720 | Sección 3.3.1 |
| Velocidad de crucero | 1,2 m/s por defecto; rango 0,2 a 3 m/s | Sección 3.3.2 |
| Aceleración y frenado (E2) | 0,5 m/s² | Sección 3.3.2 |
| Altura de E1 | 0 a 40 m, cambio gradual a 1,5 m/s | Tabla de entornos |
| Altura de E2 | 1 a 41 m, eje a 23,5 m, radio 20 m, vuelta de unos 125,6 m | Tabla de entornos |
| Altura de E3 | 15 a 80 m, inicial 40 m | Tabla de entornos |

---

## Parte 3. Qué se puede añadir

Datos de la implementación que la tesis no tiene. Cada uno indica dónde cabe.

### Datos para el cuerpo del texto

1. Dimensiones de los entornos (sección 3.3.2, junto a Tabla 3.15 o en una tabla nueva "Parámetros de los entornos").
   - E1: altura de 0 a 40 m, cambio a 1,5 m/s, barandas y transparencia del piso del balcón. Paradas: Interior, Puerta del balcón, Borde del balcón. Geometría provisional.
   - E2: eje a 23,5 m, radio 20 m (40 m de diámetro), 16 cabinas abiertas con techo, doble aro con celosía, radios, soportes en A, andén con escaleras, motores de fricción. Altura de 1 a 41 m. Una vuelta mide unos 125,6 m. Paradas: Embarque, Cima, Descenso. Parámetros: altura de parada, transparencia del piso de la cabina y quitar la baranda superior.
   - E3: dos acantilados de roca de 120 m de ancho, plataforma de madera en voladizo de 3 m con tablones separados, pórtico de anclaje con tensores, cable de 71,2 m entre pórticos con 3 m de caída y 1,5 m de flecha, polea con arnés. La plataforma de llegada queda 2,67 m más abajo. Paradas: Plataforma, Borde del acantilado, Mitad de la tirolesa, Otro lado.

2. Zona de calma (zona de descanso). La tesis la menciona (RF-17, "Gestor de entornos") pero no la describe. Cabe en la sección 3.3.2 y como fila en la Tabla 3.15. Datos: pradera a nivel del suelo, terreno ondulado, plano alrededor del paciente, lomas que cierran el horizonte, 42 árboles de dos tipos, rocas, un banco de madera y un lago, con texturas. Es el inicio de la sesión y el destino de la pausa de emergencia. Unos 16.600 triángulos.

3. Jerarquía de exposición de siete peldaños (sección 3.3.2, junto a Figura 3.5). Son valores de partida para calibrar con profesionales, no valores clínicamente validados.

   | Peldaño | Entorno | Altura | Barandas | Otros |
   |---|---|---|---|---|
   | 1 | Edificio | 6 m | Con barandas | |
   | 2 | Edificio | 12 m | Con barandas | |
   | 3 | Edificio | 12 m | Sin barandas | |
   | 4 | Edificio | 24 m | Sin barandas | Piso de vidrio (transparencia 0,8) |
   | 5 | Rueda | 15 m | Con baranda | |
   | 6 | Rueda | 30 m | Sin baranda | |
   | 7 | Acantilado | 40 m | Sin barandas | |

4. Formato del registro de sesión (sección 3.3.1 o Anexo B, diccionario de datos).
   - Archivo CSV local con nombre `<código>_<aaaa-MM-dd_HH-mm-ss>.csv`, separador punto y coma, UTF-8 con BOM.
   - Columnas: paciente; fecha; tiempo_s; tiempo; tipo; detalle; suds.
   - Tipos de evento: Sesión, Entorno, Ajuste, Recorrido, SUDS, Emergencia, Conexión.
   - Si el archivo no se puede escribir, la consola avisa y permite reintentar.
   - Al cerrar la aplicación con una sesión en curso, la sesión se finaliza y se guarda.

5. Datos de pacientes (sección 3.3.1 o Anexo B): código y edad, archivo JSON local, número de sesiones, peldaño máximo y fecha de la última sesión. Código de letras, números, guion y guion bajo, hasta 20 caracteres.

6. Pruebas automáticas (sección 3.4.2 y 4.1, con la salvedad de que corren en el editor, no en el visor).
   - Una prueba de extremo a extremo hace de consola por TCP contra la escena del visor. Comprueba que la cabina sube a 15 m y se detiene, que el visor frena en menos de 2 s si la consola calla, que un congelamiento de 1,5 s de la consola no frena al paciente, que el visor ignora un entorno de nombre desconocido y que la emergencia lleva a la zona de calma.
   - Ocho pruebas de datos sobre códigos de paciente y nombre del CSV.
   - Se ejecutan en el editor de Unity en un PC, sin visor. No sustituyen las pruebas en el Meta Quest 2.

7. Sonido ambiental. Ver P2-23. Cabe en la sección 3.3.2.

8. Modelos generados por script y exportados en FBX. Ver P2-03 y P2-12. Cabe en 3.1.2 y 3.3.2.

9. Modelo de comportamiento ante fallas (sección 3.3.1): un congelamiento breve de la ventana de la consola no cuenta como pérdida, porque el ping sale de un hilo propio. Si el visor pierde la consola, conserva entorno, parámetros y destino.

10. Medición de latencia: la consola muestra la latencia de ida y vuelta calculada con el ping (sección 3.3.1 o 3.4.2).

11. Versiones de software (sección 3.1.2 o Anexo C). Ver P2-11.

12. Triángulos aproximados por escena: rueda 18.000 (rotor 6.652, soporte 1.516, 16 cabinas de 632), tirolesa 11.500 y zona de calma 16.600. Sección 3.3.2 o 4.1. Son cifras del modelo, no mediciones en el visor.

### Secciones vacías y material que las llena

La tesis no tiene texto en las secciones siguientes. No se redactan aquí.

| Sección | Material del proyecto que sirve |
|---|---|
| Dedicatoria y agradecimientos (p. 3) | Texto de marcador de posición ("Texto de la dedicatoria"). No hay material técnico. |
| Resumen y Abstract (p. 8 y 9) | Marcador de posición. Sirven: objetivo (prototipo VRET para acrofobia con consola de operador y visor autónomo), tres entornos más zona de calma, jerarquía de siete peldaños, una sola conexión TCP, pausa de emergencia, registro CSV, pruebas automáticas. Recordar que no hay medición en el visor ni pruebas con usuarios. |
| Glosario (p. 10) | Solo tiene ADR, SRS y Stakeholder. Sirven: TCP, UDP, SUDs, VRET, URP, OpenXR, peldaño, pose, zona de calma, ping, FBX. |
| 3.4.1 Integración continua y generación de builds (p. 58) | Dos destinos de compilación (Android y Windows) desde un solo proyecto; versiones de Unity y paquetes. La lista de hechos no incluye datos de integración continua, GitHub o Git LFS. Verificar antes de afirmarlos. |
| 3.4.2 Protocolo de pruebas e ingeniería UX (p. 58) | Pruebas automáticas (ver arriba) y el plan ya declarado en la tesis: OVR Metrics Tool, Unity Profiler, SUS con seis profesionales, SSQ e IPQ con quince participantes. |
| 4.1 Resultados de verificación técnica (p. 59) | Resultados de las pruebas automáticas. Las mediciones de 72 FPS, cuadros atrasados y latencia orden-efecto están pendientes en el Meta Quest 2. |
| 4.2 Resultados de validación (p. 59) | Nada todavía. Las pruebas con psicólogos y participantes no se han hecho. |
| 4.3 Conclusiones | Solo con lo medido. Sin las mediciones del visor, las conclusiones sobre cumplimiento de la Tabla 3.11 quedan abiertas. |
| 4.4 Trabajos futuros (p. 59) | Canal UDP para la pose; espacialización de audio con Meta XR Audio SDK; validación del audio al oído; sustitución del modelo provisional de E1; calibración de la jerarquía con profesionales; cola de prioridad para la emergencia, si se desea. |
| 4.5 Declaración de uso responsable de IA (p. 59) | Sin material en el proyecto. Es decisión del autor. |
| Anexo A. SRS (p. 68) | Tablas 3.8, 3.9 y 3.10 completas y la lista de características. |
| Anexo B. Modelos de datos (p. 69) | Formato del CSV, archivo JSON de pacientes, formato de mensajes TCP, tabla de la jerarquía, parámetros de los entornos. |
| Anexo C. Manual y guía de instalación (p. 70) | COMO-USAR-CONSOLA.md y DOCUMENTACION-CONSOLA-Y-VISOR.md del proyecto, versiones de software, puertos. |
| Anexo D. Repositorios (p. 71) | Enlace al repositorio del proyecto. La lista de hechos no da la dirección. |
| Anexo E. Revisión sistemática (p. 72) | Marca "si aplica". Sin material en el proyecto. |

---

## Parte 4. Decisiones pendientes del autor

Puntos donde la implementación hace más o distinto de lo que la tesis declara. Para cada uno, el autor debe elegir entre cambiar el texto o pedir que se cambie el software.

### 1. Baranda superior de la cabina en E2

- Qué hace la implementación: permite quitar la baranda superior de la cabina de la rueda.
- Qué dice la tesis: los parámetros de E2 son altura de parada y transparencia del piso (Tabla 3.15, p. 57). El texto general (pp. 16 y 19) habla de "la presencia de elementos de contención" sin excluir E2.
- Opciones: (a) añadir el parámetro al texto (Tabla 3.15, RF-05 y RCI-02); (b) quitarlo del software. La jerarquía actual ya usa la baranda (peldaño 5 con baranda, peldaño 6 sin ella), así que probablemente conviene el texto.

### 2. Altura, barandas y transparencia en E3

- Qué hace la implementación: además del punto de parada, permite cambiar la altura del conjunto (15 a 80 m, inicial 40 m), quitar las barandas de las plataformas y volver transparente su piso.
- Qué dice la tesis: solo el punto de parada, "sin elementos de contención" (pp. 16, 44 y 57).
- Opciones: (a) ampliar el texto de E3, RCI-03, RF-04 a RF-06 y la Tabla 3.15; (b) retirar las funciones del software. Nota: si hay barandas opcionales, la afirmación "sin contención" debe pasar a ser el estado inicial. El peldaño 7 usa 40 m sin barandas.

### 3. Trinos de pájaros en la zona de calma frente a "sin personas ni animales"

- Qué hace la implementación: la zona de calma reproduce brisa y trinos de pájaros.
- Qué dice la tesis (p. 57): "sin clima dinámico ni personas o animales en movimiento".
- Observación: la frase habla de lo que se ve, y no hay animales visibles según la lista de hechos. Sin embargo, la sección de audio (p. 58) admite solo "sonidos propios del entorno" y justifica la sobriedad por evitar fuentes de activación ajenas a la altura. Un sonido de pájaros es un sonido de animales.
- Opciones: (a) mantener los trinos y explicar que la zona de calma no es de exposición, así que no afecta la atribución del malestar a la altura; (b) quitar los trinos del audio.

### 4. Iluminación sin hornear

- ACTUALIZACIÓN: la iluminación ya se horneó (ver Parte 6). Lo que sigue describe el estado anterior; las menciones a "prehorneada" de la tesis ya no hay que quitarlas, sino precisarlas como iluminación mixta.
- Qué hacía la implementación: una luz direccional en tiempo real con sombras suaves y luz ambiental de tres tonos. No había mapas de luz.
- Qué dice la tesis: iluminación prehorneada en pp. 16, 28, 31, 33, 34, 44, 50 y en la Tabla 3.5, como medida para sostener 72 Hz.
- Opciones: (a) cambiar todas las menciones (P2-04, P2-09, P2-10, P2-11, P2-14, P2-15) y verificar los 72 Hz con luz en tiempo real; (b) hornear la luz en el software. Hasta medir en el Meta Quest 2 no se sabe si la luz en tiempo real sostiene 72 Hz.

### 5. Audio sin espacializar

- Qué hace la implementación: bucles ambientales mono, sin espacialización, que suenan solo en el visor.
- Qué dice la tesis: C09 "Audio espacial" (Could), RCI-09 y el apartado de audio de la p. 58.
- Opciones: (a) renombrar C09 y RCI-09 a "audio ambiental" y declarar la espacialización como trabajo futuro; (b) implementar espacialización con Meta XR Audio SDK 85.0.0, que ya está instalado.

### 6. Modelos generados por script y en FBX

- Qué hace la implementación: los modelos se generan con un script de Python en Blender 5.3 sin interfaz y se exportan en FBX. Son archivos fijos, no generación procedural en ejecución.
- Qué dice la tesis: modelado en Blender a partir de referencias, glTF 2.0 o FBX, activos preexistentes para el resto del entorno, LOD, UV, horneado (pp. 16, 19, 33, 50, 57).
- Opciones: (a) describir la generación por script y declarar que la restricción "sin generación procedural" se refiere al tiempo de ejecución (P2-06); (b) mantener el texto original y rehacer el flujo de arte. Además hay que decidir si se conserva la referencia a glTF 2.0 [19] y si se mantienen LOD, segundo canal UV y atlas, que no aparecen en la implementación.

---

## Parte 5. Cambios en la interfaz de la consola (vista Sesión)

Cambios hechos después de las capturas que hoy tiene la tesis. Afectan a la sección 3.3.2 "Design system de la consola" (pp. 51 a 55), a la Tabla 3.14 y a las Figuras 3.3, 3.4 y 3.5.

### Qué cambió

1. **Dos tarjetas apiladas en acordeón.** A la derecha quedan dos tarjetas plegables, una sobre otra: Recorrido y Malestar (SUDS). Solo una está abierta. Abrir una cierra la otra, así nunca se tapan. Las dos pueden cerrarse para dejar libre la vista del paciente. Antes eran dos paneles independientes y el de malestar, al abrirse, quedaba encima del de recorrido.
2. **Pestañas dentro de Recorrido.** La tarjeta muestra una sección a la vez: Peldaños (la jerarquía de exposición), Movimiento (puntos de parada, Avanzar, Pausar, Regresar, velocidad) y Ajuste fino (altura, barandas, transparencia). Antes las tres secciones iban una debajo de otra y había que desplazarse para llegar a la jerarquía. Ahora la jerarquía es lo primero que se ve y ninguna pestaña necesita desplazamiento en una pantalla estándar.
3. **Menos elementos por control.** Los deslizadores ya no llevan la línea "Rango mín – máx"; conservan el valor y la unidad a la derecha de la etiqueta. Recalibrar pasó de un botón de ancho completo a un botón de texto. Los puntos de parada llevan su número en un círculo, igual que los peldaños. La barra de progreso solo aparece cuando hay recorrido.
4. **Malestar más directo.** Las once fichas son más grandes, en dos filas. El botón dice el valor que se va a registrar ("Registrar 50") y no se puede pulsar sin haber elegido una ficha. Después de registrar, la tarjeta Malestar se cierra y vuelve a abrirse Recorrido.
5. **Respuesta al puntero.** Las cabeceras de las tarjetas, las pestañas, los peldaños y los puntos de parada cambian de fondo al pasar el puntero y al pulsar.
6. **Adaptación a la pantalla.** La tarjeta abierta mide lo que su contenido y, si la ventana es baja, se encoge y su cuerpo se desplaza. En ventanas angostas (menos de 1250 px lógicos de ancho, como una ventana cuadrada) la columna derecha se estrecha y se ocultan el subtítulo de la marca y la etiqueta ESPACIO del botón de emergencia. El atajo de teclado sigue funcionando.
7. **Menú.** La opción "Cerrar aplicación" es la cuarta del menú (ya anotada en la Parte 2).

### Dónde tocar el texto

#### 5.1 Página 51, principio 1 del design system

Dice hoy: "La vista del paciente ocupa toda la pantalla y los controles flotan sobre ella en paneles plegables (Figura 3.3)."

Sigue siendo cierto. Reemplazo que añade el acordeón:

> La vista del paciente ocupa toda la pantalla y los controles flotan sobre ella en dos paneles plegables, de los cuales solo uno permanece abierto a la vez, de modo que nunca se superponen y ambos pueden cerrarse para liberar la vista (Figura 3.3).

#### 5.2 Páginas 51 y 52, principios 3 y 4

No cambian. El principio 3 ("todo valor ajustable muestra su número y su unidad") se cumple: se quitó la línea de rango, no el valor. El principio 4 ("el registro de malestar exige confirmación") se cumple y se puede precisar:

> el registro de malestar exige confirmación mediante un botón que indica el valor seleccionado y permanece inactivo mientras no se elija ninguno.

#### 5.3 Páginas 53 y 54, Tabla 3.14 "Componentes de la interfaz de la consola" (lectura dudosa por columnas desalineadas)

Filas a cambiar:

| Componente | Dónde aparece | Regla de diseño |
|---|---|---|
| Botón secundario | Sesión de prueba, Pausar, Regresar, Guardar CSV | Contorno verde azulado sobre crema |
| Botón de texto | Recalibrar, acciones del detalle de conexión | Solo texto verde azulado, para acciones poco frecuentes |
| Panel plegable | Recorrido, Malestar | Se contrae con el botón − o + para liberar la vista del paciente; al abrir uno se cierra el otro |
| Pestañas | Panel Recorrido: Peldaños, Movimiento, Ajuste fino | Una sección visible a la vez; la activa se distingue por fondo claro y texto verde azulado |
| Deslizador con valor | Velocidad, Altura, Transparencia del piso | Valor y unidad a la derecha de la etiqueta |
| Botonera SUDs | Malestar | Once valores de 0 a 100; el registro se confirma con un botón aparte que muestra el valor elegido |

Notas: "Recalibrar" sale de la fila de botón secundario. "Jerarquía de exposición" ya no es un panel plegable: es la pestaña Peldaños. Verificar en el PDF que "Sesión de prueba" y "Guardar CSV" siguen en esa fila.

#### 5.4 Páginas 54 y 55, párrafo "Los paneles de la Figura 3.5 ofrecen dos niveles de control..."

La idea se mantiene (peldaños predefinidos y deslizadores continuos). Reemplazo de la primera oración:

> Las pestañas del panel Recorrido (Figura 3.5) ofrecen dos niveles de control: la pestaña Peldaños salta a un peldaño completo con un clic, y la pestaña Ajuste fino varía un solo parámetro dentro de él; la pestaña Movimiento reúne el desplazamiento del paciente entre los puntos de parada.

La última oración ("La botonera de malestar reduce la escala SUDs a once valores para registrar con un clic y una confirmación") sigue siendo correcta.

#### 5.5 Figuras

- **Figura 3.3** (vista Sesión sin visor conectado): recapturar. Cambió toda la columna derecha.
- **Figura 3.4** (menú lateral y estado del visor): recapturar. El menú tiene la opción "Cerrar aplicación".
- **Figura 3.5** (paneles): recapturar y cambiar el pie a "Panel Recorrido con sus pestañas (Peldaños, Movimiento, Ajuste fino) y panel Malestar". Convienen tres o cuatro recortes: una pestaña cada uno y Malestar abierto.
- Las capturas se pueden generar sin abrir el editor: la prueba `Assets/Pruebas/PruebaPantallaSesion.cs` las guarda en la carpeta que indique la variable de entorno `VRET_CAPTURAS`. Salen sin visor conectado; para una figura con el entorno cargado hay que capturar con el visor en marcha.

### Qué se puede añadir

Texto para un párrafo sobre adaptación a la pantalla, en 3.3.2 después de los principios:

> La interfaz se dimensiona sobre una resolución de referencia de 1440 × 900 y se escala con el tamaño de la pantalla. Los paneles de la derecha se ajustan a su contenido y, cuando la altura disponible no alcanza, reducen su alto y permiten desplazar su contenido. En ventanas angostas la columna de paneles se estrecha y se ocultan los textos secundarios del encabezado, sin retirar ninguna función.

Justificación de diseño que el autor puede usar (relación con ISO 9241-11 y la Tabla 2.2): el acordeón y las pestañas reducen la cantidad de controles visibles al mismo tiempo, lo que disminuye la búsqueda visual mientras el terapeuta observa al paciente; el botón de registro que muestra el valor refuerza la protección contra errores de usuario.

### Lo que no está verificado de estos cambios

- Solo se revisaron capturas sin visor conectado, en 1440 × 900, 1920 × 1080, 1024 × 768, 900 × 900 y 2560 × 1080. No se vio la pestaña Movimiento con puntos de parada reales ni los deslizadores activos.
- El acordeón y las pestañas tienen prueba automática. El regreso a Recorrido después de registrar un SUDS no la tiene.
- No se probó con terapeutas. Las afirmaciones sobre carga visual son de diseño, no resultados; el SUS de RNF-08 sigue pendiente.
- Costo de uso a evaluar: registrar un SUDS cierra el panel Recorrido. Vuelve solo al registrar, pero si el terapeuta abre Malestar y no registra, debe reabrir Recorrido a mano.

---

## Parte 6. Iluminación horneada (sustituye a P2-04, P2-09, P2-10, P2-11, P2-14, P2-15 y a la decisión 4)

### Qué se hizo

- Los cuatro entornos tienen la iluminación horneada con el lightmapper progresivo por GPU de Unity, en modo mixto sustractivo. El horneado completo tardó 84 s en un PC con RTX 4060.
- Se hornea lo que no se mueve: suelo, ciudad, parque, soportes y andén de la rueda, paisaje del valle y toda la zona de calma. Objetos con mapa de luz: zona de calma 5 de 5, edificio 122 de 145, rueda 55 de 104, acantilado 32 de 44.
- Lo que sube, gira o viaja con el paciente sigue con luz en tiempo real: la torre y la planta del edificio, el rotor y las cabinas de la rueda, los acantilados, plataformas, cable y polea. Su sombra cambia con la altura, así que no se puede hornear.
- Parámetros: 2 téxeles por metro, mapas de hasta 2048 px, no direccionales, oclusión ambiental a 2 m, 2 rebotes. No hay sondas de luz: los objetos móviles usan la luz ambiental de la escena.
- Los datos de luz ocupan unos 34 MB en el proyecto (11 mapas EXR).
- Se repite desde el menú VRET → 4. Hornear iluminación de los entornos. Hay que repetirlo después de regenerar un entorno.

### Qué poner en la tesis

Donde la tesis dice "iluminación prehorneada" (pp. 16, 28, 31, 33, 34, 44, 50 y Tabla 3.5), precisar:

> La iluminación es mixta: la de los elementos estáticos de cada entorno se hornea en mapas de luz, mientras que los elementos que cambian con los parámetros de exposición (la planta del edificio, la rueda y sus cabinas, los acantilados y la tirolesa) se iluminan en tiempo real, dado que su posición y su sombra dependen de la altura que fija el terapeuta.

Para el párrafo "la iluminación se hornea porque..." (p. 34, P2-14), añadir la razón del modo elegido:

> Se emplea el modo sustractivo, en el que los elementos estáticos no consumen cálculo de luz ni de sombras en tiempo de ejecución, por ser el de menor costo en un visor autónomo.

### Lo que no está verificado

- No se midió en el Meta Quest 2 si el horneado mejora los cuadros por segundo. El criterio de 72 FPS sigue pendiente.
- Solo se revisó una captura por entorno en el editor. No se vio en el visor la sombra en tiempo real de los objetos móviles sobre el suelo horneado.

---

## Lo que no está verificado

No afirmar como logrado en la tesis:

- 72 FPS sostenidos, cuadros atrasados y uso de CPU y GPU en el Meta Quest 2.
- Latencia orden-efecto de menos de 100 ms.
- Latencia de ida y vuelta medida en el visor real.
- Las diez repeticiones por escenario de la prueba de desconexión.
- Pruebas con psicólogos (SUS) y con participantes (SSQ e IPQ).
- Validación al oído de los cuatro sonidos ambientales.
- Calibración clínica de los siete peldaños de la jerarquía.
- Que el envío del estado a 20 Hz no afecta los 72 Hz del visor.
- Los conteos de triángulos son cálculos del modelo, no mediciones del Profiler.

## Pasajes de la tesis con lectura dudosa por extracción

Tablas con columnas desalineadas en el texto extraído: 2.2 (p. 25), 3.1 (pp. 28 y 29), 3.2 (p. 30), 3.6 (p. 37), 3.8 (pp. 40 a 42), 3.9 (pp. 42 a 44), 3.10 (pp. 44 y 45), 3.11 (pp. 45 a 47), 3.12 (pp. 50 y 51), 3.14 (pp. 53 y 54), 3.15 (p. 57). Antes de aplicar un cambio sobre una tabla, comparar con el PDF.

Las figuras 3.3, 3.4 y 3.5 hay que recapturarlas (ver la Parte 5): la opción Cerrar aplicación es nueva, y la tabla 3.14 menciona los botones "Sesión de prueba" y "Guardar CSV", que la lista de hechos no confirma. Verificar en la consola.

## Textos de la tesis dirigidos a un asistente

Ninguno. No se encontró texto dirigido a un asistente en el documento.
