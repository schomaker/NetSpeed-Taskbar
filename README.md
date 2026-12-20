# NetSpeed-Taskbar

Winzige Windows-11-App, die den aktuellen Netzwerk-Upload und -Download in **Mbit/s** direkt auf der Taskleiste anzeigt.

```
↑ 0,25 Mbit/s
↓ 12,4 Mbit/s
```

- Eine einzige Datei (`NetSpeed.cs`), etwa 11 KB als EXE
- Keine Installation und keine Abhängigkeiten: Sie nutzt das in Windows enthaltene .NET Framework 4.x
- Aktualisierung jede Sekunde, Summe aller aktiven **physischen** Netzwerkadapter (WLAN, Ethernet, Mobilfunk). Virtuelle Adapter wie VPN/Tailscale, VMware oder Hyper-V werden nicht gezählt, weil ihr Verkehr sonst doppelt erscheint.
- Farben passen sich dem hellen oder dunklen Windows-Design an

## Download

Die fertige `NetSpeed.exe` gibt es unter [Releases](../../releases/latest). Herunterladen, irgendwo ablegen (z. B. `C:\Tools\NetSpeed\`) und starten. Über Rechtsklick, dann *Mit Windows starten*, wird der Autostart eingeschaltet.

## Bedienung

| Aktion | Wirkung |
|---|---|
| Ziehen mit linker Maustaste | Anzeige verschieben (Position wird gespeichert) |
| Rechtsklick auf Anzeige oder Tray-Symbol | Menü: *Mit Windows starten*, *Position zurücksetzen*, *Beenden* |
| Maus über Tray-Symbol | Werte als Tooltip |

Einstellungen liegen in `HKCU\Software\NetSpeedTaskbar`, der Autostart in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Bauen

Ohne Visual Studio, nur mit dem C#-Compiler aus Windows:

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /optimize+ /out:NetSpeed.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /win32icon:NetSpeed.ico /resource:NetSpeed.ico,NetSpeed.ico NetSpeed.cs
```

Eine fertige `NetSpeed.exe` steht nach jedem Build als Artefakt in den [GitHub Actions](../../actions).

Das Symbol `NetSpeed.ico` erzeugt `make-icon.ps1` (orangefarbener Pfeil hoch, blauer Pfeil runter).

## Hinweis

Windows 11 erlaubt keine echten Taskleisten-Erweiterungen (Deskbands) mehr. NetSpeed ist deshalb ein kleines, randloses Fenster mit transparentem Hintergrund, das immer im Vordergrund über der Taskleiste liegt. Es wird jede Sekunde wieder nach vorn geholt, falls die Taskleiste es kurz überdeckt.

## Lizenz

MIT
