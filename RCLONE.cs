using AndroidSideloader.Utilities;
using JR.Utils.GUI.Forms;
using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

namespace AndroidSideloader
{
    internal class RCLONE
    {
        private static readonly SettingsManager settings = SettingsManager.Instance;
        private static readonly HashSet<Process> activeProcesses = new HashSet<Process>();

        public static void StartProcess(Process process)
        {
            lock (activeProcesses)
            {
                process.Start();
                activeProcesses.Add(process);
            }
        }

        public static void UntrackProcess(Process process)
        {
            lock (activeProcesses)
                activeProcesses.Remove(process);
        }

        public static void killRclone()
        {
            lock (activeProcesses)
            {
                foreach (var process in activeProcesses)
                {
                    try
                    {
                        if (!process.HasExited)
                            process.Kill();
                    }
                    catch (Exception ex)
                    {
                        Logger.Log($"Could not stop rclone: {ex.Message}", LogLevel.WARNING);
                    }
                }
            }
        }

        // For custom configs that use a password
        public static void Init()
        {
            string PwTxtPath = Path.Combine(Environment.CurrentDirectory, "rclone", "pw.txt");
            if (File.Exists(PwTxtPath))
            {
                rclonepw = File.ReadAllText(PwTxtPath);
            }
        }

        // Change if you want to use a config
        public static string downloadConfigPath = "download.config";
        public static string uploadConfigPath = "upload.config";
        public static string rclonepw = "";

        private static ProcessOutput Run(string arguments, bool publicMirror = false)
        {
            string rclonePath = DesktopPlatform.RclonePath;
            if (!File.Exists(rclonePath))
                return new ProcessOutput("", "rclone executable not found.");

            using (var process = new Process())
            {
                var info = process.StartInfo;
                info.FileName = rclonePath;
                info.Arguments = arguments;
                info.WorkingDirectory = Path.Combine(Environment.CurrentDirectory, "rclone");
                info.CreateNoWindow = !MainForm.debugMode;
                info.UseShellExecute = false;
                info.RedirectStandardOutput = true;
                info.RedirectStandardError = true;
                info.StandardOutputEncoding = Encoding.UTF8;
                if (!string.IsNullOrEmpty(rclonepw))
                    info.EnvironmentVariables["RCLONE_CONFIG_PASS"] = rclonepw;
                SetRcloneProxy(info);
                if (publicMirror)
                    SetPublicMirrorAuthentication(info);

                try
                {
                    StartProcess(process);
                    var output = process.StandardOutput.ReadToEndAsync();
                    var error = process.StandardError.ReadToEndAsync();
                    process.WaitForExit();
                    string errorText = error.GetAwaiter().GetResult();
                    if (process.ExitCode != 0 && string.IsNullOrWhiteSpace(errorText))
                        errorText = $"rclone exited with status {process.ExitCode}.";
                    return new ProcessOutput(output.GetAwaiter().GetResult(), errorText, process.ExitCode);
                }
                catch (Exception ex)
                {
                    return new ProcessOutput("", ex.Message);
                }
                finally
                {
                    UntrackProcess(process);
                }
            }
        }

        // Run an RCLONE Command that accesses the Download Config.
        public static ProcessOutput runRcloneCommand_DownloadConfig(string command)
        {
            if (MainForm.isOffline)
            {
                return new ProcessOutput("", "No internet");
            }

            ProcessOutput prcoutput = new ProcessOutput();
            string originalCommand = command;

            // set configpath if there is any
            if (downloadConfigPath.Length > 0)
            {
                command += $" --config {DesktopPlatform.QuoteArgument(downloadConfigPath)}";
            }

            command += $" --inplace";

            // Shorter timeouts for manual mirror switch probing
            if (MainForm._isManualMirrorSwitch)
            {
                command += " --contimeout 5s --timeout 10s --retries 0 --low-level-retries 1";
            }

            // set rclonepw
            if (rclonepw.Length > 0)
            {
                command += " --ask-password=false";
            }

            string logcmd = Utilities.StringUtilities.RemoveEverythingBeforeFirst(command, "rclone.exe");
            if (logcmd.Contains($"\"{settings.CurrentLogPath}\""))
            {
                logcmd = logcmd.Replace($"\"{settings.CurrentLogPath}\"", $"\"{settings.CurrentLogName}\"");
            }

            if (logcmd.Contains(Environment.CurrentDirectory))
            {
                logcmd = logcmd.Replace($"{Environment.CurrentDirectory}", $"CurrentDirectory");
            }

            _ = Logger.Log($"Running Rclone command: {logcmd}");

            ProcessOutput result = Run(command);
            string output = result.Output;
            string error = result.Error;

            if (error.Contains("There is not enough space"))
            {
                Program.form.Invoke(() =>
                {
                    _ = FlexibleMessageBox.Show(Program.form, $"There isn't enough disk space to download this game.\r\nPlease ensure you have at least 200MB more the game size available in {settings.DownloadDir} and try again.",
                                        "NOT ENOUGH SPACE",
                                        MessageBoxButtons.OK,
                                        MessageBoxIcon.Error);
                });
                return new ProcessOutput("Download failed.", "");
            }

            // Switch mirror upon matching error output.
            if (error.Contains("400 Bad Request") || error.Contains("cannot fetch token") || error.Contains("authError") || error.Contains("quota") || error.Contains("exceeded") || error.Contains("directory not found") || error.Contains("Failed to"))
            {
                if (MainForm._isManualMirrorSwitch)
                {
                    // User-initiated mirror switch — don't cascade through mirrors,
                    // just return the error so the caller can revert gracefully.
                    prcoutput.Output = output;
                    prcoutput.Error = error;
                }
                else
                {
                    string oldRemote = MainForm.currentRemote;
                    bool retSM = false;
                    try
                    {
                        retSM = Program.form.SwitchMirrors();
                    }
                    catch
                    {
                        return new ProcessOutput("All mirrors are on quota or down...", "All mirrors are on quota or down...");
                    }
                    if (retSM)
                    {
                        string newCommand = !string.IsNullOrEmpty(oldRemote)
                            ? originalCommand.Replace(oldRemote, MainForm.currentRemote)
                            : originalCommand;
                        prcoutput = runRcloneCommand_DownloadConfig(newCommand);
                    }
                }
            }
            else
            {
                prcoutput.Output = output;
                prcoutput.Error = error;
            }

            if (!output.Contains("Game Name;Release Name;") && !output.Contains("package:") && !output.Contains(".meta"))
            {
                if (!string.IsNullOrWhiteSpace(error))
                {
                    _ = Logger.Log($"Rclone error: {error}\n", LogLevel.ERROR);
                }

                if (!string.IsNullOrWhiteSpace(output))
                {
                    _ = Logger.Log($"Rclone Output: {output}");
                }
            }
            return prcoutput;
        }

