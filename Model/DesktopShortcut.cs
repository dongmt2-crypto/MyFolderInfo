using System;
using System.IO;
using System.Runtime.InteropServices;

namespace MyFolderInfo.Model
{
    /// <summary>
    /// Creates a shortcut (.lnk) on the current user's Desktop that points at the running
    /// portable executable. Used by the Tools menu so a portable copy can get a Desktop icon
    /// without going through the installer.
    /// </summary>
    internal static class DesktopShortcut
    {
        public const string DefaultLinkName = "My Folder Info.lnk";

        /// <summary>Full path the Desktop shortcut is written to.</summary>
        public static string GetLinkPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                DefaultLinkName);
        }

        /// <summary>
        /// Creates or replaces the Desktop shortcut for <paramref name="targetPath"/> and
        /// returns the path of the .lnk file. Uses WScript.Shell late-bound so no COM
        /// interop assembly is needed.
        /// </summary>
        public static string Create(string targetPath, string description = null)
        {
            if (string.IsNullOrWhiteSpace(targetPath))
            {
                throw new ArgumentException("A target path is required.", nameof(targetPath));
            }

            string fullTarget = Path.GetFullPath(targetPath);
            if (!File.Exists(fullTarget))
            {
                throw new FileNotFoundException("The application executable was not found.", fullTarget);
            }

            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
            {
                throw new InvalidOperationException("WScript.Shell is not available on this system.");
            }

            string linkPath = GetLinkPath();
            string workingDirectory = Path.GetDirectoryName(fullTarget) ?? string.Empty;

            object shell = Activator.CreateInstance(shellType);
            try
            {
                dynamic wsh = shell;
                dynamic shortcut = wsh.CreateShortcut(linkPath);
                try
                {
                    shortcut.TargetPath = fullTarget;
                    shortcut.WorkingDirectory = workingDirectory;
                    shortcut.IconLocation = fullTarget + ",0";
                    shortcut.Description = string.IsNullOrWhiteSpace(description)
                        ? "My Folder Info"
                        : description;
                    shortcut.Save();
                }
                finally
                {
                    Release(shortcut);
                }
            }
            finally
            {
                Release(shell);
            }

            return linkPath;
        }

        private static void Release(object comObject)
        {
            if (comObject != null && Marshal.IsComObject(comObject))
            {
                Marshal.FinalReleaseComObject(comObject);
            }
        }
    }
}
