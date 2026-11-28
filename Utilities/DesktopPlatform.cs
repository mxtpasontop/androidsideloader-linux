using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace AndroidSideloader.Utilities
{
    internal static class DesktopPlatform
    {
        public static bool IsWindows => Environment.OSVersion.Platform == PlatformID.Win32NT;

        public static string AdbPath => IsWindows
            ? Path.Combine(Environment.CurrentDirectory, "platform-tools", "adb.exe")
            : FindTool("adb");

        public static string AaptPath => IsWindows
            ? Path.Combine(Environment.CurrentDirectory, "platform-tools", "aapt.exe")
            : FindTool("aapt") ?? FindSdkAapt();

        public static string RclonePath => IsWindows
            ? Path.Combine(Environment.CurrentDirectory, "rclone", "rclone.exe")
            : FindTool("rclone");

        public static string SevenZipPath => IsWindows
            ? Path.Combine(Environment.CurrentDirectory, "7z.exe")
            : FindTool("7zz") ?? FindTool("7z");

        public static Icon LoadApplicationIcon()
        {
            return IsWindows
                ? Icon.ExtractAssociatedIcon(Application.ExecutablePath)
                : new Icon(Path.Combine(Application.StartupPath, "icon.ico"));
        }

        public static string DesktopDirectory
        {
            get
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (!string.IsNullOrEmpty(desktop))
                    return desktop;

                return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            }
        }

        public static void InitializeLinuxDataDirectory()
        {
            string directory = Environment.GetEnvironmentVariable("ROOKIE_DATA_DIR");
            if (string.IsNullOrEmpty(directory))
            {
                string root = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
                if (string.IsNullOrEmpty(root) || !Path.IsPathRooted(root))
                {
                    string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    root = Path.Combine(home, ".local", "share");
                }
                directory = Path.Combine(root, "rookie");
            }

            Directory.CreateDirectory(directory);
            Environment.CurrentDirectory = directory;
            Directory.CreateDirectory("platform-tools");
            Directory.CreateDirectory("rclone");
        }

        public static void InitializeLinuxCertificateTrust()
        {
            // A bundled Mono runtime does not run the distribution's cert-sync hook.
            string[] bundles =
            {
                Environment.GetEnvironmentVariable("SSL_CERT_FILE"),
                "/etc/ssl/certs/ca-certificates.crt",
                "/etc/pki/tls/certs/ca-bundle.crt",
                "/etc/ssl/cert.pem"
            };
            string bundle = bundles.FirstOrDefault(File.Exists);
            if (bundle == null)
                return;

            try
            {
                var settingsType = Type.GetType(
                    "Mono.Security.Interface.MonoTlsSettings, Mono.Security, Version=4.0.0.0, Culture=neutral, PublicKeyToken=0738eb9f132ed756",
                    throwOnError: true);
                var tlsSettings = settingsType.GetProperty("DefaultSettings").GetValue(null);
                var trustedRoots = new X509Certificate2Collection();
                foreach (Match certificate in Regex.Matches(File.ReadAllText(bundle),
                    @"-----BEGIN CERTIFICATE-----\s*([A-Za-z0-9+/=\r\n]+)\s*-----END CERTIFICATE-----"))
                {
                    trustedRoots.Add(new X509Certificate2(Convert.FromBase64String(certificate.Groups[1].Value)));
                }

                if (trustedRoots.Count > 0)
                    settingsType.GetProperty("TrustAnchors").SetValue(tlsSettings, trustedRoots);
            }
            catch (Exception ex)
            {
                Logger.Log($"Could not load Linux system certificate authorities: {ex.GetBaseException().Message}", LogLevel.WARNING);
            }
        }

        private static string FindTool(string name)
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string directory in path.Split(Path.PathSeparator))
            {
                if (!Path.IsPathRooted(directory))
                    continue;

                string candidate = Path.Combine(directory, name);
                if (File.Exists(candidate))
                    return candidate;
            }
            return null;
        }

        private static string FindSdkAapt()
        {
            string[] roots =
            {
                Environment.GetEnvironmentVariable("ANDROID_HOME"),
                Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Android", "Sdk")
            };

            foreach (string root in roots.Where(root => !string.IsNullOrEmpty(root)))
            {
                string buildTools = Path.Combine(root, "build-tools");
                if (!Directory.Exists(buildTools))
                    continue;

                var aapt = Directory.EnumerateDirectories(buildTools)
                    .OrderByDescending(directory => Version.TryParse(Path.GetFileName(directory).Split('-')[0], out var version) ? version : new Version())
                    .Select(directory => Path.Combine(directory, "aapt"))
                    .FirstOrDefault(File.Exists);
                if (aapt != null)
                    return aapt;
            }
            return null;
        }

        public static void Open(string target)
        {
            var info = IsWindows
                ? new ProcessStartInfo(target) { UseShellExecute = true }
                : new ProcessStartInfo("xdg-open", QuoteArgument(target)) { UseShellExecute = false };
            using (Process.Start(info)) { }
        }

        public static void Restart()
        {
            using (var process = Process.GetCurrentProcess())
            {
                string arguments = string.Join(" ", Environment.GetCommandLineArgs().Select(QuoteArgument));
                var info = new ProcessStartInfo(process.MainModule.FileName, arguments) { UseShellExecute = false };
                using (Process.Start(info)) { }
            }
            Application.Exit();
        }

        public static string QuoteArgument(string value)
        {
            var argument = new StringBuilder().Append('"');
            int backslashes = 0;
            foreach (char character in value)
            {
                if (character == '\\')
                {
                    backslashes++;
                    continue;
                }

                argument.Append('\\', character == '"' ? 2 * backslashes + 1 : backslashes);
                argument.Append(character);
                backslashes = 0;
            }
            return argument.Append('\\', 2 * backslashes).Append('"').ToString();
        }

        public static ProcessOutput RunTool(string executable, string arguments, string directory = null, int timeoutMs = -1)
        {
            if (string.IsNullOrEmpty(executable))
                return new ProcessOutput("", "Required executable is missing.");

            var info = new ProcessStartInfo(executable, arguments)
            {
                WorkingDirectory = directory ?? Environment.CurrentDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            try
            {
                using (var process = Process.Start(info))
                {
                    var output = process.StandardOutput.ReadToEndAsync();
                    var error = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(timeoutMs))
                    {
                        if (!process.HasExited)
                            process.Kill();
                        process.WaitForExit();
                        return new ProcessOutput("", $"{Path.GetFileName(executable)} timed out.");
                    }

                    string errorText = error.GetAwaiter().GetResult();
                    if (process.ExitCode != 0 && string.IsNullOrWhiteSpace(errorText))
                        errorText = $"{Path.GetFileName(executable)} exited with status {process.ExitCode}.";
                    return new ProcessOutput(output.GetAwaiter().GetResult(), errorText, process.ExitCode);
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"Could not run {Path.GetFileName(executable)}: {ex.Message}", LogLevel.ERROR);
                return new ProcessOutput("", ex.Message);
            }
        }

        public static void MoveWindow(Form form, Control handle)
        {
            Point offset = new Point(Cursor.Position.X - form.Left, Cursor.Position.Y - form.Top);
            MouseEventHandler move = (sender, e) =>
            {
                if ((Control.MouseButtons & MouseButtons.Left) == MouseButtons.Left)
                    form.Location = new Point(Cursor.Position.X - offset.X, Cursor.Position.Y - offset.Y);
            };
            EventHandler end = null;
            end = (sender, e) =>
            {
                handle.MouseMove -= move;
                handle.MouseCaptureChanged -= end;
            };
            handle.Capture = true;
            handle.MouseMove += move;
            handle.MouseCaptureChanged += end;
        }
    }
}
