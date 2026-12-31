# CrkwVirtualAudio user guide

[Back to the README](../README.md#english-en-gb) · [Español (es-ES)](guia-usuario.es-ES.md)

CrkwVirtualAudio adds to Windows 11 a speaker that plays nowhere and a microphone that returns whatever is played on it. This guide explains how to use it with the application and with the console.

> [!WARNING]
> The driver is not signed by Microsoft yet: Windows only loads it with a test signature and in test mode. Install it only in a virtual machine. Everything else (seeing the state, the tone, measuring and recording with your own speakers and microphones) works without installing it.

The screenshots come from Windows Sandbox, where the driver cannot be installed. That is why none of them shows the cable installed. That Windows was in Spanish, so the name of its speaker, 'Audio remoto', is too.

**Contents:** [Getting started](#getting-started) · [The window](#the-window) · [Installing the driver](#installing-the-driver) · [Using the cable](#using-the-cable) · [Testing the sound](#testing-the-sound) · [Uninstalling](#uninstalling) · [Keyboard and accessibility](#keyboard-and-accessibility) · [The console](#the-console) · [If something fails](#if-something-fails)

## Getting started

No version has been published yet: [build the application](../README.md#building). The result is left in `artifacts\app`.

1. Copy the whole folder wherever you like. The application, the console and the driver must stay together.
2. Open `CrkwVirtualAudio.exe`. You do not need to be an administrator.

If it does not open, install [.NET 11](https://dotnet.microsoft.com/download/dotnet/11.0) and the [Windows App Runtime](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads), or build it with `-SelfContained`, which already includes them.

## The window

![The window when it opens, with the state of the driver and of Windows](img/guia/en-inicio.png)

- **Language** and **Theme** are changed at the top and are remembered. *System* follows the Windows theme.
- **Driver** says whether it is installed and how Windows is set up.
- **Test the sound** is below: scroll down with the wheel or with the Tab key.
- Messages always appear at the bottom, wherever you are.
- **Refresh** reads the state and the list of speakers and microphones again. Press it after connecting or removing one.

![The window with the dark theme](img/guia/en-oscuro.png)

## Installing the driver

> [!IMPORTANT]
> First read [how to roll back](ROLLBACK.md#english-en-gb) and the explanation about [signing](../README.md#requirements-and-signing).

1. In **Driver folder**, leave the one already there. To use another one, press **Change…**.
2. Press **Install…**. It first checks whether it can be done; nothing is changed yet.
3. If it can, it shows the steps. Press **Install** and accept the administrator prompt from Windows.
4. When it finishes, the window shows every step. If one fails, the previous ones are undone.

On a computer that is not a virtual machine you also have to tick *I accept installing a test driver on this computer*.

If it cannot be installed, it says why and changes nothing:

![Message: it cannot be installed because the driver is not signed](img/guia/en-rechazo.png)

## Using the cable

In Windows, the CrkwVirtualAudio device appears as **CroketWorld Virtual Audio**. With the driver installed, to take the sound of one program to another:

1. In the program that plays, choose **Speakers (CroketWorld Virtual Audio)**. If it does not let you choose, do it in Settings > System > Sound > Volume mixer.
2. In the program that listens or records, choose **Microphone (CroketWorld Virtual Audio)**.

What goes through the cable cannot be heard. If you are left without sound after installing, choose your speaker again in Settings > System > Sound.

## Testing the sound

Choose a device in **Speaker or microphone**. Until then the buttons are disabled. If CrkwVirtualAudio is installed, it is already chosen. **Current level** moves with whatever is playing.

> [!CAUTION]
> If you choose a real speaker, the tone can be heard. Start with a low volume.

**Test tone.** Choose the frequency (20 to 20,000 Hz), the volume (0 to 50%) and the length (0.1 to 60 s), and press **Test tone**.

**Measuring the level.** Type the seconds in **Record or measure** and press **Measure the level**. When it finishes it gives the peak level. For a speaker it measures what is playing; for a microphone, what comes in.

**Recording.** Choose the folder with **Choose…** and press **Record**. Every recording is a new WAV file named with the date and time; none is ever overwritten.

![Recording finished: the message says where the file is and its peak level](img/guia/en-grabada.png)

**Stop** ends whatever is running. If you were recording, what was recorded up to then is kept.

## Uninstalling

1. Close the programs that use the cable.
2. Press **Uninstall…**, review the steps, confirm and accept the administrator prompt.

It removes the device, the driver and its service, and checks that nothing is left. If Windows needs a restart to finish, it says so. Delete the application folder afterwards, not before.

## Keyboard and accessibility

- `Tab` and `Shift+Tab` go through every control; `Space` presses the button and `Esc` closes the dialogs.
- `Alt` shows the letter of each button. `Alt` and the letter press it.

| Letter | Button | Letter | Button |
|---|---|---|---|
| `C` | Change… | `T` | Test tone |
| `I` | Install… | `E` | Choose… |
| `U` | Uninstall… | `R` | Record |
| `F` | Refresh | `M` | Measure the level |
| | | `S` | Stop |

![The letters of the buttons, after pressing Alt](img/guia/en-letras.png)

Every control has a name for screen readers, and the window respects the high-contrast themes of Windows.

## The console

`crkwaudio.exe` does the same as the application and is in the same folder. Open a terminal there:

```powershell
.\crkwaudio status
.\crkwaudio devices
.\crkwaudio tone --device "Speakers" --volume 0.05
.\crkwaudio meter --microphone --device "Microphone" --seconds 5
.\crkwaudio record test.wav --device "Speakers" --seconds 10
.\crkwaudio install --dry-run
```

- In `--device` part of the name is enough, if only one matches. Without that option CrkwVirtualAudio is used.
- `Ctrl+C` stops the tone, the measurement or the recording, and keeps what was recorded.
- `install` and `uninstall` need an administrator terminal. With `--dry-run` they change nothing.
- `--language en` or `es` changes the language, and `--json` gives the result for other programs.
- `.\crkwaudio --help` shows every command; `.\crkwaudio tone --help`, the options of one.

The README has the [full list](../README.md#console) and the exit codes.

## If something fails

| Message | What to do |
|---|---|
| The driver is not signed and Windows would not load it | This is normal if you built it yourself. Read [Requirements and signing](../README.md#requirements-and-signing) |
| CrkwVirtualAudio.inf is missing from… | The chosen folder is not the driver one. Choose the `driver` folder that comes with the application |
| Windows is waiting for a restart | Restart and try again |
| There is already an installation or remains | Uninstall and install again |
| No active speakers or microphones | Connect or enable one in Settings > System > Sound and press **Refresh** |
| The device has been disconnected or has changed | Press **Refresh** and choose it again |
| Windows does not allow the microphone to be used | Allow it in Settings > Privacy & security > Microphone, for desktop apps too |
| You do not have permission to save in… | Choose another folder |
| It failed and something is left | Press **Uninstall…**. If that is not enough, follow [ROLLBACK.md](ROLLBACK.md#english-en-gb) |
