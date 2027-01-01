# Installing LoopDesk on Windows x64

1. Visit [LoopDesk releases](https://github.com/virtuoso8817/LoopDesk/releases). Read the version, Windows requirements and known issues. A pre-release is a test build.
2. Under **Assets**, download the Windows x64 MSI and its SHA-256 checksum if supplied. A ZIP of the source is for developers. If you see no MSI, wait for a published build.
3. To check a download, open PowerShell in the download folder. Replace the example filename with the exact file you downloaded.

   ```powershell
   Get-FileHash -LiteralPath '.\LoopDesk-1.0.0-x64.msi' -Algorithm SHA256
   ```

   Compare the full hash to the one published for that version. If it differs, stop. A matching hash checks file integrity. Check the publisher separately.
4. Save open projects, back them up and close LoopDesk. Double-click the MSI and follow the installer. If Windows reports an unexpected publisher or security warning, stop and verify the release before continuing.
5. Launch LoopDesk from the installed location. Start with low speaker volume. Open a short WAV in **Edit** and press **Play**. Try [your first session](LEARN.md).

## Updates and removal

Keep a backup of projects, original recordings and custom samples outside the installation folder. Follow the upgrade instructions for that release. To uninstall, find LoopDesk under Windows Settings → Apps → Installed apps. Back up your files before removal.

[Help and troubleshooting](HELP.md) · [Home](../README.md)
