using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

// Runs against temporary files and simulated deployer responses. No USB calls.
class BackupTest {
    static void Main(string[] args) { Verify(args[0]).GetAwaiter().GetResult(); }

    static async Task Verify(string dir) {
        string image = Path.Combine(dir, "test-input.bin");
        File.WriteAllText(image, "sample");
        foreach (string scenario in new[] {"read error", "empty", "malformed", "cancel", "success", "flash error", "success"}) {
            var calls = new List<string>();
            string saved = null;
            string failure = null;
            int previous = Directory.GetFiles(dir, "SummerCart64-backup-*.bin").Length;
            Func<string,string,bool,Task<string>> execute = (cmd, path, allowWrite) => {
                calls.Add(cmd);
                if (cmd == "firmware backup") {
                    File.WriteAllText(path, scenario == "empty" ? "" : "backup bytes");
                    if (scenario == "read error") throw new IOException("Simulated disconnect");
                }
                if (cmd == "firmware info" && path != image && scenario == "malformed")
                    throw new IOException("Invalid backup");
                if (cmd == "firmware update") {
                    if (!allowWrite || !File.Exists(saved) || File.ReadAllText(saved) != "backup bytes")
                        throw new Exception("Flash called before verified backup");
                    if (scenario == "flash error") throw new IOException("Update failed");
                }
                return Task.FromResult("OK");
            };
            try {
                await FirmwareWindow.BackupThenUpdate(image, dir, execute, line => {}, backup => {
                    if (!File.Exists(backup)) throw new Exception("Premature confirmation");
                    saved = backup; return scenario != "cancel";
                });
            } catch (IOException ex) { failure = ex.Message; }

            bool goodBackup = scenario == "success" || scenario == "cancel" || scenario == "flash error";
            bool expectFlash = goodBackup && scenario != "cancel";
            if (calls.Contains("firmware update") != expectFlash ||
                (failure != null) != (!goodBackup || scenario == "flash error") ||
                Directory.GetFiles(dir, "SummerCart64-backup-*.bin").Length != previous + (goodBackup ? 1 : 0) ||
                Directory.GetFiles(dir, "*.partial").Length != 0)
                throw new Exception("Failed backup gate: " + scenario);
            if (expectFlash && !calls.SequenceEqual(new[] {"firmware info","firmware backup","firmware info","firmware update"}))
                throw new Exception("Unexpected command order");
        }
        Console.WriteLine("Mandatory backup tests passed.");
    }
}
