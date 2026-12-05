# IcueAuraBridge – ASUS Aura RGB in Corsair iCUE, ohne Armoury Crate <a href="README.md"><img align="right" src="docs/flag-gb.svg" height="22" alt="English" title="English"></a><a href="README.de.md"><img align="right" src="docs/flag-de.svg" height="22" alt="Deutsch" title="Deutsch"></a><img align="right" src="docs/sprache.svg" height="22" alt="Sprache" title="Sprache wählen">

**Integriere ASUS-Mainboards und -Grafikkarten in iCUE, ohne Armoury Crate. So easy.**

<p align="center"><img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6" alt="Windows 10 | 11"> <a href="https://github.com/Hendrik4K/IcueAuraBridge/releases/latest"><img src="https://img.shields.io/github/v/release/Hendrik4K/IcueAuraBridge?include_prereleases&label=Version&color=8a2be2" alt="Version"></a> <img src="https://img.shields.io/badge/iCUE-4-ffcc00" alt="iCUE 4"> <img src="https://img.shields.io/badge/Armoury%20Crate-nicht%20n%C3%B6tig-555" alt="Armoury Crate nicht nötig"> <a href="LICENSE"><img src="https://img.shields.io/badge/Lizenz-GPL--2.0-blue" alt="Lizenz GPL-2.0"></a></p>

<p align="center"><img src="docs/icue-overview.gif" width="820" alt="iCUE-Startbildschirm: ASUS-Grafikkarte und ROG-STRIX-Mainboard als animierte Kacheln neben Corsair-Geräten"></p>

iCUE bringt schon ein ASUS-Plugin mit, will dafür aber Armoury Crate im Hintergrund sehen. IcueAuraBridge ist genau das eine fehlende Teil: eine kleine DLL, die sich iCUE gegenüber als ASUS Aura SDK ausgibt und die Hardware direkt über USB und den NVIDIA-Treiber ansteuert. Keine Zusatz-App, kein Tray-Symbol, kein Hintergrunddienst und keine ASUS-Software. Mainboard und Grafikkarte tauchen als ganz normale Kacheln in iCUE auf und synchronisieren mit deinen Corsair-Geräten.

<p align="center"><a href="https://github.com/Hendrik4K/IcueAuraBridge/releases/latest/download/IcueAuraBridge-Setup.exe"><img src="docs/badges/download-windows-de.svg" height="64" alt="Download für Windows 10 / 11: IcueAuraBridge-Setup.exe"></a></p>

<p align="center"><img src="docs/setup-demo-de.gif" width="820" alt="Setup-Demo: IcueAuraBridge-Setup.exe von GitHub laden, schnell einrichten, danach laufen ASUS-Mainboard und Grafikkarte im selben Farbwechsel wie Corsair-Pumpe und RAM"></p>

> **Beta.** Bisher getestet mit ROG STRIX B550-F GAMING + ASUS TUF RTX 3070 Ti. Rückmeldungen zu anderen Boards und Karten sind sehr willkommen: einfach ein Issue mit deiner `bridge.log` aufmachen.

<details>
<summary><b>🚀 Schnellstart</b></summary>

1. **Hardware prüfen** (siehe **Voraussetzungen**).
2. **Armoury Crate entfernen** mit dem *Armoury Crate Uninstall Tool* von der ASUS-Supportseite, danach neu starten. Armoury Crate und ASUS LightingService belegen dieselbe Schnittstelle wie die Bridge, beide gleichzeitig geht nicht.
3. **`IcueAuraBridge-Setup.exe`** über den blauen Knopf oben (oder unter **Releases** rechts) herunterladen und starten. Adminrechte braucht es dafür noch nicht.

   Windows zeigt eventuell zuerst **„Der Computer wurde durch Windows geschützt“**, weil die Datei nicht mit einem kostenpflichtigen Zertifikat signiert ist. Klick auf **Weitere Informationen → Trotzdem ausführen**. Zum Prüfen liegt im Release auch `IcueAuraBridge-Setup.exe.sha256`; `Get-FileHash .\IcueAuraBridge-Setup.exe` muss denselben Wert zeigen (dort in Großbuchstaben, das ist egal).
