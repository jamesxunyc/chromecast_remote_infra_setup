# Chromecast Remote IR Configurator (Windows)

A native Windows desktop utility for configuring the **Infrared (IR)** buttons (**Power**, **Volume Up**, **Volume Down**, **Mute**, and **Input / Star**) on a Bluetooth-paired **Chromecast with Google TV / Google TV Voice Remote** directly from a Windows PC — without needing a Chromecast dongle.

## Use Case

This program is especially useful when you want to use a Chromecast / Google TV remote with a **3rd-party Android TV box** (such as an NVIDIA Shield, Xiaomi/Mi Box, or generic Android TV/Google TV device) or a **PC / HTPC** where Google's built-in Chromecast IR setup menu is unavailable. You can pair the remote to your Windows PC, configure its infrared Power, Volume, Mute, and Input/Star settings here, and those IR codes remain stored in the remote's onboard flash memory even after you re-pair and use the remote with your Android TV box.

## Supported Remotes

- **Google Chromecast Voice Remote** (`G9N9N`, `G454V`, VID `0x18D1` / PID `0x9450`, `0x9451`)
- **Google TV Streamer / Android TV G10 & G20 reference remotes** exposing the Google IR-over-BLE GATT Service (`D343BFC0-5A21-4F05-BC7D-AF01F617B664`)

## Quick Start

1. **Pair the remote to Windows** via **Windows Settings > Bluetooth & devices > Add device > Bluetooth** (hold **Back + Home** on the remote until the LED pulses).
2. Download `ChromecastRemoteIR.exe` from [GitHub Releases](../../releases) (or build it locally from source with `.\build.ps1`) and run `ChromecastRemoteIR.exe`.
3. Wake the remote by pressing any button, click **Refresh** if needed, select **Google TV Remote**, and click **Connect**.
4. In **Brand Setup**, pick your TV (or Soundbar / AV Receiver), choose a code set, and click **Apply & Program Now**.
   - **Mixed setup (TV + Soundbar)**: Apply your TV code set with scope **Power & Input/Star Only**, then select your Soundbar/AVR brand with scope **Volume+, Volume- & Mute Only**, and click **Program Remote**.
   - **5th button on newer remotes**: Check **5th button uses Star / Magic keycode (0x0139)** if your remote has a Star (`★`) button instead of `Input`.

## Custom IR & Import Options

- **Protocol Generator**: Generate IR waveforms directly for NEC, NECext, Samsung32, Sony SIRC (12/15/20), RC5, RC6, Panasonic Kaseikyo, RCA, JVC, and Sharp/Denon.
- **Pronto Hex Converter**: Paste standard `0000 ...` Pronto Hex codes (with optional **Force Repeat** for volume keys).
- **Flipper Zero `.ir` Importer**: Load `.ir` files (both `parsed` and `raw` entries) and auto-map signals by button name.
- **Profiles & Per-Remote Memory**: Save/load JSON configurations, reset all buttons back to Bluetooth HID (`Reset All Buttons to BLE Only`), or temporarily suppress IR (`D343BFC4`). Whenever you program or reset a remote, the app also caches its configuration under `%LocalAppData%\ChromecastRemoteIR\devices\<MAC>.json` and restores it automatically on future connects.
- **Note on Pre-Existing Chromecast Profiles**: Google's IR-over-BLE GATT service (`D343BFC1..D343BFC5`) is write-only on the remote hardware, so IR codes flashed earlier by a Chromecast dongle cannot be read back over Bluetooth. On remotes that support `IR_KEY_EVENT` (`D343BFC5` Notify), pressing an externally programmed IR button while connected flags it in the UI; otherwise, programming once from this PC records the profile for automatic recall.

## Build & Verify

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This builds `bin\ChromecastRemoteIR.exe` and `bin\Tests.exe` using the built-in Windows .NET Framework 4.8 C# compiler (`csc.exe`) and runs the protocol & database test suite.

CLI diagnostics:
- `.\bin\ChromecastRemoteIR.exe --probe` — Read-only BLE hardware & GATT characteristic probe (does not modify remote flash).
- `.\bin\ChromecastRemoteIR.exe --smoke-test` — Headless WPF layout verification.
