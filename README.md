# WRH Card Guard

WRH Card Guard is a BepInEx 5 mod for the H3VR2 PC port [RETUBED](https://github.com/TimBuckrue/RETUBED).

Keep the WRH extraction card safe when using the VendO recycler, even if you leave it inside a backpack.

Playtested on RETUBED 0.3.4 with H3VR2 v200609 and BepInEx 5.4.23.6.

## Install

1. Download `WRHCardGuard.dll` from the release assets or [build it from source](#build-from-source).
2. Close the game. In the RETUBED launcher's **Mods** tab, enable **Mods on**, choose **Install from PC**, and select the DLL.
3. Launch the game with the mod enabled.

For manual installation, place the DLL in `recompdata/mods/BepInEx/plugins/WRHCardGuard/` inside your RETUBED folder while the game is closed. When upgrading manually, replace the previous DLL.

To disable the mod, clear its checkbox in the **Mods** tab and restart the game. To remove it, select **Uninstall** in the launcher with the game closed.

## At the recycler

When the VendO detects a WRH card, the preview shows **WRH card protected**. The card adds nothing to the payout.

- **Loose card.** The WRH card stays in the recycling tray.
- **Card in a backpack.** The recycler removes the original card before recycling the backpack and puts it near the front of the tray.
- **Card cannot be removed safely.** The recycler stops and asks you to take the card out manually.

Other items in the tray earn their usual payout when recycled.

## Build from source

Run this from the repository folder in PowerShell, using your own RETUBED path.

```powershell
.\Build.ps1 -RetubedDir 'C:\Games\RETUBED'
```

The script uses RETUBED's bundled compiler and writes `dist/WRHCardGuard.dll`. For a numbered local build, pass `-Revision 1` to write the DLL under `dist/local-r1/`.

## Credits

This plugin was created with the help of GPT-6.2 Sol.