4. **Das Setup prüft deinen PC** (iCUE, ASUS-Plugin, Armoury Crate, Mainboard, Grafikkarte) und zeigt, was es tun wird. Klick auf **Schnell einrichten (empfohlen)**, oder vorher auf **Anpassen**, um Geräte, ARGB-LEDs und weiche Übergänge zu wählen. Windows fragt einmal nach Adminrechten, weil iCUE die Bridge als Systemdienst lädt.
5. **iCUE startet von selbst neu.** Das Setup wartet, bis die Bridge deine Geräte gefunden hat, und zeigt dann **Läuft.** mit allem, was gefunden wurde. In iCUE zeigt der Startbildschirm das Mainboard unter seinem Modellnamen und die Grafikkarte als **ASUS GPU: …**.
6. **Kachel anklicken → Beleuchtungseffekte.** Jede LED ist einzeln steuerbar, mit allen iCUE-Ebenen: Effekte, Beleuchtungsverknüpfung mit deinen Corsair-Geräten, Temperaturfarben, Murals. Fertig.

**Du bist ein entspannter Typ oder ein entspanntes Girl?** Dann gib einfach diesen Prompt an deinen KI-Agenten (z. B. Claude Code oder Codex auf deinem PC). Er prüft deine Hardware, findet Armoury-Crate-Reste und fragt dich bei allem, was er ändern will.

```text
Hilf mir, IcueAuraBridge (github.com/Hendrik4K/IcueAuraBridge) auf diesem Windows-PC einzurichten, damit Corsair iCUE die RGB-Beleuchtung meines ASUS-Mainboards und/oder meiner ASUS-Grafikkarte steuert, ohne Armoury Crate.
Prüfe zuerst nur und frag mich vor jeder Änderung:
1. Windows 10/11 64 Bit und Corsair iCUE 4 installiert (Dienst `iCUEDevicePluginHost`, Ordner `plugins\ASUS` im iCUE-Verzeichnis)?
2. Mainboard: Gibt es einen „AURA LED Controller“ mit VID_0B05 und PID 18F3, 1939, 19AF, 1AA6 oder 1BED (`Get-PnpDevice -PresentOnly`)?
3. Grafikkarte: Lies die PNPDeviceID aus (`Get-CimInstance Win32_VideoController`) und gleiche Geräte-ID und ASUS-Subsystem mit `src/GpuList.cs` im Repo ab. Sag mir, was davon unterstützt wird.
4. Ist Armoury Crate oder ASUS LightingService installiert oder `aura.sdk.1` schon registriert? Wenn ja, erklär mir, wie ich es mit dem „Armoury Crate Uninstall Tool“ von ASUS entferne. Deinstalliere nichts selbst.
5. Lade `IcueAuraBridge-Setup.exe` und `IcueAuraBridge-Setup.exe.sha256` aus dem neuesten GitHub-Release, vergleiche den Hash und starte das Setup nach meinem OK. Durchklicken und die Admin-Abfrage bestätigen mache ich selbst.
6. Lies danach `C:\ProgramData\IcueAuraBridge\bridge.log` und sag mir, welche Geräte gefunden wurden und wo ich sie in iCUE finde.
7. Frag mich, ob an den ARGB-Headern des Mainboards LED-Streifen oder Lüfter hängen. Wenn ja, sag mir, dass ich „IcueAuraBridge“ im Startmenü öffne, auf „Ändern“ klicke und dort die LED-Anzahl einstelle.
```

**Ändern, Reparieren, Entfernen:** Öffne **IcueAuraBridge** im Startmenü (oder starte `IcueAuraBridge-Setup.exe` noch einmal). Es zeigt, ob die Bridge geladen ist und welche Geräte sie gefunden hat, und bietet **Ändern · Reparieren · Entfernen** an. Entfernen geht auch unter **Einstellungen → Apps → Installierte Apps**. Deine Einstellungen bleiben, außer du schaltest **Einstellungen auch löschen?** ein.

