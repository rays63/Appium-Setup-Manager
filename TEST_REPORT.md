# Appium Setup Manager: Windows Test Report

**Date:** 30 December 2026
**Current result: WORKING on Windows.** Everything the app manages is installed and detected on this PC. A session on a real device or emulator is still untested.

**First test result: FAIL.** It could not detect or install npm, Appium or the driver at all.

## Second update (31 December 2026)

All 16 original findings are now fixed on Windows. On this PC the app itself really installed the Android SDK, Appium 4.2.0, UiAutomator2 10.13.4 and Appium Inspector 2026.12.1, and saved JAVA_HOME and ANDROID_HOME. It now reports **100% environment ready**.

| Finding | Result |
|---|---|
| M3: blank winget errors | **Fixed.** The app shows winget's own message, or the exit code if there is none. "Already installed" no longer counts as a failure |
| M4: winget cannot run unattended | **Fixed, no real winget install run.** Commands now accept agreements and disable prompts; winget accepted the new options. PATH is reloaded after each install |
| L1: wrong texts | **Fixed.** Java shows as 21.0.12; the time estimate and PATH text are corrected |
| L2: Updates overstates | **Fixed.** Items that cannot be checked say "Installed" and show no "Latest" version |
| L3: unfinished controls | **Fixed.** Open folder works, Repair and Pause (which did nothing) are removed, notifications appear inside the app window, and menu items open from accessibility tools |
| New: app crashed after any update | **Fixed.** Updates changed its buttons from a background thread. A real driver update (10.13.3 to 10.13.4) now completes |
| New: updating npm did nothing, updating a driver failed | **Fixed.** Both now run a real update command |
| New: Environment and other tabs showed old values | **Fixed.** Tabs reload after an install, repair or change |
| New: installs started from two screens ran together | **Fixed.** They now wait for each other |
| New: last log lines cut off, garbled symbols | **Fixed** |
| Theme | Black and white base in dark and light, with colour for switches, statuses, errors, the log and the health percentage; Inter font, no bold text |

Unit tests: 181 of 181 pass. Release build: 0 errors, 0 warnings.

**Not tested:** a real winget install of Node.js or Java, the Open folder button, and a session on a real device or emulator. Single installs and Quick Install still have no Cancel button.

## Update: fixes and retest (30 December 2026)

C1 to C4, H1 to H5, M1 and M2 are **fixed in the source code**. Sections 1 to 7 below describe the app **before** these fixes, including their line numbers.

| Finding | Status | Before | After |
|---|---|---|---|
| C1: npm/Appium cannot start | **Fixed** | npm Missing, Appium install failed instantly | npm 11.19.1 detected; Appium 4.2.0 and UiAutomator2 10.13.3 installed from the app's own buttons |
| C2: installs killed at 30 s | **Fixed** | 45 s installer killed at 30 s | 45 s installer completes; the limit is now really 10 minutes, including Doctor's Fix |
| H4: false "Missing" results | **Fixed** | Appium Missing in 14 of 15 scans | Found in 15 of 15 scans |
| C4: Android SDK "Done" with no SDK | **Fixed, confirmed by a real install** | Installed Android Studio, never checked for an SDK | Real install took about 45 s: adb 37.0.3, emulator and build-tools 36.0.0 are all present. (A first run missed build-tools because Windows split `build-tools;36.0.0` at the semicolon; the install now also fails if any package is missing.) |
| H1: JAVA_HOME Install does nothing | **Fixed, not clicked in the app** | Only looked in the Eclipse Adoptium folder | The install step found `C:\Program Files\Java\jdk-21.0.12` and used it; if no JDK is found, it installs one |
| H3: Add to PATH damages entries | **Fixed, tested on a throwaway registry key** | `%USERPROFILE%` entries replaced with fixed text | Existing entries and value type kept; duplicates ignored |
| C3: hang after a killed driver install | **Fixed on Windows** | Every later driver command hung | Cause found: a killed Appium leaves a lock file in `~\.cache\appium\locks`. The app now removes lock files that no running program has open |
| H5: Cancel does not stop the install | **Fixed** | Program carried on in the background | A real driver install stopped 0.1 s after Cancel, left no lock files, and installed correctly on Retry |
| H2: Appium Inspector always Missing | **Fixed, final setup step not run** | No detection or install on Windows | Installs the latest release from GitHub after checking its checksum and OpenJS Foundation signature. The real download (2026.12.1, 145 MB) passed both checks and a wrong checksum was refused. The setup program itself was not run |
| Android SDK licence accepted silently | **Fixed** | Accepted without telling the user | A dialog asks first and links to the licence. Decline installs nothing and asks again next time; Accept is remembered |
| M1: History does not refresh | **Fixed** | Loaded once at startup | Reloads each time it is opened. Doctor also re-runs its checks after Install All |
| M2: failed repairs shown as "Repaired" | **Fixed, unit tests only** | Always "Repaired" | "Failed to repair" when the fix or the re-check fails. Old entries keep their old title |

