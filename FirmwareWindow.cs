using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class FirmwareWindow : Form {
    readonly string deployer;
    readonly TextBox log = new TextBox();
    readonly FlowLayoutPanel buttons = new FlowLayoutPanel();
    readonly Button update = new Button();
    string selected;
    bool busy;
    readonly bool menu;
    const string FirmwareWarning = "Choose firmware released for your exact SummerCart64 cartridge model and hardware revision. An incompatible .bin can leave the cartridge unable to boot.";

    internal FirmwareWindow(string deployer, bool menu = false) {
        this.deployer = deployer;
        this.menu = menu;
        Text = menu ? "Update SummerCart64 menu" : "Update SummerCart64 firmware";
        Font = new Font("Segoe UI", 10);
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(700, 420);
        MinimumSize = new Size(700, 400);
        var intro = new Label { Dock = DockStyle.Top, Height = 83, Padding = new Padding(12),
            Text = menu ? MenuUpdate.Warning : FirmwareWarning };
        buttons.Dock = DockStyle.Top;
        buttons.Height = 48;
        buttons.Padding = new Padding(8, 0, 0, 0);
        AddButton(menu ? "Choose menu..." : "Choose firmware...", Choose);
        update = AddButton(menu ? "Update menu..." : "Back up and update...", UpdateFirmware);
        update.Enabled = false;
        AddButton(menu ? "Official menus" : "Official firmware", delegate {
            try { Process.Start(menu ? "https://github.com/n64brew/N64FlashcartMenu/releases" : "https://github.com/Polprzewodnikowy/SummerCart64/releases/tag/v2.20.2"); }
            catch (Exception ex) { Append(ex.Message); }
        });
        log.Dock = DockStyle.Fill;
        log.Multiline = true;
        log.ReadOnly = true;
        log.ScrollBars = ScrollBars.Vertical;
        log.BackColor = Color.White;
        Controls.Add(log); Controls.Add(buttons); Controls.Add(intro);
        FormClosing += delegate(object sender, FormClosingEventArgs e) { if (busy) e.Cancel = true; };
    }

    Button AddButton(string text, EventHandler click) {
        var button = new Button { AutoSize = true, Text = text, Padding = new Padding(5, 3, 5, 3) };
        button.Click += click;
        buttons.Controls.Add(button);
        return button;
    }

    void Append(string text) { log.AppendText(text + Environment.NewLine); }

    void SetBusy(bool value) {
        busy = value;
        buttons.Enabled = !value;
        update.Enabled = selected != null;
    }

    async void Choose(object sender, EventArgs e) {
        using (var picker = new OpenFileDialog { Title = menu ? "Choose the SummerCart64 menu for your cartridge" : "Choose firmware for your exact cartridge model", Filter = menu ? "SummerCart64 menu (sc64menu.n64)|sc64menu.n64" : "SummerCart64 firmware (*.bin)|*.bin" }) {
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            SetBusy(true);
            selected = null;
            try {
                log.Clear();
                Append(picker.FileName);
                if (menu) { MenuUpdate.Validate(picker.FileName); Append("N64 header recognised. Confirm the cartridge model in the release notes."); }
                else { Append(await Run("firmware info", picker.FileName, false)); Append("Check the release notes for your hardware revision."); }
                selected = picker.FileName;
            } catch (Exception ex) { Append(ex.Message); }
            finally { SetBusy(false); }
        }
    }

    async void UpdateFirmware(object sender, EventArgs e) {
        using (var folder = new FolderBrowserDialog { Description = menu ? "Choose where to save the existing menu backup" : "Choose where to keep the mandatory firmware backup" }) {
            if (folder.ShowDialog(this) != DialogResult.OK) return;
            SetBusy(true);
            try {
                if (menu) {
                    await MenuUpdate.Install(selected, folder.SelectedPath,
                        (verb, src, dst) => MenuUpdate.Command(deployer, verb, src, dst),
                        backup => MessageBox.Show(this, MenuUpdate.Warning + "\n\nSelected file: " + selected +
                            (backup == null ? "\nNo existing menu was found on the card." : "\nBackup saved: " + backup) +
                            "\n\nInstall this menu? Keep the N64 off and the same cartridge connected.",
                            "Confirm menu installation", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                            MessageBoxDefaultButton.Button2) == DialogResult.Yes, Append);
                    return;
                }
                await BackupThenUpdate(selected, folder.SelectedPath, Run, Append, delegate(string backup) {
                    return MessageBox.Show(this, FirmwareWarning + "\n\nBackup saved and checked:\n" + backup +
                        "\n\nApply " + Path.GetFileName(selected) + " to the connected cartridge? Keep USB connected and use the same cartridge throughout.",
                        "Confirm firmware update", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                        MessageBoxDefaultButton.Button2) == DialogResult.Yes;
                });
            } catch (Exception ex) { Append(ex.Message); }
            finally { SetBusy(false); }
        }
    }

    internal static async Task BackupThenUpdate(string image, string folder,
            Func<string,string,bool,Task<string>> run, Action<string> report, Func<string,bool> confirm) {
        string backup = Path.Combine(folder, "SummerCart64-backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") +
                                     "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".bin");
        string partial = backup + ".partial";
        using (File.Open(image, FileMode.Open, FileAccess.Read, FileShare.Read)) {
            await run("firmware info", image, false);
            report("Reading the cartridge firmware...");
            try {
                await run("firmware backup", partial, false);
                if (!File.Exists(partial) || new FileInfo(partial).Length == 0)
                    throw new IOException("The deployer produced an empty backup. Update stopped.");
                await run("firmware info", partial, false);
                File.Move(partial, backup);
            } finally {
                if (File.Exists(partial)) File.Delete(partial);
            }
            using (File.Open(backup, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                report("Verified backup: " + backup);
                if (!confirm(backup)) { report("Update cancelled. Your backup is saved."); return; }
                report("Updating firmware. Keep USB connected until the deployer finishes.");
                report(await run("firmware update", image, true));
                report("Firmware update completed. Backup: " + backup);
            }
        }
    }

    async Task<string> Run(string command, string file, bool updateCommand) {
        var info = new ProcessStartInfo(deployer, command + " \"" + file + "\"") {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
            RedirectStandardError = true, RedirectStandardInput = true, WorkingDirectory = Path.GetDirectoryName(deployer)
        };
        using (var process = Process.Start(info)) {
            // Only the normal update confirmation receives the user's explicit Yes.
            // All other upstream prompts get the default negative answer at EOF.
            if (updateCommand) {
                var output = new StringBuilder();
                var error = new StringBuilder();
                bool replied = false;
                Action<string> answer = delegate(string tail) {
                    if (replied || !tail.Contains("[y/N]")) return;
                    replied = true;
                    process.StandardInput.WriteLine(tail.Contains("Continue with update process? [y/N]") ? "y" : "n");
                    process.StandardInput.Close();
                };
                await Task.WhenAll(ReadOutput(process.StandardOutput, output, answer),
                                   ReadOutput(process.StandardError, error, answer));
                await Task.Run(() => process.WaitForExit());
                return CheckedOutput(process.ExitCode, output.ToString() + "\n" + error.ToString());
            }
            process.StandardInput.Close();
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            await Task.WhenAll(stdout, stderr);
            await Task.Run(() => process.WaitForExit());
            return CheckedOutput(process.ExitCode, stdout.Result + "\n" + stderr.Result);
        }
    }

    static async Task ReadOutput(StreamReader reader, StringBuilder output, Action<string> answer) {
        var buffer = new char[512];
        int count;
        while ((count = await reader.ReadAsync(buffer, 0, buffer.Length)) > 0) {
            int prior = output.Length;
            output.Append(buffer, 0, count);
            int start = Math.Max(0, prior - 96);
            answer(output.ToString(start, output.Length - start));
        }
    }

    static string CheckedOutput(int exitCode, string text) {
        if (exitCode != 0 || text.IndexOf("aborted", StringComparison.OrdinalIgnoreCase) >= 0)
            throw new IOException("Deployer stopped. " + text.Trim());
        return text.Trim();
    }
}