**Du kommst von Version 1.0 (`install.ps1`)?** Starte einfach das neue Setup. Es erkennt die alte Installation, bietet **Auf 1.2.0 aktualisieren** an und behält deine `config.ini` (eine geprüfte Sicherung landet in `C:\ProgramData\IcueAuraBridge\backups`).

</details>

<details open>
<summary><b>💡 Was es kann</b></summary>

- **ASUS-RGB direkt in iCUE**<br>Mainboard und Grafikkarte erscheinen als eigene Geräte neben deiner Corsair-Hardware.
- **Jede LED einzeln**<br>Onboard-LEDs, beide 12-V-RGB-Header und die LEDs der Grafikkarte, jeweils mit allen Beleuchtungsebenen von iCUE.
- **Sync mit Corsair**<br>Über die Beleuchtungsverknüpfung läuft alles im Gleichtakt, inklusive Temperaturfarben und Murals.
- **Kein zweiter RGB-Stack**<br>Kein Armoury Crate, kein OpenRGB oder SignalRGB, die sich mit iCUE um dieselbe Hardware streiten.
- **Unsichtbar**<br>Keine App, kein Tray-Symbol, kein Dienst. Nur eine DLL, die iCUE bei Bedarf lädt. iCUE-Updates machen nichts kaputt, weil keine iCUE-Dateien verändert werden.
- **ARGB-Header (optional)**<br>Streifen und Lüfter an den 5-V-ARGB-Headern lassen sich per LED-Anzahl unter **Anpassen** im Setup freischalten (noch ungetestet, Feedback erwünscht).

<ins>Warum es das gibt:</ins> Wer iCUE und ein ASUS-Board hat, hört meistens: „Installier halt Armoury Crate dazu“ oder „Nimm OpenRGB statt iCUE“. Beides heißt zwei RGB-Programme, die sich um dieselbe Hardware kloppen. Dabei hat iCUE die ASUS-Anbindung längst eingebaut, ihm fehlt nur die eine ASUS-Schnittstelle, die Armoury Crate mitinstallieren würde. Genau die liefert dieses Projekt, und sonst nichts.

</details>

<details>
<summary><b>📷 Mehr Bilder</b></summary>

<p align="center"><img src="docs/icue-mainboard.png" width="400" alt="ROG STRIX B550-F GAMING in iCUE: 3 Onboard-LEDs und beide 12-V-RGB-Header"> <img src="docs/icue-gpu.png" width="400" alt="ASUS TUF RTX 3070 Ti in iCUE: 4 LEDs"></p>

<p align="center"><em>Links das Mainboard mit 3 Onboard-LEDs und beiden 12-V-RGB-Headern, rechts die Grafikkarte mit 4 LEDs.</em></p>

</details>

<details>
<summary><b>🧰 Voraussetzungen</b></summary>

| | Voraussetzung | Getestet mit |
|---|---|---|
| Mainboard | ASUS-Board mit USB-„AURA LED Controller“ (VID `0B05`, PID `18F3`, `1939`, `19AF`, `1AA6` oder `1BED`). Die meisten ASUS-Boards für AMD und Intel ab der X570-Generation. | ROG STRIX B550-F GAMING (`1939`, Firmware `AULA3-AR42-0222`) |
| Grafikkarte | ASUS GeForce RTX 30/40/50 mit ENE-RGB-Controller, eines der 149 Modelle in [`src/GpuList.cs`](src/GpuList.cs) | TUF Gaming RTX 3070 Ti V2 OC (`2482` / `1043:8812`) |

Außerdem:

- Windows 10/11, 64 Bit
- Corsair iCUE 4 (getestet mit 4.33.138)
- Für Grafikkarten: der normale NVIDIA-Treiber (bringt `nvapi64.dll` mit)
- Armoury Crate / ASUS LightingService dürfen **nicht** installiert sein

