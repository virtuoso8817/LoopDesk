# Working on LoopDesk

Use Windows x64, the .NET 10 SDK and a local checkout. Restore needs access to the configured NuGet feeds. Run these commands from the solution directory.

```powershell
dotnet restore LoopDesk.slnx
dotnet build LoopDesk.slnx -c Release --no-restore
dotnet test LoopDesk.slnx -c Release --no-build
dotnet run --project Desktop/Desktop.csproj -c Release
```

## Code map

- **Desktop** hosts WPF windows, workspace navigation and interaction. Start at App.xaml and MainWindow.xaml. Diagnostics96.cs implements F12.
- **Audio** contains playback, export and transition processing. Cursor.cs handles editor reads. Remix.cs coordinates FFmpeg. Health96.cs tracks timing and render jobs. Transition9.cs contains transition processing.
- **Checks** holds automated tests. Add a regression test when fixing a bug. Run the solution tests after changing audio or persistence behavior.

Production recordings, external sound banks, FFmpeg and generated binaries are excluded. Supply a compatible FFmpeg build with MP3 support on PATH for export tests. Some features require separately provisioned instruments or hardware. Check project references and embedded resources before moving assets.

## Release checklist

1. Record the source commit SHA, test results and intended version. Confirm the endurance test and real microphone, MIDI, playback and export checks. Re-run tests after changes.
2. Inventory libraries, FFmpeg build, audio samples, visual assets and notices. Record origin, exact version, license and redistribution terms for each. Exclude anything without clearance.
3. Build the Windows x64 MSI separately from this commit. Verify publisher identity and sign if available. Test clean offline installation, playback, sample availability, updates, uninstall and project retention.
4. Create a draft release in the LoopDesk repository. Attach the tested MSI and its SHA-256 file. Include Windows requirements, sound packs, known issues, changes, upgrade steps and signing status. Record the source commit mapping internally.
5. Download and verify the draft artifacts. Publish when ready. Test the public Releases link in a signed-out browser.

### Publish the installer when ready

Open [New release](https://github.com/virtuoso8817/LoopDesk/releases/new). Create a version tag targeting the tested source commit. Attach the final MSI and checksum as release assets, outside the source tree. Save a draft first. A test build should be marked as a pre-release. Use the exact version and filename from packaging.

From the installer folder, adapt this example to generate the checksum after signing.

```powershell
$file = 'LoopDesk-1.0.0-x64.msi'
$hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
"$hash  $file" | Set-Content -Encoding ASCII -LiteralPath "$file.sha256"
```

**Release notes template**

- Version and source commit
- Windows architecture and minimum tested version
- What's included, optional downloads and offline behavior
- Changes and known issues
- Upgrade and backup instructions
- Publisher, signing status, SHA-256 and third-party notices
- [Getting started](https://github.com/virtuoso8817/LoopDesk/blob/main/docs/LEARN.md)

For subsequent changes, work from the Git checkout or clone the repository. The initial upload script does not update existing branches.
