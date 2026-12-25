# CrkwVirtualAudio: marcha atrás · Rollback

[Español (es-ES)](#español-es-es) · [English (en-GB)](#english-en-gb)

---

## Español (es-ES)

Lee esto **antes** de instalar el controlador. Va de lo más sencillo a lo más drástico: para en cuanto un paso funcione.

Nada de lo que hace CrkwVirtualAudio cambia el modo de prueba, el arranque seguro ni la integridad de memoria, así que no hay nada de eso que deshacer. El controlador arranca bajo demanda, nunca al principio del arranque de Windows, y por eso es muy poco probable que impida arrancar.

### Antes de instalar

1. Prueba en una máquina virtual con un punto de control.
2. En un equipo real, crea un punto de restauración y ten a mano la clave de BitLocker, si lo usas.
3. Mira lo que se haría, sin cambiar nada: `crkwaudio instalar --simular`.

### 1. Si la instalación falla

No tienes que hacer nada: se deshacen solos los pasos anteriores, en orden inverso. Cada paso queda anotado en `%ProgramData%\CrkwVirtualAudio\journal.json`. Si la consola termina con el código 7, algo no se ha podido quitar: sigue con el punto 2.

### 2. Desinstalar con la consola

Abre una consola como administrador:

```powershell
crkwaudio desinstalar
```

Quita el dispositivo, su paquete y su servicio, y comprueba que no queda nada. Se puede repetir sin peligro.

### 3. Desinstalar a mano

En una consola como administrador, busca el dispositivo y quítalo:

```powershell
pnputil /enum-devices /class MEDIA /deviceids
pnputil /remove-device /deviceid "ROOT\CrkwVirtualAudio"
```

Busca el paquete cuyo nombre original es `crkwvirtualaudio.inf` y apunta su nombre publicado, como `oem42.inf`:

```powershell
pnputil /enum-drivers /class MEDIA
```

Bórralo, con **tu** número en lugar de 42. Comprueba dos veces que es el de CrkwVirtualAudio:

```powershell
pnputil /delete-driver oem42.inf /uninstall
```

Si queda el servicio:

```powershell
sc.exe delete CrkwVirtualAudio
```

También se puede sin consola: **Administrador de dispositivos** > *Dispositivos de sonido, vídeo y juegos* > *CrkwVirtualAudio* > *Desinstalar el dispositivo*, con la casilla de eliminar el controlador marcada. En las primeras versiones se llama *CroketWorld Virtual Audio*.

### 4. Si el sonido sale por otro sitio

Windows puede elegir el dispositivo nuevo como predeterminado. La instalación avisa, pero no lo cambia, porque Windows no ofrece a los programas una forma pública de hacerlo. Ve a **Configuración > Sistema > Sonido** y elige tu altavoz y tu micrófono de siempre.

### 5. Si Windows arranca pero falla

Entra en modo seguro: mantén pulsada **Mayús** mientras eliges *Reiniciar* y sigue por *Solucionar problemas > Opciones avanzadas > Configuración de inicio > Reiniciar*. Elige *Modo seguro* y repite el punto 3.

### 6. Si Windows no arranca

1. Entra en el Entorno de recuperación (WinRE). Aparece solo tras varios arranques fallidos, o desde un USB de instalación de Windows con *Reparar el equipo*.
2. Si tienes un punto de restauración: *Solucionar problemas > Opciones avanzadas > Restaurar sistema*.
3. Si no, abre *Símbolo del sistema*. La unidad de Windows puede tener otra letra; esta orden enseña las que hay:

   ```bat
   echo list volume | diskpart
   ```

4. Con la letra correcta en lugar de `C:`, busca el paquete y quítalo:

   ```bat
   dism /Image:C:\ /Get-Drivers /Format:Table
   dism /Image:C:\ /Remove-Driver /Driver:oem42.inf
   ```

5. Reinicia y, ya en Windows, ejecuta `crkwaudio desinstalar` para quitar lo que quede.

### 7. Comprobar que no queda nada

```powershell
crkwaudio estado
pnputil /enum-devices /class MEDIA
pnputil /enum-drivers /class MEDIA
```

Quedan dos cosas inofensivas: el registro de instalación en `%ProgramData%\CrkwVirtualAudio`, que puedes borrar, y la memoria que guarda Windows de los altavoces y micrófonos que ha conocido, como con cualquier dispositivo desconectado.

### Si activaste el modo de prueba

CrkwVirtualAudio nunca lo activa. Si lo hiciste tú, desactívalo como administrador y reinicia:

```powershell
bcdedit -set TESTSIGNING OFF
```

### Fuentes

Órdenes comprobadas en la documentación de Microsoft, indicada al final.

---

## English (en-GB)

Read this **before** installing the driver. It goes from the simplest option to the most drastic one: stop as soon as a step works.

Nothing CrkwVirtualAudio does changes test mode, Secure Boot or memory integrity, so there is nothing of that sort to undo. The driver starts on demand, never early in the Windows boot, so it is very unlikely to prevent Windows from starting.

### Before installing

1. Try it in a virtual machine with a checkpoint.
2. On a real computer, create a restore point and keep your BitLocker key to hand, if you use it.
3. See what would be done, without changing anything: `crkwaudio install --dry-run`.

### 1. If the installation fails

You need do nothing: the previous steps are undone automatically, in reverse order. Each step is recorded in `%ProgramData%\CrkwVirtualAudio\journal.json`. If the console exits with code 7, something could not be removed: carry on with point 2.

### 2. Uninstalling with the console

Open a console as administrator:

```powershell
crkwaudio uninstall
```

It removes the device, its package and its service, and checks that nothing is left. It is safe to repeat.

### 3. Uninstalling by hand

In a console running as administrator, find the device and remove it:

```powershell
pnputil /enum-devices /class MEDIA /deviceids
pnputil /remove-device /deviceid "ROOT\CrkwVirtualAudio"
```

Find the package whose original name is `crkwvirtualaudio.inf` and note its published name, such as `oem42.inf`:

```powershell
pnputil /enum-drivers /class MEDIA
```

Delete it, with **your** number instead of 42. Check twice that it is the CrkwVirtualAudio one:

```powershell
pnputil /delete-driver oem42.inf /uninstall
```

If the service is still there:

```powershell
sc.exe delete CrkwVirtualAudio
```

You can also do it without a console: **Device Manager** > *Sound, video and game controllers* > *CrkwVirtualAudio* > *Uninstall device*, with the box to remove the driver ticked. In the first versions it is called *CroketWorld Virtual Audio*.

### 4. If the sound comes out somewhere else

Windows may choose the new device as the default. The installation warns you but does not change it back, because Windows offers programs no public way of doing so. Go to **Settings > System > Sound** and choose your usual speaker and microphone.

### 5. If Windows starts but misbehaves

Enter safe mode: hold down **Shift** while choosing *Restart*, then go to *Troubleshoot > Advanced options > Startup Settings > Restart*. Choose *Safe Mode* and repeat point 3.

### 6. If Windows does not start

1. Enter the Recovery Environment (WinRE). It appears by itself after several failed starts, or from a Windows installation USB drive with *Repair your computer*.
2. If you have a restore point: *Troubleshoot > Advanced options > System Restore*.
3. Otherwise, open *Command Prompt*. The Windows drive may have another letter; this command shows the ones available:

   ```bat
   echo list volume | diskpart
   ```

4. With the right letter instead of `C:`, find the package and remove it:

   ```bat
   dism /Image:C:\ /Get-Drivers /Format:Table
   dism /Image:C:\ /Remove-Driver /Driver:oem42.inf
   ```

5. Restart and, once in Windows, run `crkwaudio uninstall` to remove whatever is left.

### 7. Checking that nothing is left

```powershell
crkwaudio status
pnputil /enum-devices /class MEDIA
pnputil /enum-drivers /class MEDIA
```

Two harmless things remain: the installation journal in `%ProgramData%\CrkwVirtualAudio`, which you may delete, and the record Windows keeps of the speakers and microphones it has seen, as with any unplugged device.

### If you turned on test mode

CrkwVirtualAudio never turns it on. If you did, turn it off as administrator and restart:

```powershell
bcdedit -set TESTSIGNING OFF
```

---

### Fuentes · Sources

- [PnPUtil command syntax](https://learn.microsoft.com/windows-hardware/drivers/devtest/pnputil-command-syntax)
- [DISM driver servicing command-line options](https://learn.microsoft.com/windows-hardware/manufacture/desktop/dism-driver-servicing-command-line-options-s14)
- [Windows startup settings](https://support.microsoft.com/windows/windows-startup-settings-1af6ec8c-4d4a-4b23-adb7-e76eef0b847f)
- [The TESTSIGNING boot configuration option](https://learn.microsoft.com/windows-hardware/drivers/install/the-testsigning-boot-configuration-option)