AMD-Grafikkarten, RAM-Beleuchtung und ASUS-Peripherie werden nicht unterstützt.

**Hardware prüfen** in PowerShell:

```powershell
Get-PnpDevice -PresentOnly | Where-Object InstanceId -match 'VID_0B05' | Select-Object FriendlyName, InstanceId
Get-CimInstance Win32_VideoController | Select-Object Name, PNPDeviceID
```

- **Mainboard:** Der erste Befehl sollte einen **AURA LED Controller** zeigen, dessen ID `PID_18F3`, `PID_1939`, `PID_19AF`, `PID_1AA6` oder `PID_1BED` enthält.
- **Grafikkarte:** `PNPDeviceID` sieht aus wie `PCI\VEN_10DE&DEV_2482&SUBSYS_88121043…`. `DEV_2482` ist die Karte, `SUBSYS_8812` + `1043` das ASUS-Modell. Das Paar (`0x2482…8812`) in [`src/GpuList.cs`](src/GpuList.cs) suchen.

Passt nur eins von beiden, ist das okay: Die Bridge nimmt, was sie findet.

</details>

<details>
<summary><b>⚙️ Einstellungen und Fehlersuche</b></summary>

**Einstellungen:** Startmenü → **IcueAuraBridge** → **Ändern**. Dort schaltest du Mainboard und Grafikkarte an oder aus, stellst die LED-Anzahl je ARGB-Header ein und schaltest die weichen Übergänge an oder aus. Das Setup schreibt die Datei, sichert die alte und startet iCUE neu.

Die LED-Anzahl an ARGB-Headern kann die Hardware nicht melden, also stellst du ein, wie viele LEDs der Streifen bzw. die Lüfter dort haben.

Zum Nachschauen: So schreibt das Setup `C:\ProgramData\IcueAuraBridge\config.ini` (Standardwerte). Änderst du sie von Hand, starte danach iCUE neu; kaputte Zeilen werden einzeln übersprungen und in `bridge.log` genannt.

```ini
# IcueAuraBridge settings. Easiest to change with "IcueAuraBridge" in the start menu;
# after editing by hand, restart iCUE. Broken lines are skipped and named in bridge.log.
motherboard = true
gpu = true
# LEDs on the mainboard's ARGB headers (0 = header not shown in iCUE)
argb_header_1_leds = 0
# Also try ASUS graphics cards that are not on the known list (at your own risk)
gpu_allow_unlisted = false
# Fade between iCUE's ~25 frames/s for smooth fast effects (~40 ms delay)
smoothing = true
```

**Fehlersuche** mit `C:\ProgramData\IcueAuraBridge\bridge.log`:

| Log | Bedeutung |
|---|---|
| gar kein Log | iCUEs ASUS-Plugin hat die Bridge nie geladen: IcueAuraBridge im Startmenü öffnen und **Reparieren** klicken |
| `AuraSdk created …`, aber `0 device(s)` | keine unterstützte Hardware gefunden, die Zeilen davor sagen warum (z. B. Grafikkarte nicht in der Liste) |
| `frame written …` | alles läuft, iCUE schickt Farben |

iCUEs eigenes Log (`%LOCALAPPDATA%\Corsair\CUE4\logs`) zeigt, was das ASUS-Plugin macht. **Problem melden** im Setup öffnet ein GitHub-Issue, in dem deine Systemdaten und die letzten Zeilen aus `bridge.log` schon drinstehen; du siehst alles, bevor du es abschickst.

**Was das Setup anfasst** (jede Änderung steht auch in `journal.log`, **Entfernen** nimmt sie zurück):

