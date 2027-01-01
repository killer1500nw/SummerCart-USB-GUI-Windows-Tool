using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class MenuUpdate {
    internal const string Name = "sc64menu.n64";
    internal const string Target = "/" + Name;
    internal const string Warning = "For SummerCart64 cartridges only. Choose the official sc64menu.n64 for your cartridge model. A menu for a different flashcart can prevent the menu from starting.";

    internal static void Validate(string path) {
        if (!String.Equals(Path.GetFileName(path), Name, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Select the SummerCart64 release file named sc64menu.n64.");
        using (var file = File.OpenRead(path)) {
            var magic = new byte[4];
            if (file.Length < 4096 || file.Read(magic, 0, magic.Length) != magic.Length ||
                !new[]{"80371240","37804012","40123780"}.Contains(BitConverter.ToString(magic).Replace("-","")))
                throw new InvalidDataException("This file does not have a recognised N64 ROM header.");
        }
    }

    internal static async Task Command(string tool, string verb, string source, string destination) {
        string args = "sd " + verb + " \"" + source + "\"";
        if (destination != null) args += " \"" + destination + "\"";
        var start = new ProcessStartInfo(tool,args) { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true };
        using (var child = Process.Start(start)) {
            child.StandardInput.Close();
            var stdout = child.StandardOutput.ReadToEndAsync();
            var stderr = child.StandardError.ReadToEndAsync();
            await Task.WhenAll(stdout,stderr);
            await Task.Run(() => child.WaitForExit());
            if (child.ExitCode != 0) {
                string error = (stdout.Result + "\n" + stderr.Result).Trim();
                if (verb == "download" && source == Target &&
                    error.IndexOf("FatFs error: Could not find the file", StringComparison.OrdinalIgnoreCase) >= 0)
                    throw new FileNotFoundException(error);
                throw new IOException(error);
            }
        }
    }

    internal static async Task Install(string image, string folder, Func<string,string,string,Task> run,
                                       Func<string,bool> confirm, Action<string> report) {
        string id = Guid.NewGuid().ToString("N");
        string staging = "/sc64-stage-" + id + ".tmp";
        string previous = "/sc64-previous-" + id + ".bak";
        string backup = Path.Combine(folder, "sc64menu-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + id.Substring(0,8) + ".n64");
        string partial = backup + ".partial";
        string check = Path.Combine(Path.GetTempPath(), "sc64-check-" + id + ".tmp");
        using (var source = File.OpenRead(image)) {
            Validate(image);
            try {
                bool exists = true;
                try { await run("download", Target, partial); }
                catch (FileNotFoundException ex) {
                    if (ex.Message.IndexOf("FatFs error: Could not find the file", StringComparison.OrdinalIgnoreCase) < 0) throw;
                    exists = false;
                }
                if (exists) {
                    if (!File.Exists(partial) || new FileInfo(partial).Length == 0) throw new IOException("Could not save the current menu. Update stopped.");
                    File.Move(partial, backup);
                    report("Menu backup saved: " + backup);
                }
                if (!confirm(exists ? backup : null)) { report("Menu update cancelled."); return; }
                report("Uploading and checking the replacement menu...");
                Exception failure = null;
                try {
                    await run("upload", image, staging);
                    await run("download", staging, check);
                    using (var readback = File.OpenRead(check))
                    using (var hash = SHA256.Create())
                        if (!hash.ComputeHash(source).SequenceEqual(hash.ComputeHash(readback)))
                            throw new IOException("The uploaded menu differs from the selected file.");
                } catch (Exception ex) { failure = ex; }
                if (failure != null) {
                    try { await run("rm", staging, null); } catch (Exception ex) { report("Staged file may remain at " + staging + ". " + ex.Message); }
                    throw new IOException("Menu staging failed. " + failure.Message, failure);
                }
                if (exists) await run("mv", Target, previous);
                try { await run("mv", staging, Target); }
                catch (Exception ex) { failure = ex; }
                if (failure != null) {
                    if (exists) {
                        try { await run("mv", previous, Target); }
                        catch (Exception ex) { report("Check the card before retrying. Prior menu: " + previous + ". PC backup: " + backup + ". " + ex.Message); }
                    }
                    throw new IOException("Menu installation failed. " + failure.Message, failure);
                }
                report("Menu installed at /sc64menu.n64.");
                if (exists) {
                    try { await run("rm", previous, null); }
                    catch (Exception ex) { report("The previous menu also remains on the card at " + previous + ". " + ex.Message); }
                }
            } finally {
                if (File.Exists(partial)) File.Delete(partial);
                if (File.Exists(check)) File.Delete(check);
            }
        }
    }
}
