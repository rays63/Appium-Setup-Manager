namespace AppiumSetupManager.Core.Services;

public sealed record CatalogEntry(
    string ComponentName,
    string? MacCommand,
    string? WindowsCommand,
    string? LinuxCommand,
    bool MacOnly,
    string? PostInstallEnvVar,
    string? PostInstallPathDir,
    string? SuggestedFix,
    string? NpmPackageName = null
);

public static class InstallCatalog
{
    // Some catalog entries use a user-facing name that differs from the DetectionService probe
    // that actually verifies they're present — "JDK 21" is satisfied once the "JDK" probe reports
    // Found; "Android SDK" is satisfied once "ADB" does. Without this alias, name-matching against
    // a scan can never match these two entries (e.g. GetSkipSet in InstallerService, or the Updates
    // screen resolving a catalog entry to its ComponentStatus), so they'd be treated as never
    // installed/never updateable even when already present.
    public static readonly Dictionary<string, string> DetectionNameAlias = new(StringComparer.Ordinal)
    {
        ["JDK 21"]      = "JDK",
        ["Android SDK"] = "ADB",
    };

    // Nobody can answer a prompt here. Naming the source keeps the Microsoft Store, and its separate
    // terms, out of it.
    private const string WingetInstall =
        "winget install --exact --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity --id ";

    /// <summary>Replaced by InstallerService with the platform's Android SDK directory.</summary>
    public const string AndroidSdkPlaceholder = "{sdk}";

    // Installs the SDK itself from Google's own repository. (Android Studio is only an IDE: it fetches
    // the SDK later, from its interactive first-run wizard.) platform-tools (adb) and emulator are both
    // mandatory checks of `appium driver doctor uiautomator2`; build-tools supplies apksigner/aapt2.
    // Feeding "y" to sdkmanager accepts the Android SDK License on the user's behalf,
    // which is why InstallerService asks through ILicensePrompt before running this.
    // Runs inside powershell -Command "...", so the script must not contain double quotes.
    private const string WindowsAndroidSdkCommand =
        "powershell -NoProfile -ExecutionPolicy Bypass -Command \"" +
        "$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'; " +
        "$sdk = '" + AndroidSdkPlaceholder + "'; $manager = Join-Path $sdk 'cmdline-tools\\latest\\bin\\sdkmanager.bat'; " +
        "if (-not (Test-Path -LiteralPath $manager)) { " +
            "$tmp = Join-Path $env:TEMP ('asm-sdk-' + [guid]::NewGuid()); New-Item -ItemType Directory $tmp | Out-Null; " +
            "try { " +
                "$zip = Join-Path $tmp 'tools.zip'; " +
                "Invoke-WebRequest -UseBasicParsing 'https://dl.google.com/android/repository/commandlinetools-win-17093898_latest.zip' -OutFile $zip; " +
                "if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne '38b020bc7228564ced7ca5657410569f2528e1a64d4987d9a3eb5ca19c2fdf4a') { throw 'Android command-line tools download failed its checksum.' }; " +
                "Expand-Archive -LiteralPath $zip -DestinationPath $tmp; " +
                "$latest = Join-Path $sdk 'cmdline-tools\\latest'; " +
                "if (Test-Path -LiteralPath $latest) { throw ('Incomplete Android command-line tools found, please remove: ' + $latest) }; " +
                "New-Item -ItemType Directory -Force (Join-Path $sdk 'cmdline-tools') | Out-Null; " +
                "Move-Item -LiteralPath (Join-Path $tmp 'cmdline-tools') -Destination $latest " +
            "} finally { Remove-Item -LiteralPath $tmp -Recurse -Force } }; " +
        "$ErrorActionPreference = 'Continue'; " +
        // [char]34 is a double quote: unquoted, a .bat file splits build-tools;36.0.0 at the semicolon,
        // and sdkmanager then skips it yet still exits 0 - hence also the check of what is on disk.
        "$q = [char]34; 1..20 | ForEach-Object { 'y' } | & $manager ($q + '--sdk_root=' + $sdk + $q) 'platform-tools' 'emulator' ($q + 'build-tools;36.0.0' + $q); " +
        "if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }; " +
        "$missing = @('platform-tools\\adb.exe', 'emulator\\emulator.exe', 'build-tools\\36.0.0') | Where-Object { -not (Test-Path -LiteralPath (Join-Path $sdk $_)) }; " +
        "if ($missing) { [Console]::Error.WriteLine('Android SDK packages missing after install: ' + ($missing -join ', ')); exit 1 }; exit 0\"";

