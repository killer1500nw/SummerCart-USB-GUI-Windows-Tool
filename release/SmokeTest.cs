using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

class SmokeTest {
    [STAThread]
    static void Main(string[] args) {
        var assembly = Assembly.Load(File.ReadAllBytes(args[0]));
        var type = assembly.GetType("TransferWindow", true);
        using (var window = (Form)Activator.CreateInstance(type)) {
            window.CreateControl();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            string path = (string)type.GetField("tool", flags).GetValue(window);
            if (!File.Exists(path)) throw new Exception("Embedded deployer did not initialise.");
            string sample = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"companion-test")).FullName;
            string nested = Directory.CreateDirectory(Path.Combine(sample,"assets")).FullName;
            foreach(string name in new[]{"demo.z64","demo.blob","INDEX","sc64menu.n64"})
                File.WriteAllText(Path.Combine(nested,name),"test");
            var scanned = type.GetMethod("Scan",BindingFlags.Static | BindingFlags.NonPublic).Invoke(null,new object[]{sample});
            type.GetMethod("AddPaths",flags).Invoke(window,new object[]{scanned});
            var queue = (ListView)type.GetField("queue",flags).GetValue(window);
            if(queue.Items.Count!=3 || queue.FindItemWithText("INDEX")==null || queue.FindItemWithText("demo.blob")==null ||
                queue.FindItemWithText("demo.z64")==null) throw new Exception("Mixed-file queue failed.");
            CheckCommand(path, "--version", "sc64deployer 2.20.2");
            CheckCommand(path, "sd upload --help", "sd upload <SRC>");
        }
    }
    static void CheckCommand(string file, string args, string expected) {
        var info = new ProcessStartInfo(file, args) { UseShellExecute=false, RedirectStandardOutput=true };
        using (var process = Process.Start(info)) {
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0 || !output.Contains(expected)) throw new Exception(output);
        }
    }
}
