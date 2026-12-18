using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MyFolderInfo.Model
{
    /// <summary>Update manifest returned by the update server.</summary>
    internal sealed class UpdateManifest
    {
        public string Version { get; set; }

        public Version ParsedVersion { get; set; }

        public Uri DownloadUrl { get; set; }

        public string Sha256 { get; set; }

        public string Notes { get; set; }

        /// <summary>Optional portable ZIP URL; present when the release ships a portable package.</summary>
        public Uri PortableUrl { get; set; }

        /// <summary>SHA-256 of the portable ZIP when <see cref="PortableUrl"/> is present.</summary>
        public string PortableSha256 { get; set; }
    }

    /// <summary>
    /// Checks an update manifest on the server, downloads the installer or portable ZIP,
    /// verifies its SHA-256 and hands off to a helper that replaces the running app.
    /// </summary>
    /// <remarks>
    /// The manifest is a small JSON document, for example:
    /// <code>
    /// {
    ///   "version": "2.1.2",
    ///   "url": "https://example.com/MyFolderInfo/MyFolderInfo-Setup-2.1.2-x64.exe",
    ///   "sha256": "…64 hex characters…",
    ///   "portableUrl": "https://example.com/MyFolderInfo/MyFolderInfo-2.1.2-win-x64-portable.zip",
    ///   "portableSha256": "…64 hex characters…",
    ///   "notes": "What changed in this release."
    /// }
    /// </code>
    /// <c>url</c> and <c>portableUrl</c> may be relative to the manifest URL. The default
    /// manifest location can be overridden with the <c>Update_Url</c> entry in Options.xml
    /// (or the MYFOLDERINFO_UPDATE_URL environment variable).
    /// A portable build (no <c>unins000.exe</c> next to the executable) updates in place from
    /// the portable ZIP when the manifest provides one, keeping the user's Config.xml,
    /// Options.xml and Events.xml; otherwise it falls back to the installer and starts the
    /// newly installed copy instead of the old portable executable.
    /// </remarks>
    internal static class UpdateService
    {
        public const string DefaultManifestUrl =
            "https://raw.githubusercontent.com/dongmt2-crypto/MyFolderInfo/master/update.json";

        private static readonly HttpClient Http = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient
            {
                // Large installers on a slow link need more than the default 100 seconds.
                Timeout = TimeSpan.FromMinutes(30),
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("MyFolderInfo-Updater/1.0");
            return client;
        }

        public static string GetManifestUrl()
        {
            string environment = Environment.GetEnvironmentVariable("MYFOLDERINFO_UPDATE_URL");
            if (!string.IsNullOrWhiteSpace(environment))
            {
                return environment.Trim();
            }

            foreach (ClassOptions option in FolderInfo.ClsOptions)
            {
                if (string.Equals(option.ThuocTinh, "Update_Url", StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(option.GiaTri))
                {
                    return option.GiaTri.Trim();
                }
            }

            return DefaultManifestUrl;
        }

        public static Version GetCurrentVersion()
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            string informational = assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion;

            if (TryParseVersion(informational, out Version parsed))
            {
                return parsed;
            }

            return assembly.GetName().Version ?? new Version(1, 0, 0, 0);
        }

        /// <summary>
        /// Parses versions such as "2.1.0", "v2.1.0-beta" or "2.1.0+build" into a normalized
        /// four-part <see cref="Version"/>, so "2.0" and "2.0.0.0" compare as equal.
        /// </summary>
        public static bool TryParseVersion(string text, out Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            string value = text.Trim();
            if (value.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                value = value.Substring(1);
            }

            int suffix = value.IndexOfAny(new[] { '-', '+', ' ' });
            if (suffix >= 0)
            {
                value = value.Substring(0, suffix);
            }

            string[] parts = value.Split('.');
            if (parts.Length < 1 || parts.Length > 4)
            {
                return false;
            }

            int[] numbers = new int[4];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out int number)
                    || number < 0)
                {
                    return false;
                }

                numbers[i] = number;
            }

            version = new Version(numbers[0], numbers[1], numbers[2], numbers[3]);
            return true;
        }

        public static bool IsNewer(string candidate, Version current)
        {
            return TryParseVersion(candidate, out Version parsed)
                && current != null
                && parsed > current;
        }

        public static string FormatVersion(Version version)
        {
            if (version == null)
            {
                return string.Empty;
            }

            return version.Revision > 0 ? version.ToString() : version.ToString(3);
        }

        public static async Task<UpdateManifest> FetchManifestAsync(
            string manifestUrl,
            CancellationToken cancellationToken = default)
        {
            if (!Uri.TryCreate(manifestUrl, UriKind.Absolute, out Uri manifestUri)
                || (manifestUri.Scheme != Uri.UriSchemeHttps && manifestUri.Scheme != Uri.UriSchemeHttp))
            {
                throw new InvalidOperationException(
                    "Update URL must be an absolute http(s) URL: " + manifestUrl);
            }

            using HttpResponseMessage response = await Http.GetAsync(
                manifestUri,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"Update server returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).");
            }

            string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return ParseManifest(json, manifestUri);
        }

        public static UpdateManifest ParseManifest(string json, Uri manifestUri)
        {
            if (manifestUri == null)
            {
                throw new ArgumentNullException(nameof(manifestUri));
            }

            using JsonDocument document = JsonDocument.Parse(json ?? string.Empty);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("Update manifest is not a JSON object.");
            }

            string version = GetString(root, "version");
            string url = GetString(root, "url") ?? GetString(root, "downloadUrl");
            string sha256 = GetString(root, "sha256");
            string notes = GetString(root, "notes") ?? string.Empty;

            if (!TryParseVersion(version, out Version parsedVersion))
            {
                throw new InvalidDataException("Update manifest has a missing or invalid 'version'.");
            }

            if (string.IsNullOrWhiteSpace(url)
                || !Uri.TryCreate(manifestUri, url.Trim(), out Uri downloadUri)
                || (downloadUri.Scheme != Uri.UriSchemeHttps && downloadUri.Scheme != Uri.UriSchemeHttp))
            {
                throw new InvalidDataException("Update manifest has a missing or invalid 'url'.");
            }

            if (manifestUri.Scheme == Uri.UriSchemeHttps && downloadUri.Scheme != Uri.UriSchemeHttps)
            {
                throw new InvalidDataException("Update manifest download URL must use HTTPS.");
            }

            string hash = (sha256 ?? string.Empty).Trim().ToLowerInvariant();
            if (!IsHexSha256(hash))
            {
                throw new InvalidDataException(
                    "Update manifest has a missing or invalid 'sha256' (expected 64 hex characters).");
            }

            Uri portableUri = null;
            string portableHash = null;
            string portableUrl = GetString(root, "portableUrl") ?? GetString(root, "portable_url");
            if (!string.IsNullOrWhiteSpace(portableUrl))
            {
                if (!Uri.TryCreate(manifestUri, portableUrl.Trim(), out portableUri)
                    || (portableUri.Scheme != Uri.UriSchemeHttps && portableUri.Scheme != Uri.UriSchemeHttp))
                {
                    throw new InvalidDataException("Update manifest has an invalid 'portableUrl'.");
                }

                if (manifestUri.Scheme == Uri.UriSchemeHttps && portableUri.Scheme != Uri.UriSchemeHttps)
                {
                    throw new InvalidDataException("Update manifest portable URL must use HTTPS.");
                }

                portableHash = (GetString(root, "portableSha256")
                    ?? GetString(root, "portable_sha256")
                    ?? string.Empty).Trim().ToLowerInvariant();
                if (!IsHexSha256(portableHash))
                {
                    throw new InvalidDataException(
                        "Update manifest has an invalid 'portableSha256' (expected 64 hex characters).");
                }
            }

            return new UpdateManifest
            {
                Version = version.Trim(),
                ParsedVersion = parsedVersion,
                DownloadUrl = downloadUri,
                Sha256 = hash,
                Notes = notes.Trim(),
                PortableUrl = portableUri,
                PortableSha256 = portableHash,
            };
        }

        public static string GetDownloadPath(UpdateManifest manifest)
        {
            string folder = Path.Combine(Path.GetTempPath(), "MyFolderInfoUpdate");
            string fileName = $"MyFolderInfo-Setup-{FormatVersion(manifest.ParsedVersion)}-x64.exe";
            return Path.Combine(folder, fileName);
        }

        /// <summary>
        /// Builds a download descriptor for the portable ZIP, or null when the manifest does
        /// not advertise a portable package.
        /// </summary>
        public static UpdateManifest SelectPortablePackage(UpdateManifest manifest)
        {
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            if (manifest.PortableUrl == null)
            {
                return null;
            }

            return new UpdateManifest
            {
                Version = manifest.Version,
                ParsedVersion = manifest.ParsedVersion,
                DownloadUrl = manifest.PortableUrl,
                Sha256 = manifest.PortableSha256,
                Notes = manifest.Notes,
            };
        }

        /// <summary>Temporary path for the portable ZIP described by the manifest.</summary>
        public static string GetPortableDownloadPath(UpdateManifest manifest)
        {
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            string folder = Path.Combine(Path.GetTempPath(), "MyFolderInfoUpdate");
            string fileName = $"MyFolderInfo-{FormatVersion(manifest.ParsedVersion)}-win-x64-portable.zip";
            return Path.Combine(folder, fileName);
        }

        /// <summary>
        /// True when the running executable is not next to an Inno Setup uninstaller, which
        /// means it was unpacked from the portable ZIP rather than installed.
        /// </summary>
        public static bool IsPortableInstall(string appPath)
        {
            if (string.IsNullOrWhiteSpace(appPath))
            {
                return false;
            }

            string directory = Path.GetDirectoryName(appPath);
            if (string.IsNullOrEmpty(directory))
            {
                return false;
            }

            return !File.Exists(Path.Combine(directory, "unins000.exe"));
        }

        /// <summary>
        /// Probes a directory by creating and deleting a small file. Portable updates need a
        /// writable application folder; Program Files and read-only media do not qualify.
        /// </summary>
        public static bool IsWritableDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                return false;
            }

            string probe = Path.Combine(directory, ".mfi-write-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
                {
                }

                return true;
            }
            catch
            {
                try
                {
                    if (File.Exists(probe))
                    {
                        File.Delete(probe);
                    }
                }
                catch
                {
                    // Best effort; the write probe already answered the question.
                }

                return false;
            }
        }

        public static async Task DownloadAndVerifyAsync(
            UpdateManifest manifest,
            string destinationPath,
            Action<long, long?> onProgress = null,
            CancellationToken cancellationToken = default)
        {
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            if (string.IsNullOrWhiteSpace(destinationPath))
            {
                throw new ArgumentException("A destination path is required.", nameof(destinationPath));
            }

            string directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string partPath = destinationPath + ".part";

            try
            {
                using (HttpResponseMessage response = await Http.GetAsync(
                    manifest.DownloadUrl,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException(
                            $"Update server returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).");
                    }

                    long? total = response.Content.Headers.ContentLength;
                    using Stream source = await response.Content
                        .ReadAsStreamAsync(cancellationToken)
                        .ConfigureAwait(false);
                    using var destination = new FileStream(
                        partPath,
                        FileMode.Create,
                        FileAccess.Write,
                        FileShare.None,
                        bufferSize: 81920,
                        useAsync: true);

                    byte[] buffer = new byte[81920];
                    long received = 0;
                    int read;
                    while ((read = await source
                               .ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)
                               .ConfigureAwait(false)) > 0)
                    {
                        await destination
                            .WriteAsync(buffer.AsMemory(0, read), cancellationToken)
                            .ConfigureAwait(false);
                        received += read;
                        onProgress?.Invoke(received, total);
                    }

                    onProgress?.Invoke(received, total ?? received);
                }

                string actual = await ComputeSha256Async(partPath, cancellationToken).ConfigureAwait(false);
                if (!string.Equals(actual, manifest.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException(
                        "Downloaded update failed SHA-256 verification.");
                }

                File.Move(partPath, destinationPath, overwrite: true);
            }
            catch
            {
                try
                {
                    if (File.Exists(partPath))
                    {
                        File.Delete(partPath);
                    }
                }
                catch
                {
                    // Best effort cleanup; the original error is more important.
                }

                throw;
            }
        }

        public static async Task<string> ComputeSha256Async(
            string filePath,
            CancellationToken cancellationToken = default)
        {
            using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 81920,
                useAsync: true);
            using SHA256 sha = SHA256.Create();
            byte[] hash = await sha.ComputeHashAsync(stream, cancellationToken).ConfigureAwait(false);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        /// <summary>
        /// Starts a hidden helper that runs the downloaded installer silently, deletes the
        /// temporary installer when it succeeds, and then launches the updated application.
        /// The helper resolves the installed executable from the uninstall registry key so a
        /// portable copy that was upgraded through the installer opens the newly installed
        /// build instead of relaunching the old portable file. The caller must close the
        /// current app so its files are unlocked.
        /// </summary>
        public static void StartInstallerAndRestart(string installerPath, string appPath)
        {
            const string uninstallKey =
                @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{B9C9C4B4-AD26-40D2-9B1D-E250BFCA580F}_is1";

            string script =
                "$ErrorActionPreference = 'SilentlyContinue'; " +
                "Start-Sleep -Milliseconds 900; " +
                "$p = Start-Process -FilePath '" + EscapePowerShell(installerPath) + "' " +
                "-ArgumentList '/SILENT','/NORESTART','/CLOSEAPPLICATIONS','/FORCECLOSEAPPLICATIONS' -Wait -PassThru; " +
                "if ($p -and $p.ExitCode -eq 0) { " +
                "Remove-Item -LiteralPath '" + EscapePowerShell(installerPath) + "' -Force -ErrorAction SilentlyContinue; " +
                "Start-Sleep -Milliseconds 400; " +
                "$target = '" + EscapePowerShell(appPath) + "'; " +
                "$loc = (Get-ItemProperty -Path '" + EscapePowerShell(uninstallKey) + "' -ErrorAction SilentlyContinue).InstallLocation; " +
                "if ($loc) { " +
                "$candidate = Join-Path $loc 'MyFolderInfo.exe'; " +
                "if (Test-Path -LiteralPath $candidate) { $target = $candidate } }; " +
                "if (-not (Test-Path -LiteralPath $target)) { " +
                "$candidate = Join-Path $env:LOCALAPPDATA 'Programs\\My Folder Info\\MyFolderInfo.exe'; " +
                "if (Test-Path -LiteralPath $candidate) { $target = $candidate } }; " +
                "Start-Process -FilePath $target; " +
                "}";

            StartHiddenPowerShell(script);
        }

        /// <summary>
        /// Starts a hidden helper that waits for the running portable app to exit, extracts the
        /// verified portable ZIP over the app directory (never overwriting Config.xml,
        /// Options.xml or Events.xml), removes the ZIP and relaunches the same executable, now
        /// the new version. The caller must close the current app so its files are unlocked.
        /// </summary>
        public static void StartPortableUpdateAndRestart(string zipPath, string appPath, int processId)
        {
            const string extract =
                "Add-Type -AssemblyName System.IO.Compression.FileSystem; " +
                "[System.IO.Compression.ZipFile]::ExtractToDirectory($zip, $stage);";

            string script =
                "$ErrorActionPreference = 'Stop'; " +
                "for ($i = 0; $i -lt 120; $i++) { " +
                "if (-not (Get-Process -Id " + processId.ToString(CultureInfo.InvariantCulture) +
                " -ErrorAction SilentlyContinue)) { break }; " +
                "Start-Sleep -Milliseconds 500 }; " +
                "Start-Sleep -Milliseconds 400; " +
                "$zip = '" + EscapePowerShell(zipPath) + "'; " +
                "$app = '" + EscapePowerShell(appPath) + "'; " +
                "$dir = Split-Path -Parent $app; " +
                "$stage = Join-Path $env:TEMP ('MyFolderInfoUpdate\\stage-' + [guid]::NewGuid().ToString('N')); " +
                "try { " +
                "New-Item -ItemType Directory -Force -Path $stage | Out-Null; " +
                extract + " " +
                "foreach ($name in @('Config.xml','Options.xml','Events.xml')) { " +
                "$p = Join-Path $stage $name; " +
                "if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Force } }; " +
                "$ok = $true; " +
                "Get-ChildItem -LiteralPath $stage -Recurse -Force | ForEach-Object { " +
                "$rel = $_.FullName.Substring($stage.Length).TrimStart('\\'); " +
                "$dest = Join-Path $dir $rel; " +
                "if ($_.PSIsContainer) { " +
                "New-Item -ItemType Directory -Force -Path $dest | Out-Null " +
                "} else { " +
                "$parent = Split-Path -Parent $dest; " +
                "if (-not (Test-Path -LiteralPath $parent)) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }; " +
                "$copied = $false; " +
                "for ($try = 0; $try -lt 20 -and -not $copied; $try++) { " +
                "try { Copy-Item -LiteralPath $_.FullName -Destination $dest -Force -ErrorAction Stop; $copied = $true } " +
                "catch { Start-Sleep -Milliseconds 500 } }; " +
                "if (-not $copied) { $ok = $false } } }; " +
                "if ($ok) { Remove-Item -LiteralPath $zip -Force -ErrorAction SilentlyContinue } " +
                "else { Add-Content -LiteralPath (Join-Path $dir 'update-error.log') -Value ('Could not copy every portable update file from ' + $zip) } " +
                "} catch { " +
                "Add-Content -LiteralPath (Join-Path $dir 'update-error.log') -Value ('Portable update failed: ' + $_.Exception.Message + ' (' + $zip + ')') " +
                "} finally { " +
                "Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue; " +
                "Start-Process -FilePath $app " +
                "}";

            StartHiddenPowerShell(script);
        }

        private static void StartHiddenPowerShell(string script)
        {
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand " + encoded,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            };

            Process.Start(startInfo);
        }

        private static string EscapePowerShell(string value)
        {
            return (value ?? string.Empty).Replace("'", "''");
        }

        private static string GetString(JsonElement root, string name)
        {
            foreach (JsonProperty property in root.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)
                    && property.Value.ValueKind == JsonValueKind.String)
                {
                    return property.Value.GetString();
                }
            }

            return null;
        }

        private static bool IsHexSha256(string value)
        {
            if (value == null || value.Length != 64)
            {
                return false;
            }

            foreach (char c in value)
            {
                bool hex = (c >= '0' && c <= '9')
                    || (c >= 'a' && c <= 'f')
                    || (c >= 'A' && c <= 'F');
                if (!hex)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
