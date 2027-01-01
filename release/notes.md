Windows x64 beta for copying N64 ROMs and companion files over USB to the SummerCart64 microSD card.

- Install or update the SummerCart64 on-screen menu over USB, with an existing-menu backup and a byte-for-byte readback check before replacement.
- Check the cartridge compatibility warnings when selecting and confirming menu and firmware updates.
- Update cartridge firmware with a mandatory, timestamped backup before every flash. Failed backup or verification stops the update. Cancelling after backup keeps the file.
- Select a ROM and its companion files together, including files with unknown extensions or no extension. Folder scans include all file types.
- Review the queue, skip duplicate names and stop after the current file.
- Run offline with the embedded SummerCart64 deployer 2.20.2.

Extract the **windows-x64.zip** asset and launch **SummerCartUSB.exe**. Choose the SD destination for each batch, including nested folders such as /Games/Homebrew. The default is the card root. An existing file with the same name may be replaced.

The Windows build and embedded deployer have been smoke-tested. Simulated tests cover backup failure, invalid backups, cancellation, repeat updates and update failure. Menu tests cover first install, replacement, backup failure, cancellation, corrupt uploads and rollback. Physical ROM transfers, menu installations and firmware updates are still unverified.

[Bundled deployer source, v2.20.2](https://github.com/Polprzewodnikowy/SummerCart64/tree/v2.20.2)
