![CrkwVirtualAudio](assets/banner.png)

# CrkwVirtualAudio

**[Español (es-ES)](#español-es-es)** · **[English (en-GB)](#english-en-gb)**

---

# Español (es-ES)

Un cable de audio virtual para Windows 11, de código abierto. Añade un altavoz que no suena en ningún sitio y un micrófono que devuelve lo que se reproduce en él.

> [!WARNING]
> **Versión 0.0.1, en desarrollo.** El controlador se instala, suena y se desinstala bien con la consola en una máquina virtual con Windows Server 2025. Una versión anterior pasó también la prueba en Windows 11 Pro (compilación 26300), donde siguió sonando al apagar y volver a encender, con Driver Verifier y con la integridad de memoria en ejecución. **Todavía no se ha probado en un equipo real, ni se ha instalado desde los botones de la aplicación, ni tiene la firma de Microsoft.** No lo instales en un equipo que te importe: pruébalo antes en una máquina virtual.

**Guía de usuario, paso a paso y con capturas:** [docs/guia-usuario.es-ES.md](docs/guia-usuario.es-ES.md)

**Índice:** [Para qué sirve](#para-qué-sirve) · [Cómo funciona](#cómo-funciona) · [Requisitos y firma](#requisitos-y-firma) · [Instalar y desinstalar](#instalar-y-desinstalar) · [Consola](#consola) · [Aplicación](#aplicación) · [Compilar](#compilar) · [Pruebas](#pruebas) · [Problemas](#problemas) · [Licencias](#licencias) · [Contribuir](#contribuir)

## Para qué sirve

- Grabar lo que suena en un programa sin que se oiga en la sala.
- Llevar el sonido de un programa a otro que solo sabe escuchar un micrófono.
- Probar aplicaciones con sonido en equipos sin tarjeta, como servidores de integración.

## Cómo funciona

En Windows, el dispositivo de CrkwVirtualAudio aparece como **CroketWorld Virtual Audio**.

```mermaid
flowchart LR
    A[Programa que reproduce] --> B["Altavoz<br/>Altavoces (CroketWorld Virtual Audio)"]
    B --> C[(Búfer circular<br/>en el controlador)]
    C --> D["Micrófono<br/>Micrófono (CroketWorld Virtual Audio)"]
    D --> E[Programa que graba]
```

- El controlador usa PortCls y WaveRT, el modelo de Microsoft para tarjetas de sonido, y parte de su ejemplo SimpleAudioSample.
- Los dos extremos trabajan en PCM estéreo de 48 kHz y 16 bits. Windows convierte los demás formatos.
- Guarda unos 20 ms de reserva para que no haya cortes. Si no suena nada, el micrófono da silencio.
- El sonido protegido contra copia no pasa al micrófono: llega como silencio.
- El sonido no sale del equipo ni se guarda en disco, salvo que tú lo grabes.

| Carpeta | Contenido |
|---|---|
| `driver` | Controlador en C++ y pruebas de su búfer |
| `src/CrkwVirtualAudio.Core` | Librería .NET: instalación, estado y sonido |
| `src/CrkwVirtualAudio.Cli` | Consola `crkwaudio` |
| `src/CrkwVirtualAudio.App` | Aplicación WinUI 3 |
| `tests` | Pruebas, también en máquina virtual |

## Requisitos y firma

- Windows 11 x64 (compilación 22000 o posterior).
- [.NET 11](https://dotnet.microsoft.com/download/dotnet/11.0) y, para la aplicación, [Windows App Runtime](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads).

**La firma, sin rodeos:** Windows solo carga controladores firmados por Microsoft, y este no lo está. Hasta que lo esté, solo funciona con una firma de prueba y con Windows en modo de prueba, que rebaja la seguridad del equipo y exige quitar el arranque seguro. Por eso el sitio adecuado para probarlo es una máquina virtual.

CrkwVirtualAudio consulta el modo de prueba, el arranque seguro y la integridad de memoria, pero **nunca los cambia**.

## Instalar y desinstalar

> [!IMPORTANT]
> Lee antes [docs/ROLLBACK.md](docs/ROLLBACK.md): explica cómo volver atrás, incluso si Windows no arranca.

El instalador se distribuirá ya compilado y todavía no hay ninguno publicado. No hace falta: todo se puede compilar e instalar con la consola.

```powershell
crkwaudio instalar --simular   # enseña lo que haría, sin cambiar nada
crkwaudio instalar             # como administrador
crkwaudio desinstalar          # como administrador; se puede repetir
```

Antes de tocar nada comprueba los permisos, la versión de Windows, el paquete, la firma, que no haya otra versión y que no quede un reinicio pendiente. Si algo no se cumple, no cambia nada.

La instalación es todo o nada: cada paso se anota en disco y, si uno falla, se deshacen los anteriores. En un equipo real, un controlador de prueba exige además `--aceptar-controlador-de-prueba`.

## Consola

| Orden | Qué hace |
|---|---|
| `estado` | Estado del dispositivo y de Windows, y si una instalación se quedó a medias |
| `instalar` | Instala el controlador. Admite `--simular`, `--paquete` y `--aceptar-controlador-de-prueba` |
| `desinstalar` | Lo quita y comprueba que no quedan restos. Admite `--simular` |
| `dispositivos` | Altavoces y micrófonos activos |
| `tono` | Reproduce un tono. Admite `--frecuencia`, `--segundos`, `--volumen` y `--dispositivo` |
| `medir` | Mide el volumen máximo de un altavoz, o de un micrófono con `--microfono`. Admite `--segundos` y `--dispositivo` |
| `grabar archivo.wav` | Graba un altavoz, o un micrófono con `--microfono`. Admite `--segundos` y `--dispositivo`. No sobrescribe; con Ctrl+C guarda lo grabado |

Todas admiten `--json` y `--idioma es` o `en`. Si no indicas `--dispositivo`, se usa CrkwVirtualAudio y nunca tu altavoz.

Ejemplo real, en un equipo donde no se puede instalar:

```text
> crkwaudio instalar --simular
SIMULACIÓN: no se cambia nada.
  [no] Hacen falta permisos de administrador.
  [bien] Windows 11 x64, compilación 26200.
  [bien] Paquete completo, versión 0.0.1.0.
  [no] El controlador no está firmado y Windows no lo cargaría.
  [no] Es un equipo real y el controlador es de prueba. Pruébalo antes en una máquina virtual, o acéptalo expresamente.
  [bien] No hay ninguna versión instalada.
  [no] Windows espera un reinicio. Reinicia y vuelve a intentarlo.
  [se haría] Copiar el paquete al almacén de controladores
  [se haría] Crear el dispositivo ROOT\CrkwVirtualAudio
  [se haría] Asignar el controlador al dispositivo
  [se haría] Comprobar que el dispositivo funciona
No se puede hacer. No se ha cambiado nada.
```

Grabar lo que suena en el cable:

```powershell
crkwaudio grabar prueba.wav --segundos 10
```

| Código | Significado |
|---|---|
| 0 | Bien |
| 1 | Error inesperado |
| 2 | Orden mal escrita |
| 3 | No está el dispositivo |
| 4 | No se cumple una comprobación previa; no se ha cambiado nada |
| 5 | Faltan permisos de administrador; no se ha cambiado nada |
| 6 | Ha fallado y se ha deshecho todo |
| 7 | Ha fallado y quedan restos |
| 10 | Hecho, a falta de reiniciar |

## Aplicación

![La aplicación, en un equipo sin el controlador instalado](docs/img/app-es.png)

- **Controlador:** enseña el estado, instala y desinstala. Antes explica qué va a hacer; los permisos de administrador los pide Windows en ese momento. Al terminar enseña cada paso y, si algo falla, el motivo.
- **Sonido:** con el altavoz o el micrófono que elijas, reproduce un tono, mide el volumen y graba en un archivo WAV. Se elige la frecuencia, el volumen, la duración y la carpeta, y se puede parar en cualquier momento.
- **Accesibilidad:** todo se puede usar con el teclado (con `Alt` aparece la letra de cada botón) y cada control tiene nombre para los lectores de pantalla.

Está en español e inglés, con tema claro, oscuro o el del sistema.

## Compilar

Hace falta Windows 11 x64, PowerShell 7, el [SDK de .NET 11](https://dotnet.microsoft.com/download/dotnet/11.0) y Visual Studio 2026 con *Desarrollo para el escritorio con C++* y el componente individual *Windows Driver Kit*. El WDK no se instala: se descarga de NuGet dentro del repositorio.

```powershell
.\scripts\Build-Driver.ps1 -Configuration Debug, Release -Analyze
.\scripts\Publish-App.ps1
```

El primero compila el controlador, sin firmar, con los avisos como errores y el análisis de código para controladores. El segundo deja la aplicación, la consola y el controlador en `artifacts\app`. Con `-SelfContained` incluye también .NET y Windows App Runtime, y no hay que instalarlos.

## Pruebas

```powershell
.\scripts\Test-Driver.ps1
dotnet test --project tests\CrkwVirtualAudio.Tests
```

Ninguna instala nada. Las primeras prueban el búfer del controlador en modo usuario, y validan el INF y el binario. Las segundas usan un Windows simulado que falla en cada paso, para comprobar que siempre se deshace todo.

En cada cambio, [GitHub Actions](.github/workflows/pruebas.yml) compila todo y pasa estas pruebas. Aparte, y solo si se lanza a mano, instala el controlador en una máquina desechable, reproduce un tono, lo graba por el altavoz y por el micrófono, compara frecuencia, nivel y continuidad, lo desinstala y busca restos. Lo hace dos veces seguidas.

La prueba completa en Windows 11 tiene dos vías. **Con QEMU** no hace falta ser administrador, pero sí QEMU, la plataforma del hipervisor de Windows y una imagen con Windows 11 ya instalado (el guion explica cómo debe ser):

```powershell
.\tests\vm\Invoke-QemuTest.ps1 -Image Windows11.qcow2
```

Trabaja sobre un disco temporal, sin ventana y sin red, y al terminar comprueba que la imagen sigue igual. Instala el controlador, compara lo que suena con lo que se graba, apaga y vuelve a encender, repite con Driver Verifier y con la integridad de memoria, desinstala y busca restos. Si el equipo va muy cargado, la máquina se para a ratos y el sonido se corta: la prueba mide esas paradas, repite la toma y solo aprueba con una limpia. Con esta vía se probó en Windows 11 una versión anterior.

**Con Hyper-V** la máquina se crea sola. Hace falta una ISO de Windows 11 x64 que incluya la edición Pro, Hyper-V ya instalado, 80 GB libres y una consola de administrador:

```powershell
.\tests\vm\Invoke-VmTest.ps1 -Iso Windows11.iso -WhatIf   # dice qué falta; no cambia nada ni necesita administrador
.\tests\vm\Invoke-VmTest.ps1 -Iso Windows11.iso
.\tests\vm\Remove-TestVm.ps1                              # quita solo lo que creó el anterior
```

Crea la máquina sin red, instala Windows sin preguntar (al hacerlo se aceptan sus condiciones de licencia), guarda un punto de control y prueba: instala el controlador, compara lo que suena con lo que se graba, reinicia, repite con Driver Verifier y después con la integridad de memoria, desinstala y busca restos. Los resultados quedan en `artifacts\vm-results`. Si la repites, aprovecha la máquina ya instalada. **Esta vía aún no se ha ejecutado:** `Test-VmScripts.ps1` solo comprueba lo que se puede sin administrador.

Microsoft documenta que, con la integridad de memoria activada, Windows [carga controladores con firma de prueba](https://learn.microsoft.com/windows-hardware/drivers/install/the-testsigning-boot-configuration-option) si el modo de prueba está activo, pero nunca sin firmar. Con este controlador se ha comprobado en Windows 11: con la integridad de memoria en ejecución se instala, suena y se desinstala.

## Problemas

| Problema | Solución |
|---|---|
| «El controlador no está firmado» | Es lo normal si lo has compilado tú. Usa los guiones de la máquina virtual, que lo firman dentro de ella |
| «Windows no está en modo de prueba» | Mira [Requisitos y firma](#requisitos-y-firma) |
| «Falta CrkwVirtualAudio.inf» | La carpeta elegida no es la del controlador: usa la carpeta `driver` que acompaña a la aplicación |
| «Windows espera un reinicio» | Reinicia y repítelo |
| «Ya hay una instalación o restos» | `crkwaudio desinstalar` |
| Ha dejado de oírse el sonido | Windows ha elegido el altavoz virtual: cámbialo en Configuración > Sistema > Sonido |
| «Windows no deja usar el micrófono» | Permítelo en Configuración > Privacidad y seguridad > Micrófono, también para las aplicaciones de escritorio |
| El micrófono graba silencio | Comprueba que el programa reproduce en *CroketWorld Virtual Audio* y que Windows le deja usar el micrófono |
| Algo ha ido mal | [docs/ROLLBACK.md](docs/ROLLBACK.md) |

## Licencias

- La carpeta `driver` deriva de los [ejemplos de controladores de Microsoft](https://github.com/microsoft/Windows-driver-samples) y conserva su licencia, la [MS-PL](driver/LICENSE).
- El resto tiene licencia [MIT](LICENSE).
- Usa [NAudio](https://github.com/naudio/NAudio) (MIT), [System.CommandLine](https://github.com/dotnet/command-line-api) (MIT) y Windows App SDK.

## Contribuir

Abre una incidencia antes de un cambio grande. Trabaja en una rama que salga de `dev`, pasa las pruebas y manda la solicitud a `dev`. Si tocas el controlador, di en qué máquina virtual lo has probado. No subas certificados, claves ni binarios firmados.

[Volver arriba](#crkwvirtualaudio)

---

# English (en-GB)

An open-source virtual audio cable for Windows 11. It adds a speaker that plays nowhere and a microphone that returns whatever is played on it.

> [!WARNING]
> **Version 0.0.1, under development.** The driver installs, plays and uninstalls correctly with the console in a virtual machine running Windows Server 2025. An earlier version also passed the test on Windows 11 Pro (build 26300), where it kept playing after shutting down and starting again, with Driver Verifier and with memory integrity running. **It has not been tested on a real computer yet, it has not been installed with the buttons of the application, and it is not signed by Microsoft.** Do not install it on a computer you care about: try it in a virtual machine first.

**User guide, step by step and with screenshots:** [docs/user-guide.en-GB.md](docs/user-guide.en-GB.md)

**Contents:** [What it is for](#what-it-is-for) · [How it works](#how-it-works) · [Requirements and signing](#requirements-and-signing) · [Installing and uninstalling](#installing-and-uninstalling) · [Console](#console) · [Application](#application) · [Building](#building) · [Testing](#testing) · [Troubleshooting](#troubleshooting) · [Licences](#licences) · [Contributing](#contributing)

## What it is for

- Recording what a program plays without it being heard in the room.
- Taking the sound of one program to another that can only listen to a microphone.
- Testing applications with sound on computers without a sound card, such as integration servers.

## How it works

In Windows, the CrkwVirtualAudio device appears as **CroketWorld Virtual Audio**.

```mermaid
flowchart LR
    A[Program playing] --> B["Speaker<br/>Speakers (CroketWorld Virtual Audio)"]
    B --> C[(Circular buffer<br/>in the driver)]
    C --> D["Microphone<br/>Microphone (CroketWorld Virtual Audio)"]
    D --> E[Program recording]
```

- The driver uses PortCls and WaveRT, Microsoft's model for sound cards, and is based on its SimpleAudioSample.
- Both ends work in 48 kHz, 16-bit stereo PCM. Windows converts any other format.
- It keeps about 20 ms in reserve to avoid gaps. If nothing is playing, the microphone returns silence.
- Copy-protected sound does not reach the microphone: it arrives as silence.
- The sound never leaves the computer and is not saved to disk, unless you record it.

| Folder | Contents |
|---|---|
| `driver` | C++ driver and tests for its buffer |
| `src/CrkwVirtualAudio.Core` | .NET library: installation, state and sound |
| `src/CrkwVirtualAudio.Cli` | `crkwaudio` console |
| `src/CrkwVirtualAudio.App` | WinUI 3 application |
| `tests` | Tests, including virtual machine ones |

## Requirements and signing

- Windows 11 x64 (build 22000 or later).
- [.NET 11](https://dotnet.microsoft.com/download/dotnet/11.0) and, for the application, the [Windows App Runtime](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads).

**Signing, in plain words:** Windows only loads drivers signed by Microsoft, and this one is not. Until it is, it only works with a test signature and with Windows in test mode, which lowers the security of the computer and requires Secure Boot to be off. That is why a virtual machine is the right place to try it.

CrkwVirtualAudio reads the state of test mode, Secure Boot and memory integrity, but **never changes them**.

## Installing and uninstalling

> [!IMPORTANT]
> Read [docs/ROLLBACK.md](docs/ROLLBACK.md) first: it explains how to go back, even if Windows does not start.

The installer will be distributed already compiled, and none has been published yet. You do not need it: everything can be built and installed with the console.

```powershell
crkwaudio install --dry-run   # shows what would be done, changes nothing
crkwaudio install             # as administrator
crkwaudio uninstall           # as administrator; safe to repeat
```

Before touching anything it checks the permissions, the Windows version, the package, the signature, that no other version is installed and that no restart is pending. If any check fails, nothing is changed.

Installation is all or nothing: every step is recorded on disk and, if one fails, the previous ones are undone. On a real computer, a test driver also requires `--accept-test-driver`.

## Console

| Command | What it does |
|---|---|
| `status` | State of the device and of Windows, and whether an installation was left unfinished |
| `install` | Installs the driver. Accepts `--dry-run`, `--package` and `--accept-test-driver` |
| `uninstall` | Removes it and checks that nothing is left. Accepts `--dry-run` |
| `devices` | Active speakers and microphones |
| `tone` | Plays a tone. Accepts `--frequency`, `--seconds`, `--volume` and `--device` |
| `meter` | Measures the peak level of a speaker, or of a microphone with `--microphone`. Accepts `--seconds` and `--device` |
| `record file.wav` | Records a speaker, or a microphone with `--microphone`. Accepts `--seconds` and `--device`. Never overwrites; Ctrl+C keeps what was recorded |

All of them accept `--json` and `--language es` or `en`. If you do not give a `--device`, CrkwVirtualAudio is used and never your own speaker.

A real example, on a computer where it cannot be installed:

```text
> crkwaudio install --dry-run --language en --accept-test-driver
DRY RUN: nothing is changed.
  [fail] Administrator rights are required.
  [pass] Windows 11 x64, build 26200.
  [pass] Package complete, version 0.0.1.0.
  [fail] The driver is not signed and Windows would not load it.
  [pass] Real computer: you have accepted a test driver.
  [pass] No version is installed.
  [fail] Windows is waiting for a restart. Restart and try again.
  [planned] Copy the package to the driver store
  [planned] Create the device ROOT\CrkwVirtualAudio
  [planned] Bind the driver to the device
  [planned] Check that the device works
It cannot be done. Nothing has been changed.
```

Recording what is playing on the cable:

```powershell
crkwaudio record test.wav --seconds 10
```

| Code | Meaning |
|---|---|
| 0 | Success |
| 1 | Unexpected error |
| 2 | Mistyped command |
| 3 | The device is not there |
| 4 | A preliminary check failed; nothing has been changed |
| 5 | Administrator rights are missing; nothing has been changed |
| 6 | It failed and everything has been undone |
| 7 | It failed and something is left |
| 10 | Done, pending a restart |

## Application

![The application, on a computer without the driver installed](docs/img/app-en.png)

- **Driver:** shows the state, installs and uninstalls. It first explains what it is going to do; Windows asks for administrator rights at that point. When it finishes it shows every step and, if anything fails, the reason.
- **Sound:** with the speaker or microphone you choose, it plays a tone, measures the level and records to a WAV file. You choose the frequency, the volume, the length and the folder, and can stop at any time.
- **Accessibility:** everything can be used with the keyboard (`Alt` shows the letter of each button) and every control has a name for screen readers.

It is available in Spanish and English, with a light, dark or system theme.

## Building

You need Windows 11 x64, PowerShell 7, the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) and Visual Studio 2026 with *Desktop development with C++* and the *Windows Driver Kit* individual component. The WDK is not installed: it is downloaded from NuGet into the repository.

```powershell
.\scripts\Build-Driver.ps1 -Configuration Debug, Release -Analyze
.\scripts\Publish-App.ps1
```

The first one builds the driver, unsigned, with warnings as errors and driver code analysis. The second one leaves the application, the console and the driver in `artifacts\app`. With `-SelfContained` it also includes .NET and the Windows App Runtime, so they need not be installed.

## Testing

```powershell
.\scripts\Test-Driver.ps1
dotnet test --project tests\CrkwVirtualAudio.Tests
```

Neither installs anything. The former tests the driver's buffer in user mode, and validates the INF and the binary. The latter uses a simulated Windows that fails at every step, to check that everything is always undone.

On every change, [GitHub Actions](.github/workflows/pruebas.yml) builds everything and runs these tests. Separately, and only when launched by hand, it installs the driver on a disposable machine, plays a tone, records it from the speaker and the microphone, compares frequency, level and continuity, uninstalls it and looks for remains. It does so twice in a row.

There are two ways to run the full test on Windows 11. **With QEMU** you do not need to be an administrator, but you do need QEMU, the Windows Hypervisor Platform and an image with Windows 11 already installed (the script explains what it must be like):

```powershell
.\tests\vm\Invoke-QemuTest.ps1 -Image Windows11.qcow2
```

It works on a temporary disk, with no window and no network, and at the end it checks that the image has not changed. It installs the driver, compares what is played with what is recorded, shuts down and starts again, repeats with Driver Verifier and with memory integrity, uninstalls and looks for remains. On a very busy computer the machine stalls now and then and the sound breaks up: the test measures those stalls, repeats the take and only passes with a clean one. An earlier version was tested this way on Windows 11.

**With Hyper-V** the machine is created for you. It needs a Windows 11 x64 ISO that includes the Pro edition, Hyper-V already installed, 80 GB free and an administrator console:

```powershell
.\tests\vm\Invoke-VmTest.ps1 -Iso Windows11.iso -WhatIf   # says what is missing; changes nothing and needs no administrator
.\tests\vm\Invoke-VmTest.ps1 -Iso Windows11.iso
.\tests\vm\Remove-TestVm.ps1                              # removes only what the previous one created
```

It creates the machine without a network, installs Windows unattended (which accepts its licence terms), saves a checkpoint and tests: it installs the driver, compares what is played with what is recorded, restarts, repeats with Driver Verifier and then with memory integrity, uninstalls and looks for remains. The results are left in `artifacts\vm-results`. If you repeat it, it reuses the installed machine. **This one has not been run yet:** `Test-VmScripts.ps1` only checks what can be checked without an administrator.

Microsoft documents that, with memory integrity on, Windows [loads test-signed drivers](https://learn.microsoft.com/windows-hardware/drivers/install/the-testsigning-boot-configuration-option) if test mode is active, but never unsigned ones. This has been checked with this driver on Windows 11: with memory integrity running, it installs, plays and uninstalls.

## Troubleshooting

| Problem | Solution |
|---|---|
| "The driver is not signed" | Expected if you built it yourself. Use the virtual machine scripts, which sign it inside the machine |
| "Windows is not in test mode" | See [Requirements and signing](#requirements-and-signing) |
| "CrkwVirtualAudio.inf is missing" | The chosen folder is not the driver one: use the `driver` folder that comes with the application |
| "Windows is waiting for a restart" | Restart and try again |
| "There is already an installation or remains" | `crkwaudio uninstall` |
| The sound can no longer be heard | Windows has chosen the virtual speaker: change it in Settings > System > Sound |
| "Windows does not allow the microphone to be used" | Allow it in Settings > Privacy & security > Microphone, for desktop apps too |
| The microphone records silence | Check that the program plays on *CroketWorld Virtual Audio* and that Windows allows it to use the microphone |
| Something went wrong | [docs/ROLLBACK.md](docs/ROLLBACK.md) |

## Licences

- The `driver` folder derives from [Microsoft's driver samples](https://github.com/microsoft/Windows-driver-samples) and keeps their licence, the [MS-PL](driver/LICENSE).
- Everything else is under the [MIT](LICENSE) licence.
- It uses [NAudio](https://github.com/naudio/NAudio) (MIT), [System.CommandLine](https://github.com/dotnet/command-line-api) (MIT) and the Windows App SDK.

## Contributing

Open an issue before making a large change. Work on a branch based on `dev`, pass the tests and send your pull request to `dev`. If you touch the driver, say which virtual machine you tested it on. Do not upload certificates, keys or signed binaries.

[Back to top](#crkwvirtualaudio)
