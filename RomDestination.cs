using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

internal static class RomDestination {
    internal static string Normalize(string input) {
        string path = input.Trim().Replace('\\', '/');
        if (path.Length == 0 || path.StartsWith("//"))
            throw new ArgumentException("Enter an SD folder such as /Games, or / for the card root.");
        var parts = path.Split(new[]{'/'}, StringSplitOptions.RemoveEmptyEntries);
        foreach (string part in parts) {
            if (part.Length > 255 || part.EndsWith(".") || part.EndsWith(" ") ||
                part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("Invalid SD folder name: " + part);
        }
        return "/" + String.Join("/", parts);
    }

    internal static string FilePath(string folder, string source) {
        return folder.TrimEnd('/') + "/" + Path.GetFileName(source);
    }

    internal static async Task EnsureFolders(string folder, Func<string,string,Task> command) {
        string current = "";
        foreach (string part in folder.Split(new[]{'/'}, StringSplitOptions.RemoveEmptyEntries)) {
            current += "/" + part;
            try { await command("ls", current); continue; }
            catch (IOException ex) {
                if (!ex.Message.Contains("FatFs error: Could not find the file") &&
                    !ex.Message.Contains("FatFs error: Could not find the path")) throw;
            }
            await command("mkdir", current);
        }
    }
}
