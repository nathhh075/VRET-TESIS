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
  Comun/    (VRET.Comun)    Protocolo, ConexionTcp, ParametrosEntorno, RutaEntorno, CargadorEntornos
  Visor/    (VRET.Visor)    ServidorVisor, SesionVisor, VeloVisor, Recorrido/RecorridoPaciente
  Consola/  (VRET.Consola)  ClienteConsola, CamaraReplica, ConsolaOperador, Datos/, Interfaz/
```

Cada carpeta es un Assembly Definition: Visor y Consola dependen de Común, pero no entre sí.
**ParametrosEntorno** (Común) es el componente que aplica altura, barandas y transparencia; corre
igual en el visor y en la réplica de la consola.

## Cómo viajan los datos

1. El visor anuncia su presencia cada segundo por UDP (puerto **47801**).
2. La consola escucha, encuentra la IP y se conecta por TCP (puerto **47800**).
3. La consola envía órdenes (`Comando`): cargar entorno, altura, barandas, transparencia, avanzar, parada, emergencia…
4. El visor responde 20 veces por segundo con `EstadoVisor`: pose de la cabeza, entorno, parámetros, posición en la ruta y Hz.
5. La consola carga el mismo entorno, le aplica esos valores con ParametrosEntorno y pone su cámara réplica en la pose de la cabeza.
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
carga `Consola_Inicio` y comprueba el acordeón y las tres pestañas; con la variable de entorno
`VRET_CAPTURAS` apuntando a una carpeta guarda además capturas PNG de la consola en cinco tamaños.
Son 10 pruebas en total.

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
- **4. Hornear iluminación de los entornos**: hornea los mapas de luz de lo que no se mueve en los cuatro entornos. Tarda uno o dos minutos. Hay que repetirlo después de regenerar un entorno.

Las escenas ya están creadas; el menú sirve para regenerarlas si se borran. Para regenerar una escena
de entorno, borrar su `.unity` con Unity cerrado (conservar el `.meta`) y ejecutar el menú; luego
comprobar que sigue en *VRET → Escenas del build*.

La rueda y la tirolesa usan las piezas de `Assets/Modelos`, que se generan con Blender:
`blender --background --python Assets/Modelos/Fuente~/generar_modelos.py -- Assets/Modelos`.
Las medidas de la rueda y del cable están en el script y en `ConstructorVRET.cs`: si se cambian,
cambiarlas en los dos. La zona de calma usa `ZonaCalma.fbx` con texturas de `Assets/Modelos/Texturas`,
generadas por el mismo script.

## Sonido ambiental

Cuatro bucles WAV en `Assets/Resources/Ambiente` (Edificio, RuedaFortuna, Acantilado, ZonaCalma).
El visor reproduce el que se llama igual que el entorno cargado; la consola no reproduce sonido.
Para cambiar un sonido, reemplazar el WAV con el mismo nombre. Se sintetizan con
`Assets/Resources/Ambiente/Fuente~/generar_ambiente.py`, que se ejecuta con el Python de Blender.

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
- `Sesiones\<código>_<aaaa-MM-dd_HH-mm-ss>.csv`: cada orden, evento y SUDS con su tiempo (separado por `;`).

La jerarquía de 7 peldaños se edita en `Scripts/Consola/Datos/JerarquiaExposicion.cs`.

## Cerrar la consola

La cuarta opción del menú, *Cerrar aplicación*, cierra la consola. Si hay una sesión en curso, se
finaliza y se guarda antes. En el editor detiene el modo Play.

## Atajo

**Espacio** = pausa de emergencia (detiene al paciente y lo lleva a la zona de calma), salvo mientras se escribe en un campo de texto.