- `C:\Program Files\IcueAuraBridge\` mit `IcueAuraBridge.dll` und einer Kopie des Setups für spätere Änderungen
- COM-Registrierung `aura.sdk.1` / CLSID `{05921124-5057-483E-A037-E9497B523590}` in `HKLM\SOFTWARE\Classes`
- den Eintrag unter **Apps** und, wenn gewählt, einen Eintrag im Startmenü
- `C:\ProgramData\IcueAuraBridge\` für `config.ini`, `bridge.log`, `setup.log`, `journal.log` und bis zu 5 Sicherungen der `config.ini`

Fremde Software entfernt es nie. Steht Armoury Crate im Weg, sagt das Setup das und ändert nichts.

</details>

<details>
<summary><b>⚡ Technik und Sicherheit</b></summary>

```
iCUE ─▶ plugins\ASUS\asus_plugin.dll (von Corsair, signiert)
          │  CoCreateInstance("aura.sdk.1")
          ▼
        IcueAuraBridge.dll  (implementiert AuraServiceLib: IAuraSdk2, IAuraSyncDevice, IAuraRgbLight …)
          ├─▶ HID  ─▶ AURA LED Controller (Mainboard)
          └─▶ NVAPI I2C ─▶ ENE-Controller an 0x67 (Grafikkarte)
```

- **Schnittstelle:** Die Interface-IDs stammen aus ASUS' öffentlicher Aura-SDK-Doku. Die Methodenreihenfolge (vtable) ist nicht vollständig dokumentiert und wurde aus den Aufrufen in `asus_plugin.dll` 1.2.4 ermittelt, siehe [`src/AuraInterfaces.cs`](src/AuraInterfaces.cs).
- **Threading:** iCUE ruft `Apply()` aus seiner Beleuchtungsschleife auf. Die Bridge stellt das Bild nur in eine Warteschlange, ein Hintergrund-Thread schreibt es auf die Hardware (Mainboard < 1 ms, Grafikkarte ≈ 5 ms pro Bild), überspringt unveränderte Bilder, frischt alle 5 s auf und schaltet nach Fehlern oder Standby wieder in den Direktmodus.
- **Sicherheit:** Beim Erkennen bekommt das Mainboard nur Lesebefehle (Firmware, Konfigurationstabelle). Grafikkarten werden nur angesprochen, wenn ihre PCI-IDs auf der bekannten Liste stehen, und der ENE-Controller wird über seine schreibgeschützte Signatur erkannt, bevor irgendetwas geschrieben wird.

**Bekannte Grenzen**

- **Gerätebilder lassen sich nicht ändern.** iCUE prüft die Bilder des Plugins gegen SHA-256-Hashes im signierten Plugin. Die Kacheln zeigen deshalb die generischen Bilder, die iCUE mitbringt.
- Nur direkte Steuerung pro LED (das, was iCUE braucht), keine Hardware-Effekte.
- Nur mit iCUE 4 getestet.

**Selbst bauen (für Bastler):** Kein Visual Studio nötig, der C#-Compiler von .NET Framework 4 ist Teil von Windows:

```powershell
.\build.ps1            # -> bin\IcueAuraBridge.dll und bin\IcueAuraBridge-Setup.exe (die DLL steckt im Setup)
.\build.ps1 -Package   # -> dist\IcueAuraBridge-Setup.exe und die .sha256 dazu
```

In `test\` liegen Python-Skripte aus der Entwicklung: `probe_hw.py` (reiner Lese-Test der Hardware) und `hardware_test.py` (steuert die Hardware über die COM-Schnittstelle genau wie iCUEs Plugin, braucht die registrierte DLL).

</details>

## Danke und Lizenz

USB- und I2C-Protokoll, die NVAPI-I2C-Nutzung und die Liste der unterstützten Grafikkarten stammen aus dem [OpenRGB](https://gitlab.com/CalcProgrammer1/OpenRGB)-Projekt. Riesigen Dank an alle, die diese Controller entschlüsselt haben. Interface-IDs aus der [ASUS-Aura-SDK-Doku](https://www.asus.com/microsite/aurareadydevportal/).

GPL-2.0, siehe [LICENSE](LICENSE). Corsair, iCUE, ASUS, ROG, TUF, Aura und Armoury Crate sind Marken ihrer Inhaber. IcueAuraBridge ist ein privates Hobbyprojekt und steht in keiner Verbindung zu Corsair oder ASUS. Nutzung auf eigenes Risiko.
