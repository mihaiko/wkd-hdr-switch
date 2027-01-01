# Releasing

Push a version tag and GitHub does the rest: it builds both zips and publishes the release.

## 1. Bump the version

Edit `src/WkdHdrSwitch.csproj` and update all three to the new version (keep them in sync):

```xml
<Version>0.X.Y</Version>
<AssemblyVersion>0.X.Y.0</AssemblyVersion>
<FileVersion>0.X.Y.0</FileVersion>
```

The first one is what shows in the About panel; the other two are what Windows surfaces in the EXE's Properties dialog. Set the same number in the first `assemblyIdentity` line of `src/app.manifest`. The build stops if it's different.

Also check the .NET version. The app targets .NET 10, which Microsoft supports until November 14, 2028 ([support dates](https://dotnet.microsoft.com/platform/support/policy/dotnet-core)). Move to a newer LTS release before then, in the project file and in `.github/workflows/release.yml`. The latest patch goes into the portable zip by itself.

## 2. Write the release text

Put it in `release-notes/0.X.Y.md`: what's new, one bullet per notable change, no marketing voice. Leave out the title and the checksums, GitHub adds both.

## 3. Try it, then commit, tag and push

Pushing the tag publishes the version, so try the app before. The zips for that come from your own PC, see below.

```powershell
git add -A
git commit -m "Release v0.X.Y"
git push
git tag v0.X.Y
git push origin v0.X.Y
```

You can follow it under *Actions* on GitHub. It runs `build-release.ps1` from this folder.

GitHub builds both zips, starts both versions once and publishes the release with your text and the checksums. After a few minutes it's at `github.com/mihaiko/wkd-hdr-switch/releases/latest`, which is also where the README's *Download* section leads.

If a step fails, nothing is published. Fix it, then push the tag again:

```powershell
git push origin :refs/tags/v0.X.Y
git tag -d v0.X.Y
git tag v0.X.Y
git push origin v0.X.Y
```

Don't change a tag once its release is out. People may already have the files.

## Building the zips on your own PC

```powershell
powershell -ExecutionPolicy Bypass -File build-release.ps1
```

This makes the same two zips in this folder and prints their checksums. Expected sizes:
- `publish\fdd-0.X.Y` -> 4 files, ~320 KB unpacked
- `publish\portable-0.X.Y` -> ~270 files, ~123 MB unpacked

Keep the `WKD-HDR-Switch-<version>-(fdd|portable).zip` names across releases so users can diff filenames between versions.

**Antivirus during the build.** Bitdefender (and similar) may scan the `WkdHdrSwitch.exe` files in `publish\` as they're written, and occasionally lock or quarantine one. Symptoms:
- *"Access to the path ... is denied"* on the apphost copy step.
- *"Unable to access file during bundling"* during single-file packaging.

Add the project folder to the AV's exclusions list during release builds, or restore the file from quarantine and submit it as a false positive to the AV vendor.

**Don't commit `publish\`.** It's gitignored, but `git status` after a build is worth a glance to confirm.

**If you change the publish format** (e.g. switch back to single-file once code-signing is in place), update the README's Build section to match.