- Unit tests: 166 of 166 pass (23 new). Release build: 0 errors, 0 warnings.
- Health score in the app: 22% before, **56%** after installing Appium and the driver.
- App's Doctor checks in the isolated SDK test: 8 of 9 pass. Only Appium Inspector (H2) fails.
- That test set variables only inside its own process. Saving JAVA_HOME and ANDROID_HOME permanently was not exercised.
- Appium was installed to a temporary folder for the retest, so it is **not** installed on this machine.
- A hung tool can now delay a scan by up to 30 seconds, where it used to give a wrong answer after 5.
- The new SDK download is about 640 MB instead of 1,448 MB, but may still exceed 10 minutes on a slow connection.
- Cancel is available for Install All and Retry. Single Install buttons and the Dashboard's Quick Install still have no Cancel button.
- Cancel cannot stop a setup program that Windows runs with administrator rights, such as the JDK installer started by winget.
- The cancel and licence test used stand-ins for winget and PowerShell, so that nothing was installed on this machine.
- Environment and Updates still do not reload when opened.
- C4 and H1 were fixed for Windows only. The macOS and Linux install steps are unchanged and still do not check that an SDK exists.

**Still open at that point:** M3, M4 and L1 to L3 (fixed in the second update above).

## 1. Summary

| Area | Result |
|---|---|
| Release build | Pass: 0 errors, 0 warnings |
| Unit tests | Pass: 143 of 143 |
| App launch, all 9 screens, search, theme, clean exit | Pass: no crashes |
| Detecting Node.js and Java | Pass |
| Detecting npm and Appium | **Fail** |
| Installing Appium and the driver | **Fail** |
| Doctor "Fix" | **Fail** |
| Installing JDK / Android SDK | **Expected to fail** (simulated, see section 5) |
| History screen | **Fail**: does not refresh |
| Storage scan | Pass |

There are 16 findings: 4 critical, 5 high, 4 medium and 3 low.

**Why the unit tests pass anyway:** almost all detection, installer and Doctor tests use a fake command runner that returns ready-made answers. One detection test does run the real tools, but it only checks that the scan returns 13 results without crashing. It does not check whether npm was found, so it passes even with the main failure present.

## 2. Test machine

| Item | State before testing |
|---|---|
| OS | Windows 11 Pro 10.0.26300, x64 |
| .NET SDK | 10.0.405 and 11.0.101 |
| Node.js / npm | 24.22.3 / 11.19.1 (both work in a terminal) |
| Java | Oracle JDK 21.0.12 in `C:\Program Files\Java\jdk-21.0.12` |
| JAVA_HOME, ANDROID_HOME | Not set |
| Android SDK, ADB, Appium | Not installed |

## 3. What the app showed

It reported **22% ready, 7 issues**.

| Component | App says | Actually | Correct? |
|---|---|---|---|
| Node.js | Installed | Installed | Yes |
| **npm** | **Missing** | **Installed, 11.19.1** | **No (C1)** |
| JDK | Installed | Installed | Yes |
| JAVA_HOME | Missing | Not set | Yes, but the app cannot fix it (H1) |
| ADB, ANDROID_HOME | Missing | Not installed | Yes |
| Appium, UiAutomator2 | Missing | Not installed | Yes, but would still say Missing once installed (C1) |
| Appium Inspector | Missing | Not checked on Windows | Always Missing (H2) |

## 4. Findings

How each was confirmed:
**[App]** seen in the running app. **[Real]** the project's own service classes run against real programs. **[Sim]** the same classes with one part substituted. **[Code]** read in the code, not run.

### Critical

#### C1. npm and Appium can never be started on Windows [App]

- **What happens:** npm shows as Missing although it is installed. Clicking Install for Appium fails at once:
  `An error occurred trying to start process 'npm' ... The system cannot find the file specified.`
