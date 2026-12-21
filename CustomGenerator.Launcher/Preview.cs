using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace CustomGenerator.Launcher
{
    // Keep Ferrite and its .NET runtime out of the .NET Framework launcher.
    internal static partial class Preview
    {
        private static readonly object Gate = new object();

        public static string Render(string serverDir, string root, Request request) {
            if (string.IsNullOrEmpty(serverDir)) throw new InvalidOperationException("Set the Ferrite server folder on the Generate tab.");
            string bin = Path.GetFullPath(Path.Combine(serverDir, "bin"));
            if (!File.Exists(Path.Combine(bin, "Ferrite.Procedural.dll")))
                throw new FileNotFoundException("Ferrite.Procedural.dll missing. Select a Rust new-engine server.");
            var exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Preview", "CustomGenerator.Preview.exe");
            if (!File.Exists(exe)) throw new FileNotFoundException("Keep the Preview folder next to the launcher.");
            var info = new ProcessStartInfo(exe) {
                WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            info.EnvironmentVariables["DOTNET_ROOT_X64"] = Path.Combine(bin, "win-x64");
            info.EnvironmentVariables["CGEN_FERRITE_BIN"] = bin;
            lock (Gate) {
                using (var worker = Process.Start(info)) {
                    var output = worker.StandardOutput.ReadToEndAsync();
                    var errors = worker.StandardError.ReadToEndAsync();
                    using (var input = worker.StandardInput.BaseStream) {
                        var bytes = Encoding.UTF8.GetBytes(Program.Json.Serialize(request));
                        input.Write(bytes, 0, bytes.Length);
                    }
                    if (!worker.WaitForExit(60000)) {
                        worker.Kill();
                        throw new TimeoutException("Ferrite terrain preview timed out.");
                    }
                    if (worker.ExitCode != 0 || string.IsNullOrWhiteSpace(output.Result))
                        throw new InvalidOperationException("Ferrite preview failed: " + errors.Result.Trim());
                    return output.Result;
                }
            }
        }
    }
}