        public static ProcessOutput runRcloneCommand_UploadConfig(string command)
        {
            ProcessOutput prcoutput = new ProcessOutput();

            // set configpath if there is any
            if (uploadConfigPath.Length > 0)
            {
                command += $" --config {DesktopPlatform.QuoteArgument(uploadConfigPath)}";
            }

            string logcmd = Utilities.StringUtilities.RemoveEverythingBeforeFirst(command, "rclone.exe");
            if (logcmd.Contains($"\"{settings.CurrentLogPath}\""))
            {
                logcmd = logcmd.Replace($"\"{settings.CurrentLogPath}\"", $"\"{settings.CurrentLogName}\"");
            }

            if (logcmd.Contains(Environment.CurrentDirectory))
            {
                logcmd = logcmd.Replace($"{Environment.CurrentDirectory}", $"CurrentDirectory");
            }

            _ = Logger.Log($"Running Rclone command: {logcmd}");

            command += " --checkers 1 --retries 2 --inplace";

            ProcessOutput result = Run(command);
            string output = result.Output;
            string error = result.Error;

            // if there is one of these errors, we switch the mirrors
            if (error.Contains("400 Bad Request") || error.Contains("cannot fetch token") || error.Contains("authError") || error.Contains("quota") || error.Contains("exceeded") || error.Contains("directory not found") || error.Contains("Failed to"))
            {
                _ = Logger.Log(error, LogLevel.ERROR);
                return new ProcessOutput("Upload Failed.", "Upload failed.");
            }
            else
            {
                prcoutput.Output = output;
                prcoutput.Error = error;
            }

            if (!output.Contains("Game Name;Release Name;") && !output.Contains("package:") && !output.Contains(".meta"))
            {
                if (!string.IsNullOrWhiteSpace(error))
                {
                    _ = Logger.Log($"Rclone error: {error}\n", LogLevel.ERROR);
                }

                if (!string.IsNullOrWhiteSpace(output))
                {
                    _ = Logger.Log($"Rclone Output: {output}");
                }
            }
            return prcoutput;
        }

        public const string PublicMirrorRateLimit = "--tpslimit 1.0 --tpslimit-burst 3";

        public static ProcessOutput DownloadPublicMetadata(string destination)
        {
            Logger.Log("Downloading meta.7z from the public mirror");
            string baseUrl = DesktopPlatform.QuoteArgument(MainForm.PublicConfigFile.BaseUri);
            string target = DesktopPlatform.QuoteArgument(destination);
            var result = Run($"copyto :http:/meta.7z {target} --http-url {baseUrl} {PublicMirrorRateLimit}", publicMirror: true);
            if (result.ExitCode != 0)
                Logger.Log(result.Error, LogLevel.ERROR);
            return result;
        }

        internal static void SetPublicMirrorAuthentication(ProcessStartInfo info)
        {
            string apiKey = MainForm.PublicMirrorApiKey;
            if (!string.IsNullOrEmpty(apiKey))
            {
                string escapedKey = apiKey.Replace("\"", "\"\"");
                info.EnvironmentVariables["RCLONE_HTTP_HEADERS"] = $"X-API-Key,\"{escapedKey}\"";
            }
        }

        internal static void SetRcloneProxy(ProcessStartInfo info)
        {
            // Use the user's proxy settings if set, otherwise fallback to DNS fallback proxy if active
            string proxyUrl = DnsHelper.ProxyUrl;

            if (settings.useProxy)
            {
                // Use user's configured proxy
                var url = $"http://{settings.ProxyAddress}:{settings.ProxyPort}";
                info.EnvironmentVariables["HTTP_PROXY"] = url;
                info.EnvironmentVariables["HTTPS_PROXY"] = url;
                info.EnvironmentVariables["http_proxy"] = url;
                info.EnvironmentVariables["https_proxy"] = url;
            }
            else if (!string.IsNullOrEmpty(proxyUrl))
            {
                // Use our DNS-resolving proxy
                info.EnvironmentVariables["HTTP_PROXY"] = proxyUrl;
                info.EnvironmentVariables["HTTPS_PROXY"] = proxyUrl;
                info.EnvironmentVariables["http_proxy"] = proxyUrl;
                info.EnvironmentVariables["https_proxy"] = proxyUrl;
            }
            else
            {
                // No proxy
                info.EnvironmentVariables.Remove("HTTP_PROXY");
                info.EnvironmentVariables.Remove("HTTPS_PROXY");
                info.EnvironmentVariables.Remove("http_proxy");
                info.EnvironmentVariables.Remove("https_proxy");
            }
        }
    }
}