- **Why:** on Windows these tools are `npm.cmd` and `appium.cmd`. The app starts processes with `UseShellExecute = false` and the bare name, and Windows then only looks for an `.exe`. `node` and `java` work because they are real `.exe` files.
- **Where:** [CommandRunner.cs:163](src/AppiumSetupManager.Core/Infrastructure/CommandRunner.cs#L163)
- **Affects:** Dashboard, Installation, Doctor, Updates, Quick Install.
- **Fix:** on Windows, resolve the full path with the existing `LocateExecutable`, or run through `cmd.exe /c`. Both worked in testing. Do **not** just change the name to `npm.cmd`: that was tried and failed with `Cannot find module ... npm-prefix.js`.

#### C2. Every install is killed after 30 seconds [Sim]

- **What happens:** a simulated 45-second installer was killed at 30 s, and the app reported "Installation timed out after **10 minutes**".
- **Why:** the installer sets a 10-minute limit, but `RunAsync` applies its own fixed 30-second limit first.
- **Where:** [CommandRunner.cs:21](src/AppiumSetupManager.Core/Infrastructure/CommandRunner.cs#L21), [InstallerService.cs:172](src/AppiumSetupManager.Core/Services/InstallerService.cs#L172)
- **Impact:** Android Studio is a 1,448 MB download and the JDK is 171 MB. With C1 bypassed, Appium took 22 s, and the driver install was killed at 30 s in both attempts (it took 24 s when run alone).
- **Fix:** let the caller pass a timeout. Keep it short for version checks and at least 10 minutes for installs; Android Studio may need more.

#### C3. A killed driver install can leave Appium hanging [Real]

- **What happens:** after a driver install was interrupted, `appium driver list` did not finish within 40 to 80 seconds. This happened in all 3 Appium home folders where an install was killed. Healthy folders answered in about 2 s.
- **Why:** C2 triggers it by killing the install part-way. The exact cause inside Appium 4.2.0 was not found in this first test (it was found later, see the update above). Deleting the leftover `.install.lock` did not help, nor did moving `node_modules` away. A new Appium home folder worked.
- **Impact:** fixing C1 without C2 could make things worse, because the driver install would then start and be killed.
- **Fix:** fix C1 and C2 together.

#### C4. "Android SDK" is marked Done when there is no SDK [Sim]

- **What happens:** with a simulated successful install, the app reported **Done** and set ANDROID_HOME and PATH to folders that do not exist.
- **Why:** the Windows command installs Android *Studio*. The SDK itself is normally downloaded by Android Studio's first-run wizard. The app does not check that the folder exists.
- **Where:** [InstallCatalog.cs:93](src/AppiumSetupManager.Core/Services/InstallCatalog.cs#L93), [InstallerService.cs:209](src/AppiumSetupManager.Core/Services/InstallerService.cs#L209)
- **Fix:** install the Android command-line tools and run `sdkmanager "platform-tools"`. Only report Done once `adb` is present.

### High

#### H1. JAVA_HOME "Install" does nothing [App]

- **What happens:** clicking it runs no install, shows no message, and JAVA_HOME stays Missing.
- **Why:** the JDK step is skipped because Java exists. The fallback then only searches `C:\Program Files\Eclipse Adoptium`, but this JDK is in `C:\Program Files\Java`.
- **Where:** [WindowsAdapter.cs:12](src/AppiumSetupManager.Core/Platform/WindowsAdapter.cs#L12)
- **Fix:** also search the `Java`, `Microsoft`, `Zulu` and Android Studio `jbr` folders, and show a message when nothing is found.

#### H2. Appium Inspector can never be found or installed on Windows [App]

- **What happens:** it is always Missing, its Install button does nothing, and Doctor marks it Critical. The health score can never reach 100%.
- **Why:** detection only checks the macOS `/Applications` folder, and there is no Windows install command.
- **Where:** [DetectionService.cs](src/AppiumSetupManager.Core/Services/DetectionService.cs), [DoctorService.cs:329](src/AppiumSetupManager.Core/Services/DoctorService.cs#L329), [InstallCatalog.cs:138](src/AppiumSetupManager.Core/Services/InstallCatalog.cs#L138)
- **Fix:** add Windows detection and install, or mark it Not Applicable on Windows.

#### H3. Adding to PATH damages existing entries [Real, on a temporary variable]

- **What happens:** entries such as `%USERPROFILE%\...` are permanently replaced with fixed text, and the registry type changes from `ExpandString` to `String`. This machine's PATH has two such entries. Your real PATH was not touched.
- **Why:** the app reads the expanded PATH and writes it back.
- **Where:** [EnvironmentVariableManager.cs:75-81](src/AppiumSetupManager.Core/Infrastructure/EnvironmentVariableManager.cs#L75-L81)
- **Fix:** read the registry value with `DoNotExpandEnvironmentNames` and write it back as `ExpandString`.

#### H4. The 5-second scan limit gives false "Missing" results [Sim]

- **What happens:** with C1 bypassed and Appium installed, launching the app's five scans together reported Appium Missing in 14 of 15 results. If the first Appium call takes over 5 s, the whole scan fails.
- **Why:** all checks share one 5-second limit, Appium takes about 2 s to start even when idle, and five screens scan at once.
- **Where:** [DetectionService.cs:61](src/AppiumSetupManager.Core/Services/DetectionService.cs#L61), [DoctorService.cs:45](src/AppiumSetupManager.Core/Services/DoctorService.cs#L45)
- **Note:** hidden today by C1. It will appear as soon as C1 is fixed.
- **Fix:** share one scan between screens, use a limit per check (15 to 20 s), and show "Timed out" separately from "Missing".

#### H5. Cancel does not stop the running program [Real]

- **What happens:** a cancelled command was still running 3 seconds later. A cancelled install would carry on in the background.
- **Why:** the process is only killed on timeout, not when the user cancels.
- **Where:** [CommandRunner.cs:59](src/AppiumSetupManager.Core/Infrastructure/CommandRunner.cs#L59)
- **Fix:** kill the process tree on cancel too. Consider C3 when cancelling a driver install.

### Medium

#### M1. History does not refresh [App]

A failed Appium install was saved to `history.json`, but the screen still said "No activity yet". It loads only once, at startup ([HistoryViewModel.cs:34](src/AppiumSetupManager/ViewModels/HistoryViewModel.cs#L34)). Doctor, Environment and Updates also have no reload when opened, so they can show old results after an install [Code].
**Fix:** reload when the screen opens.

#### M2. Failed repairs are recorded as "Repaired" [App]

Doctor's Fix for Appium failed, but History recorded "Repaired Appium" ([DoctorService.cs:96](src/AppiumSetupManager.Core/Services/DoctorService.cs#L96)).
**Fix:** choose the title from the re-check result.

#### M3. winget failures show a blank error [Real]

winget writes errors to standard output, but the app shows only standard error. A failed test install returned `No package found...` on output and nothing on error ([InstallerService.cs:200](src/AppiumSetupManager.Core/Services/InstallerService.cs#L200)).
**Fix:** fall back to standard output and the exit code.

#### M4. winget setup is not suited to unattended use [Code]

- Commands lack `--accept-package-agreements`, `--accept-source-agreements` and `--disable-interactivity`. Android Studio does have a licence agreement, and the app has no way to answer a prompt.
- After installing Node.js, the app never re-reads PATH, so the npm step in the same Quick Install would probably not find it.

**Fix:** add the flags, and reload PATH from the registry after each install.

### Low

| ID | Finding | Confirmed |
|---|---|---|
| L1 | **Wrong text.** Java shows as `vjava version "21.0.12"...`. "Est. 1–2 min" is unrealistic for a download of over 1.4 GB. The PATH card mentions a "shell profile", which Windows does not use. | App |
| L2 | **Updates overstates.** It says "everything is up to date", but for Node.js and Java it just repeats the installed version as "Latest". winget offers Node.js LTS 26.15.1. npm (12.2.3 is available) is left out because of C1. | App |
| L3 | **Unfinished controls.** Open folder, Repair and Pause are always disabled. The notification switches save but do nothing (the README roadmap says so). Selecting a menu item through Windows accessibility tools highlights it without opening the screen. | App / Code |

## 5. Not tested

- **Real winget installs** of Android Studio, the JDK and Node.js. They would change the whole system, so C2 and C4 used stand-ins and M4 comes from the code.
- **Quick Install / Install All**, for the same reason.
- **Saving, restoring or rolling back** environment variables, and **deleting** storage items, in the running app.
- **Real device or emulator** automation, macOS, Linux and Windows ARM64.

## 6. Recommended fix order

1. **C1 + C2 + H4 together.** Fixing C1 alone exposes the other two and risks C3.
2. **C4 and M4**, so the Android SDK really installs.
3. **H3**, before anyone uses Add to PATH.
4. **H1, H2, H5**, then **M1 to M3**, then the low items.
5. **Add Windows tests that start real programs**: run `npm --version` through the real `CommandRunner`, and check that a 45-second command survives an install timeout. The first would have caught C1.

**Ready to retest when:** npm shows Installed, Appium and UiAutomator2 install from the app and still show Installed after a restart, `adb version` works, and Doctor reaches 100%.

## 7. Changes made to this machine

- **Source code:** not changed by the first test; later changed by the fixes in the update above. Builds ran in a temporary copy.
- **PATH, JAVA_HOME, ANDROID_HOME and global npm packages:** checked afterwards, unchanged.
- **Also left behind by the later SDK tests:** `%USERPROFILE%\.android` (about 259 MB, created by Google's Android tools) and an empty `%USERPROFILE%\.cache\appium\locks` folder.
- **Left behind:** `%USERPROFILE%\.appiumsetupmanager` (the app's own logs, settings and two test history entries), plus normal npm, NuGet and .NET first-run files, including a local ASP.NET development certificate that is not trusted.