    // Appium Inspector has no winget package, so it comes from its own GitHub releases. latest.yml is the
    // release's own list of files and checksums; reading it avoids the rate-limited GitHub API.
    // Same rule as above: no double quotes inside the script.
    private const string WindowsInspectorCommand =
        "powershell -NoProfile -ExecutionPolicy Bypass -Command \"" +
        "$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'; " +
        "[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12; " +
        "$base = 'https://github.com/appium/appium-inspector/releases/latest/download/'; " +
        "$arch = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64' } else { 'x64' }; " +
        "$tmp = Join-Path $env:TEMP ('asm-inspector-' + [guid]::NewGuid()); New-Item -ItemType Directory $tmp | Out-Null; " +
        "try { " +
            "$list = Join-Path $tmp 'latest.yml'; Invoke-WebRequest -UseBasicParsing ($base + 'latest.yml') -OutFile $list; " +
            "$file = [regex]::Match((Get-Content -Raw -LiteralPath $list), 'url:\\s*(\\S+-win-' + $arch + '\\.exe)\\s+sha512:\\s*(\\S+)'); " +
            "if (-not $file.Success) { throw 'The latest Appium Inspector release has no Windows installer for this PC.' }; " +
            "$setup = Join-Path $tmp 'appium-inspector-setup.exe'; Invoke-WebRequest -UseBasicParsing ($base + $file.Groups[1].Value) -OutFile $setup; " +
            "$hash = [Convert]::ToBase64String([Security.Cryptography.SHA512]::Create().ComputeHash([IO.File]::ReadAllBytes($setup))); " +
            "if ($hash -cne $file.Groups[2].Value) { throw 'Appium Inspector download failed its checksum.' }; " +
            "$signature = Get-AuthenticodeSignature -LiteralPath $setup; " +
            "if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notlike '*O=OpenJS Foundation*') { throw 'Appium Inspector download is not signed by the OpenJS Foundation.' }; " +
            "$run = Start-Process -FilePath $setup -ArgumentList '/S', '/currentuser' -Wait -PassThru; " +
            "if ($run.ExitCode -ne 0) { throw ('Appium Inspector setup failed with exit code ' + $run.ExitCode) } " +
        "} finally { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }; exit 0\"";

    public const string AppiumInspector = "Appium Inspector";
    public const string AndroidSdk = "Android SDK";

