# Guía de usuario de CrkwVirtualAudio

[Volver al README](../README.md) · [English (en-GB)](user-guide.en-GB.md)

CrkwVirtualAudio añade a Windows 11 un altavoz que no suena en ningún sitio y un micrófono que devuelve lo que se reproduce en él. Esta guía explica cómo usarlo con la aplicación y con la consola.

> [!WARNING]
> El controlador aún no tiene la firma de Microsoft: Windows solo lo carga con una firma de prueba y en modo de prueba. Instálalo únicamente en una máquina virtual. Todo lo demás (ver el estado, el tono, medir y grabar con tus altavoces y micrófonos) funciona sin instalarlo.

Las capturas son de Windows Sandbox, donde el controlador no se puede instalar. Por eso no hay ninguna con el cable instalado.

**Índice:** [Empezar](#empezar) · [La ventana](#la-ventana) · [Instalar el controlador](#instalar-el-controlador) · [Usar el cable](#usar-el-cable) · [Probar el sonido](#probar-el-sonido) · [Desinstalar](#desinstalar) · [Teclado y accesibilidad](#teclado-y-accesibilidad) · [La consola](#la-consola) · [Si algo falla](#si-algo-falla)

## Empezar

Todavía no hay ninguna versión publicada: [compila la aplicación](../README.md#compilar). El resultado queda en `artifacts\app`.

1. Copia la carpeta entera donde quieras. La aplicación, la consola y el controlador tienen que seguir juntos.
2. Abre `CrkwVirtualAudio.exe`. No hace falta ser administrador.

Si no se abre, instala [.NET 11](https://dotnet.microsoft.com/download/dotnet/11.0) y [Windows App Runtime](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads), o compílala con `-SelfContained`, que ya los incluye.

## La ventana

![La ventana al abrirla, con el estado del controlador y de Windows](img/guia/es-inicio.png)

- **Idioma** y **Tema** se cambian arriba y se recuerdan. *Sistema* sigue el tema de Windows.
- **Controlador** dice si está instalado y cómo está Windows.
- **Probar el sonido** está debajo: baja con la rueda o con el tabulador.
- Los avisos salen siempre abajo, estés donde estés.
- **Actualizar** vuelve a leer el estado y la lista de altavoces y micrófonos. Púlsalo después de conectar o quitar uno.

![La ventana con el tema oscuro](img/guia/es-oscuro.png)

## Instalar el controlador

> [!IMPORTANT]
> Lee antes [cómo volver atrás](ROLLBACK.md) y la explicación de la [firma](../README.md#requisitos-y-firma).

1. En **Carpeta del controlador** deja la que viene. Para usar otra, pulsa **Cambiar…**.
2. Pulsa **Instalar…**. Primero comprueba si se puede; todavía no cambia nada.
3. Si se puede, enseña los pasos. Pulsa **Instalar** y acepta el permiso de administrador que pide Windows.
4. Al terminar, la ventana enseña cada paso. Si alguno falla, se deshacen los anteriores.

En un equipo que no sea una máquina virtual hay que marcar además *Acepto instalar un controlador de prueba en este equipo*.

Si no se puede instalar, dice por qué y no cambia nada:

![Aviso: no se puede instalar porque el controlador no está firmado](img/guia/es-rechazo.png)

## Usar el cable

En Windows, el dispositivo de CrkwVirtualAudio aparece como **CroketWorld Virtual Audio**. Con el controlador instalado, para llevar el sonido de un programa a otro:

1. En el programa que suena, elige **Altavoces (CroketWorld Virtual Audio)**. Si no deja elegir, hazlo en Configuración > Sistema > Sonido > Mezclador de volumen.
2. En el programa que escucha o graba, elige **Micrófono (CroketWorld Virtual Audio)**.

Lo que pasa por el cable no se oye. Si te quedas sin sonido después de instalar, vuelve a elegir tu altavoz en Configuración > Sistema > Sonido.

## Probar el sonido

Elige un dispositivo en **Altavoz o micrófono**. Hasta entonces los botones están apagados. Si CrkwVirtualAudio está instalado, ya sale elegido. **Volumen actual** se mueve con lo que esté sonando.

> [!CAUTION]
> Si eliges un altavoz real, el tono se oye. Empieza con el volumen bajo.

**Tono de prueba.** Elige la frecuencia (20 a 20 000 Hz), el volumen (0 a 50 %) y la duración (0,1 a 60 s), y pulsa **Tono de prueba**.

**Medir el volumen.** Escribe los segundos en **Grabar o medir** y pulsa **Medir el volumen**. Al acabar dice el volumen máximo. De un altavoz mide lo que suena; de un micrófono, lo que entra.

**Grabar.** Elige la carpeta con **Elegir…** y pulsa **Grabar**. Cada grabación es un archivo WAV nuevo con la fecha y la hora; nunca se sobrescribe ninguno.

![Grabación terminada: el aviso dice dónde está el archivo y su volumen máximo](img/guia/es-grabada.png)

**Parar** corta lo que esté en marcha. Si estabas grabando, se guarda lo grabado hasta ese momento.

## Desinstalar

1. Cierra los programas que usen el cable.
2. Pulsa **Desinstalar…**, revisa los pasos, confirma y acepta el permiso de administrador.

Quita el dispositivo, el controlador y su servicio, y comprueba que no queda nada. Si Windows necesita reiniciar para terminar, lo dice. Borra la carpeta de la aplicación después, no antes.

## Teclado y accesibilidad

- `Tab` y `Mayús+Tab` recorren todos los controles; `Espacio` pulsa el botón y `Esc` cierra los diálogos.
- `Alt` enseña la letra de cada botón. `Alt` y la letra lo pulsan.

| Letra | Botón | Letra | Botón |
|---|---|---|---|
| `C` | Cambiar… | `T` | Tono de prueba |
| `I` | Instalar… | `E` | Elegir… |
| `D` | Desinstalar… | `G` | Grabar |
| `A` | Actualizar | `M` | Medir el volumen |
| | | `P` | Parar |

![Las letras de los botones, al pulsar Alt](img/guia/es-letras.png)

Todos los controles tienen nombre para los lectores de pantalla, y la ventana respeta los temas de contraste alto de Windows.

## La consola

`crkwaudio.exe` hace lo mismo que la aplicación y está en la misma carpeta. Abre un terminal ahí:

```powershell
.\crkwaudio estado
.\crkwaudio dispositivos
.\crkwaudio tono --dispositivo "Altavoces" --volumen 0.05
.\crkwaudio medir --microfono --dispositivo "Micrófono" --segundos 5
.\crkwaudio grabar prueba.wav --dispositivo "Altavoces" --segundos 10
.\crkwaudio instalar --simular
```

- En `--dispositivo` basta una parte del nombre, si solo hay uno que coincida. Sin esa opción se usa CrkwVirtualAudio.
- `Ctrl+C` para el tono, la medida o la grabación, y guarda lo grabado.
- `instalar` y `desinstalar` necesitan un terminal de administrador. Con `--simular` no cambian nada.
- `--idioma es` o `en` cambia el idioma, y `--json` da el resultado para otros programas.
- `.\crkwaudio --help` enseña todas las órdenes; `.\crkwaudio tono --help`, las opciones de una.

El README tiene la [lista completa](../README.md#consola) y los códigos de salida.

## Si algo falla

| Aviso | Qué hacer |
|---|---|
| El controlador no está firmado y Windows no lo cargaría | Es lo normal si lo has compilado tú. Lee [Requisitos y firma](../README.md#requisitos-y-firma) |
| Falta CrkwVirtualAudio.inf en… | La carpeta elegida no es la del controlador. Elige la carpeta `driver` que acompaña a la aplicación |
| Windows espera un reinicio | Reinicia y repítelo |
| Ya hay una instalación o restos | Desinstala y vuelve a instalar |
| No hay altavoces ni micrófonos activos | Conecta o activa uno en Configuración > Sistema > Sonido y pulsa **Actualizar** |
| El dispositivo se ha desconectado o ha cambiado | Pulsa **Actualizar** y vuelve a elegirlo |
| Windows no deja usar el micrófono | Permítelo en Configuración > Privacidad y seguridad > Micrófono, también para las aplicaciones de escritorio |
| No tienes permiso para guardar en… | Elige otra carpeta |
| Ha fallado y quedan restos | Pulsa **Desinstalar…**. Si no basta, sigue [ROLLBACK.md](ROLLBACK.md) |
