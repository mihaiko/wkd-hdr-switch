# Releasing

Manual release flow. No CI; everything is built locally and uploaded by hand.

## 1. Bump the version

Edit `src/WkdHdrSwitch.csproj` and update all three to the new version (keep them in sync):

```xml
<Version>0.X.Y</Version>
<AssemblyVersion>0.X.Y.0</AssemblyVersion>
<FileVersion>0.X.Y.0</FileVersion>
```

The first one is what shows in the About panel; the other two are what Windows surfaces in the EXE's Properties dialog.

## 2. Commit and tag

```powershell
git commit -am "Release v0.X.Y"
git tag v0.X.Y
git push
git push --tags
```

If you forget `--tags`, GitHub won't know about the tag and the release flow in step 6 won't see it.

## 3. Build both publish profiles

Multi-file (single-file trips heuristic AV more often than multi-file does, so we ship multi-file):

```powershell
dotnet publish src\WkdHdrSwitch.csproj -c Release -r win-x64 `
  -p:PublishSingleFile=false -p:SelfContained=false -o publish\fdd

dotnet publish src\WkdHdrSwitch.csproj -c Release -r win-x64 `
  -p:PublishSingleFile=false -p:SelfContained=true `
  -p:PublishReadyToRun=true -o publish\sc
```

Expected sizes:
- `publish\fdd` -> 4 files, ~280 KB unpacked
- `publish\sc`  -> ~250 files, ~160 MB unpacked

## 4. Zip the folders

The whole folder needs to ship; users extract and run `WkdHdrSwitch.exe`:

```powershell
Compress-Archive -Path publish\fdd\* `
  -DestinationPath WKD-HDR-Switch-0.X.Y-fdd.zip -Force

Compress-Archive -Path publish\sc\* `
  -DestinationPath WKD-HDR-Switch-0.X.Y-portable.zip -Force
```

Naming convention: keep the `WKD-HDR-Switch-<version>-(fdd|portable).zip` pattern across releases so users can diff filenames between versions.

## 5. Hash the zips

```powershell
Get-FileHash WKD-HDR-Switch-0.X.Y-fdd.zip      -Algorithm SHA256
Get-FileHash WKD-HDR-Switch-0.X.Y-portable.zip -Algorithm SHA256
```

Paste both into the release notes so users on weird AV setups can verify they got the same bytes you uploaded.

## 6. Create the GitHub release

In a browser:

1. github.com/mihaiko/wkd-hdr-switch -> *Releases* (right sidebar) -> *Draft a new release*.
2. *Choose a tag* dropdown: pick `v0.X.Y`.
3. Title: `WKD HDR Switch v0.X.Y`.
4. Description: brief changelog (one bullet per notable change, no marketing voice). Paste the two SHA256s at the bottom under a `## Verifying` heading.
5. Drag both zip files into the *Attach binaries* area at the bottom.
6. *Publish release*.

The release page now shows up at `github.com/mihaiko/wkd-hdr-switch/releases/tag/v0.X.Y` and the README's *Download* section keeps working because it points at `/releases` (always the latest).

## Notes

**Antivirus during the build.** Bitdefender (and similar) may scan `publish\fdd\WkdHdrSwitch.exe` and `publish\sc\WkdHdrSwitch.exe` as they're written, and occasionally lock or quarantine one. Symptoms during `dotnet publish`:
- *"Access to the path ... is denied"* on the apphost copy step.
- *"Unable to access file during bundling"* during single-file packaging.

Workarounds, in order of preference:
1. Add the project folder to the AV's exclusions list during release builds.
2. Output to a fresh path the AV hasn't cached as bad: `-o publish\fdd-0.X.Y` instead of `-o publish\fdd`.
3. Restore the file from quarantine and submit it as a false positive to the AV vendor.

**Don't commit `publish\`.** It's gitignored, but `git status` after a build is worth a glance to confirm.

**If you change the publish format** (e.g. switch back to single-file once code-signing is in place), update the README's Build section to match.
