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
    }

    /// <summary>
    /// Checks an update manifest on the server, downloads the installer, verifies its
    /// SHA-256 and hands off to the installer so it can replace the running app.
    /// </summary>
    /// <remarks>
    /// The manifest is a small JSON document, for example:
    /// <code>
    /// {
    ///   "version": "2.1.0",
    ///   "url": "https://example.com/MyFolderInfo/MyFolderInfo-Setup-2.1.0-x64.exe",
    ///   "sha256": "…64 hex characters…",
    ///   "notes": "What changed in this release."
    /// }
    /// </code>
    /// <c>url</c> may be relative to the manifest URL. The default manifest location can be
    /// overridden with the <c>Update_Url</c> entry in Options.xml (or the
    /// MYFOLDERINFO_UPDATE_URL environment variable).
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

            return new UpdateManifest
            {
                Version = version.Trim(),
                ParsedVersion = parsedVersion,
                DownloadUrl = downloadUri,
                Sha256 = hash,
                Notes = notes.Trim(),
            };
        }

        public static string GetDownloadPath(UpdateManifest manifest)
        {
            string folder = Path.Combine(Path.GetTempPath(), "MyFolderInfoUpdate");
            string fileName = $"MyFolderInfo-Setup-{manifest.ParsedVersion}-x64.exe";
            return Path.Combine(folder, fileName);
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
        /// The caller must close the current app so its files are unlocked.
        /// </summary>
        public static void StartInstallerAndRestart(string installerPath, string appPath)
        {
            string safeInstaller = installerPath.Replace("'", "''");
            string safeApp = appPath.Replace("'", "''");

            string script =
                "$ErrorActionPreference = 'SilentlyContinue'; " +
                "Start-Sleep -Milliseconds 900; " +
                "$p = Start-Process -FilePath '" + safeInstaller + "' " +
                "-ArgumentList '/SILENT','/NORESTART','/CLOSEAPPLICATIONS','/FORCECLOSEAPPLICATIONS' -Wait -PassThru; " +
                "if ($p -and $p.ExitCode -eq 0) { " +
                "Remove-Item -LiteralPath '" + safeInstaller + "' -Force -ErrorAction SilentlyContinue; " +
                "Start-Sleep -Milliseconds 300; " +
                "Start-Process -FilePath '" + safeApp + "'; " +
                "}";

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