    public static readonly IReadOnlyList<CatalogEntry> All = new List<CatalogEntry>
    {
        // macOS-only prerequisites, in dependency order: Xcode CLI Tools must exist before
        // Homebrew's own installer runs, and Homebrew must exist before anything below that
        // installs via `brew`.
        new CatalogEntry(
            ComponentName:      "Xcode CLI Tools",
            MacCommand:         "xcode-select --install",
            WindowsCommand:     null,
            LinuxCommand:       null,
            MacOnly:            true,
            PostInstallEnvVar:  null,
            PostInstallPathDir: null,
            SuggestedFix:       "Run 'xcode-select --install' manually in Terminal"
        ),

        new CatalogEntry(
            ComponentName:      "Homebrew",
            MacCommand:         "/bin/bash -c \"$(curl -fsSL https://raw.githubusercontent.com/Homebrew/install/HEAD/install.sh)\"",
            WindowsCommand:     null,
            LinuxCommand:       null,
            MacOnly:            true,
            PostInstallEnvVar:  null,
            PostInstallPathDir: null,
            SuggestedFix:       "Run the official installer yourself in Terminal: https://brew.sh — needed if the automated install requires a password (sudo) prompt this app can't answer"
        ),

        new CatalogEntry(
            ComponentName:      "Node.js",
            MacCommand:         "brew install node",
            WindowsCommand:     WingetInstall + "OpenJS.NodeJS.LTS",
            LinuxCommand:       "sudo apt-get install -y nodejs",
            MacOnly:            false,
            PostInstallEnvVar:  null,
            PostInstallPathDir: null,
            SuggestedFix:       "Ensure Homebrew (macOS), winget (Windows), or apt (Linux) is available and try again"
        ),

        new CatalogEntry(
            ComponentName:      "npm",
            MacCommand:         string.Empty,
            WindowsCommand:     string.Empty,
            LinuxCommand:       string.Empty,
            MacOnly:            false,
            PostInstallEnvVar:  null,
            PostInstallPathDir: null,
            SuggestedFix:       "npm is installed with Node.js — reinstall Node.js to fix",
            NpmPackageName:     "npm"
        ),

        new CatalogEntry(
            ComponentName:      "JDK 21",
            MacCommand:         "brew install --cask temurin@21",
            WindowsCommand:     WingetInstall + "EclipseAdoptium.Temurin.21.JDK",
            LinuxCommand:       "sudo apt-get install -y temurin-21-jdk",
            MacOnly:            false,
            PostInstallEnvVar:  "JAVA_HOME",
            PostInstallPathDir: null,
            SuggestedFix:       "Ensure Homebrew (macOS), winget (Windows), or apt with Adoptium repository (Linux) is available"
        ),

        new CatalogEntry(
            ComponentName:      AndroidSdk,
            MacCommand:         "brew install --cask android-commandlinetools",
            WindowsCommand:     WindowsAndroidSdkCommand,
            LinuxCommand:       "sudo apt-get install -y android-sdk",
            MacOnly:            false,
            PostInstallEnvVar:  "ANDROID_HOME",
            PostInstallPathDir: "<platform-tools>",
            SuggestedFix:       "Ensure Homebrew (macOS) or apt (Linux) is available. On Windows, check that a JDK is installed and dl.google.com is reachable, then retry"
        ),

        new CatalogEntry(
            ComponentName:      "Appium",
            MacCommand:         "npm install -g appium",
            WindowsCommand:     "npm install -g appium",
            LinuxCommand:       "npm install -g appium",
            MacOnly:            false,
            PostInstallEnvVar:  null,
            PostInstallPathDir: null,
            SuggestedFix:       "Ensure Node.js and npm are installed, then retry",
            NpmPackageName:     "appium"
        ),

        new CatalogEntry(
            ComponentName:      "UiAutomator2 Driver",
            MacCommand:         "appium driver install uiautomator2",
            WindowsCommand:     "appium driver install uiautomator2",
            LinuxCommand:       "appium driver install uiautomator2",
            MacOnly:            false,
            PostInstallEnvVar:  null,
            PostInstallPathDir: null,
            SuggestedFix:       "Ensure Appium server is installed first",
            NpmPackageName:     "appium-uiautomator2-driver"
        ),

        new CatalogEntry(
            ComponentName:      "XCUITest Driver",
            MacCommand:         "appium driver install xcuitest",
            WindowsCommand:     null,
            LinuxCommand:       null,
            MacOnly:            true,
            PostInstallEnvVar:  null,
            PostInstallPathDir: null,
            SuggestedFix:       "Ensure Appium server is installed and Xcode CLI Tools are present",
            NpmPackageName:     "appium-xcuitest-driver"
        ),

        new CatalogEntry(
            ComponentName:      AppiumInspector,
            MacCommand:         "brew install --cask appium-inspector",
            WindowsCommand:     WindowsInspectorCommand,
            LinuxCommand:       null,
            MacOnly:            false,
            PostInstallEnvVar:  null,
            PostInstallPathDir: null,
            SuggestedFix:       "Download Appium Inspector from https://github.com/appium/appium-inspector/releases"
        ),
    };
}
