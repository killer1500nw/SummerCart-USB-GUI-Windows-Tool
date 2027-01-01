using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;

class DestinationTest {
    static void Main() { Check().GetAwaiter().GetResult(); }
    static async Task Check() {
        var calls = new List<string>();
        Func<string,string,Task> run = (verb,path) => {
            calls.Add(verb + " " + path);
            if (path == "/Games/Homebrew" && verb == "ls")
                throw new IOException("FatFs error: Could not find the path");
            if (path == "/Offline") throw new IOException("Disconnected");
            return Task.FromResult(0);
        };
        await RomDestination.EnsureFolders("/",run);
        if (calls.Count != 0) throw new Exception("Unexpected root operation");
        var folder = RomDestination.Normalize(@"Games\Homebrew/");
        await RomDestination.EnsureFolders(folder,run);
        if (String.Join("|",calls) != "ls /Games|ls /Games/Homebrew|mkdir /Games/Homebrew" ||
            RomDestination.FilePath(folder,@"C:\test\A & B.z64") != "/Games/Homebrew/A & B.z64" ||
            RomDestination.FilePath("/","title.n64") != "/title.n64") throw new Exception("Incorrect target");
        foreach (var path in new[]{"","/Games/../Other","/Games/Bad?","C:\\Games"}) {
            try { RomDestination.Normalize(path); throw new Exception("Invalid path accepted"); }
            catch(ArgumentException) {}
        }
        try { await RomDestination.EnsureFolders("/Offline/Child",run); throw new Exception("Connection failure ignored"); }
        catch(IOException) {}
        if (calls[calls.Count-1] != "ls /Offline") throw new Exception("Unexpected write after error");
        Console.WriteLine("ROM destination tests passed.");
    }
}
