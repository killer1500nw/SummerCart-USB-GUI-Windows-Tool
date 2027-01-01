# SummerCart USB

A portable Windows app for copying Nintendo 64 ROMs and companion files to the microSD card in a SummerCart64 through USB. The Windows executable includes sc64deployer 2.20.2 and works offline.

![ROM transfer queue with three example ROMs](docs/images/rom-transfer.png)

## Get started

1. From the GitHub release assets, download the ZIP ending in **windows-x64.zip**. Extract it and run **SummerCartUSB.exe** on 64-bit Windows with .NET Framework 4.8.
2. With the N64 powered off, leave the microSD card in the cartridge and connect the cartridge to your PC with a USB data cable.
3. Choose **Add files** and select the ROM and its companion files together, or choose **Add folder** to scan a folder and its subfolders. **All files** is the default filter and includes extensionless files.
4. Enter the destination in **SD folder**, for example **/Games/Homebrew**. Missing folders are created. Review the queue and choose **Copy to microSD**. Wait for **Transfer complete** before disconnecting.

The default destination is the card root (/). Each queued file goes directly into the selected SD folder. If a game requires a companion file in a particular subfolder, send it in a separate batch with that SD destination. Existing files with matching names may be replaced. If several queued files share a name, the first one is kept. The app skips sc64menu.n64. **Stop after current file** finishes the active write before pausing the queue.

## Update the on-screen menu

![SummerCart64 menu update window](docs/images/menu-update.png)

Connect one SummerCart64 with the N64 powered off. Open **Update menu** and use **Official menus** to find the SummerCart64 release asset named sc64menu.n64. Check the release notes for your flashcart model. A different flashcart's menu can prevent the console from loading the menu. The filename and ROM header checks cannot identify your cartridge revision.

Choose the file, click **Update menu**, and pick a backup folder on your PC. The utility saves the current menu there before asking you to confirm. On a card with no menu, it offers a first installation. It reads the staged upload back and compares it with the local file before switching the card to the new menu. If the final rename fails, the app attempts to restore the previous menu. The log shows the backup location.

## Update cartridge firmware

![SummerCart64 firmware backup and update window](docs/images/firmware-update.png)

Check the release notes for your exact cartridge model and hardware revision. An incompatible firmware image can prevent the cartridge from booting. Open **Firmware** and use **Official firmware** to get the firmware .bin for your SummerCart64. **Choose firmware** displays the file metadata. Connect one cartridge and keep that same cartridge connected throughout.

Choose **Back up and update** and select a permanent backup folder. Each attempt reads the current firmware from the cartridge into a new file, checks that it contains data and asks the deployer to read its metadata. If saving or checking fails, the app stops before flashing. After the backup succeeds, the app shows its full path and asks you to confirm. Cancelling here leaves the backup on disk. Keep USB connected until the updater finishes.

The backup contains cartridge firmware. ROMs, game saves and the contents of the microSD card are separate.

## Troubleshooting

**View log** shows the deployer's output. If the cart is missing, check the USB cable and the Windows FTDI driver. If the deployer reports a firmware mismatch, check the official SummerCart64 setup guide. The app extracts its embedded helper to your Windows temporary folder and checks its SHA-256 digest before use.

[SummerCart64 setup guide](https://github.com/Polprzewodnikowy/SummerCart64/blob/v2.20.2/docs/00_quick_startup_guide.md) | [USB driver FAQ](https://summercart64.dev/faq.html)

## Build and release

Run the following from the repository root on 64-bit Windows with Python 3.9+ and .NET Framework 4.8. The script uses the Windows Framework C# compiler, fetches the pinned upstream release archive and checks its hash. To build offline, pass the path to that archive as the first argument.

```powershell
python build.py
```

The script smoke-tests the packaged GUI and the embedded deployer without accessing a cartridge. It writes the Windows ZIP and its SHA-256 checksum under dist. Push the repository to GitHub with Actions enabled. Pushing a tag matching the version in VERSION runs the same build and creates a draft prerelease with both assets attached. Review the draft and publish it when ready.

Independent utility. The bundled deployer is maintained by the SummerCart64 project. See [third-party notices](notices/THIRD-PARTY.md).
