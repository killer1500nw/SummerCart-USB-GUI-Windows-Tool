using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

class MenuTest {
    static void Main(string[] args) { Test(args[0]).GetAwaiter().GetResult(); }
    static async Task Test(string root) {
        var bytes = new byte[8192];
        bytes[0]=0x80; bytes[1]=0x37; bytes[2]=0x12; bytes[3]=0x40;
        string image=Path.Combine(root,MenuUpdate.Name);
        File.WriteAllBytes(image,new byte[4096]);
        try { MenuUpdate.Validate(image); throw new Exception("Accepted invalid ROM header"); }
        catch(InvalidDataException) {}
        string wrong=Path.Combine(root,"game.n64");
        File.WriteAllBytes(wrong,bytes);
        try { MenuUpdate.Validate(wrong); throw new Exception("Accepted wrong menu filename"); }
        catch(InvalidDataException) {}
        File.WriteAllBytes(image,bytes);
        foreach(string scenario in new[]{"replace","first install","read error","short upload","cancel","rename error"}) {
            string folder=Directory.CreateDirectory(Path.Combine(root,scenario)).FullName;
            var card=new Dictionary<string,byte[]>();
            byte[] old={8,9,1};
            if(scenario!="first install")card.Add(MenuUpdate.Target,old);
            bool wrote=false;
            Func<string,string,string,Task> run=(verb,src,dst)=>{
                if(verb=="download"){
                    if(scenario=="read error")throw new IOException("Disconnected");
                    if(!card.ContainsKey(src))throw new FileNotFoundException("FatFs error: Could not find the file");
                    File.WriteAllBytes(dst,card[src]);
                } else if(verb=="upload"){
                    wrote=true;
                    card.Add(dst,scenario=="short upload"?new byte[2]:File.ReadAllBytes(src));
                } else if(verb=="mv"){
                    if(scenario=="rename error" && src.Contains("stage")) throw new IOException("Rename failed");
                    card.Add(dst,card[src]);card.Remove(src);
                } else if(verb=="rm")card.Remove(src);
                return Task.FromResult(0);
            };
            bool failed=false;
            try { await MenuUpdate.Install(image,folder,run,b=>{
                if(scenario=="first install"?b!=null:!File.ReadAllBytes(b).SequenceEqual(old))
                    throw new Exception("Missing backup at confirmation");
                return scenario!="cancel";
            },x=>{}); }
            catch(IOException){failed=true;}
            bool success=scenario=="replace"||scenario=="first install";
            if(failed!=(!success&&scenario!="cancel") || !card[MenuUpdate.Target].SequenceEqual(success?bytes:old) ||
               (wrote&&(scenario=="read error"||scenario=="cancel")))
                throw new Exception("Failed menu test: "+scenario);
        }
        Console.WriteLine("Menu install, backup, verification, rollback and validation tests passed.");
    }
}
