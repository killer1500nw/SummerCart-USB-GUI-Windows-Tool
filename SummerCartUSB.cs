using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

public class TransferWindow : Form {
    readonly ListView queue = new ListView();
    readonly Label status = new Label(), helper = new Label();
    readonly ProgressBar progress = new ProgressBar();
    readonly FlowLayoutPanel actions = new FlowLayoutPanel();
    readonly TextBox destination = new TextBox();
    readonly Button send = new Button();
    readonly Panel setup = new Panel();
    readonly LinkLabel details = new LinkLabel();
    readonly Color ink = Color.FromArgb(27,44,57), accent = Color.FromArgb(0,97,92);
    string tool, lastLog = "";
    bool busy, stop;

    [STAThread] public static void Main() {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new TransferWindow());
    }
    Label Caption(Control parent, string value, int x, int y, int width, int height, int size, bool bold) {
        var l = new Label {Text=value, AutoEllipsis=true, ForeColor=ink, Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};
        l.SetBounds(x,y,width,height); parent.Controls.Add(l); return l;
    }
    Button ActionButton(string title, EventHandler click) {
        var b = new Button { Text=title, AutoSize=true, Height=36, FlatStyle=FlatStyle.Flat, BackColor=Color.White, Padding=new Padding(9,0,9,0), Margin=new Padding(0,0,8,0) };
        b.FlatAppearance.BorderColor=Color.Silver; b.Click+=click; return b;
    }
    public TransferWindow() {
        Text="SummerCart64 USB Transfer"; Font=new Font("Segoe UI",10); BackColor=Color.FromArgb(245,247,246);
        ClientSize=new Size(790,590); MinimumSize=new Size(806,629); StartPosition=FormStartPosition.CenterScreen;
        var head=new Panel {Dock=DockStyle.Top,Height=98,BackColor=ink}; Controls.Add(head);
        Caption(head,"SummerCart64",24,11,600,45,25,true).ForeColor=Color.White;
        Caption(head,"USB transfer  /  Cartridge microSD",26,59,680,28,12,false).ForeColor=Color.FromArgb(169,225,213);
        setup.SetBounds(24,109,744,47); setup.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right; Controls.Add(setup);
        helper.SetBounds(0,10,400,28); setup.Controls.Add(helper);
        var firmware = ActionButton("Firmware...", delegate {
            try { using (var window = new FirmwareWindow(PrepareDeployer())) window.ShowDialog(this); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Firmware setup"); }
        });
        firmware.Location = new Point(405, 3); setup.Controls.Add(firmware);
        var menu = ActionButton("Update menu...", delegate {
            try { using (var window = new FirmwareWindow(PrepareDeployer(), true)) window.ShowDialog(this); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Menu setup"); }
        });
        menu.Location = new Point(550, 3); setup.Controls.Add(menu);
        Caption(this,"Transfer queue",24,169,400,32,16,true);
        Caption(this,"SD folder",25,207,85,27,10,true);
        destination.Text = "/";
        destination.AccessibleName = "SD destination folder";
        destination.SetBounds(112,204,357,30);
        Controls.Add(destination);
        Caption(this,"Example: /Games/Homebrew",480,207,283,27,10,false);
        actions.SetBounds(24,240,740,42); Controls.Add(actions);
        actions.Controls.Add(ActionButton("Add files…",ChooseFiles)); actions.Controls.Add(ActionButton("Add folder…",ChooseFolder));
        actions.Controls.Add(ActionButton("Remove selected",delegate {foreach(ListViewItem row in queue.SelectedItems.Cast<ListViewItem>().ToArray())queue.Items.Remove(row); Summary();}));
        queue.View=View.Details; queue.FullRowSelect=true; queue.HideSelection=false; queue.ShowItemToolTips=true;
        queue.Columns.Add("File",360); queue.Columns.Add("Size",100); queue.Columns.Add("Transfer status",225);
        queue.SetBounds(24,288,742,177); queue.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right; Controls.Add(queue);
        status.SetBounds(24,477,635,26); status.AutoEllipsis=true; status.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right; Controls.Add(status);
        details.Text="View log"; details.SetBounds(680,477,90,24); details.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
        details.LinkClicked+=delegate {using(var f=new Form {Text="Transfer log",Width=680,Height=380,StartPosition=FormStartPosition.CenterParent}) {f.Controls.Add(new TextBox {Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,Text=lastLog}); f.ShowDialog(this);}}; Controls.Add(details);
        progress.SetBounds(24,509,742,8); progress.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right; Controls.Add(progress);
        send.SetBounds(554,532,212,42); send.Anchor=AnchorStyles.Bottom|AnchorStyles.Right; send.FlatStyle=FlatStyle.Flat; send.BackColor=accent; send.ForeColor=Color.White; send.Click+=Send; Controls.Add(send);
        try { tool=PrepareDeployer(); }
        catch(Exception ex) { lastLog="Built-in USB deployer setup failed. "+ex.Message; }
        FormClosing+=delegate(object s,FormClosingEventArgs e){if(busy){e.Cancel=true;status.Text="Wait for the current operation to finish before closing.";}}; Summary();
    }
    void Summary() {
        helper.Text=File.Exists(tool)?"Built-in USB deployer 2.20.2  |  Ready":"Built-in USB deployer unavailable. Open the log for details.";
        send.Text="Copy to microSD"; send.Enabled=File.Exists(tool) && queue.Items.Cast<ListViewItem>().Any(r=>r.SubItems[2].Text!="Copied");
        status.Text=queue.Items.Count==0?"Choose files or a folder to begin.":queue.Items.Count+" file(s) in queue";
        details.Enabled=lastLog.Length>0;
    }
    static string PrepareDeployer() {
        const string digest = "6017AF474085143A4F0270537DB48780A727CDED1DB6AD0A94F521F3025FD868";
        string directory = Path.Combine(Path.GetTempPath(),
                                        "SummerCartUSB", "tools", "2.20.2-x64");
        Directory.CreateDirectory(directory);
        string target = Path.Combine(directory, "sc64deployer.exe");
        if (MatchesDigest(target, digest)) return target;

        string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        try {
            using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("BuiltInDeployer"))
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                if (source == null) throw new InvalidDataException("The embedded deployer is missing.");
                source.CopyTo(output);
            }
            if (!MatchesDigest(temporary, digest)) throw new InvalidDataException("The embedded deployer failed its integrity check.");
            try {
                if (File.Exists(target)) File.Replace(temporary, target, null);
                else File.Move(temporary, target);
            } catch (IOException) {
                if (!MatchesDigest(target, digest)) throw;
            }
            return target;
        } finally {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    static bool MatchesDigest(string path, string expected) {
        if (!File.Exists(path)) return false;
        using (var input = File.OpenRead(path))
        using (var hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(input)).Replace("-", "") == expected;
    }

    void ChooseFiles(object s,EventArgs e) {
        using(var d=new OpenFileDialog {Multiselect=true,AddExtension=false,Filter="All files (*.*)|*.*|Nintendo 64 ROMs|*.z64;*.n64;*.v64"})if(d.ShowDialog(this)==DialogResult.OK)AddPaths(d.FileNames);
    }
    static List<string> Scan(string path) {
        var found=new List<string>(); var dirs=new Stack<string>(); dirs.Push(path);
        while(dirs.Count>0){
            string dir=dirs.Pop(); found.AddRange(Directory.GetFiles(dir));
            foreach(string child in Directory.GetDirectories(dir))if((File.GetAttributes(child)&FileAttributes.ReparsePoint)==0)dirs.Push(child);
        }
        found.Sort(StringComparer.OrdinalIgnoreCase); return found;
    }
    async void ChooseFolder(object s,EventArgs e) {
        using(var d=new FolderBrowserDialog {Description="Select a folder of files (includes subfolders)",ShowNewFolderButton=false}) {
            if(d.ShowDialog(this)!=DialogResult.OK)return; string path=d.SelectedPath; Lock(true); send.Enabled=false; status.Text="Scanning folder…";
            try {var files=await Task.Run(()=>Scan(path)); AddPaths(files);}catch(Exception ex){MessageBox.Show(ex.Message,"Folder scan stopped");}
            finally {Lock(false);}
        }
    }
    void AddPaths(IEnumerable<string> paths) {
        var names=new HashSet<string>(queue.Items.Cast<ListViewItem>().Select(r=>r.Text),StringComparer.OrdinalIgnoreCase);
        var conflicts=new List<string>(); int count=0; queue.BeginUpdate();
        try {foreach(string p in paths){
            var f=new FileInfo(p); if(!f.Exists)continue;
            if(f.Name.Equals("sc64menu.n64",StringComparison.OrdinalIgnoreCase)||!names.Add(f.Name)){conflicts.Add(p);continue;}
            var row=new ListViewItem(new[]{f.Name,(f.Length/1048576.0).ToString("0.##")+" MiB","Queued"});row.Tag=p;row.ToolTipText=p;queue.Items.Add(row);count++;
        }}catch(Exception ex){MessageBox.Show(ex.Message);}finally{queue.EndUpdate();}
        Summary();status.Text="Added "+count+" file(s).";
        if(conflicts.Count>0){lastLog=string.Join(Environment.NewLine,conflicts);details.Enabled=true;status.Text+=" Skipped "+conflicts.Count+" duplicate name(s) or menu file(s). See log.";}
    }
    void Lock(bool value){busy=value;destination.Enabled=setup.Enabled=actions.Enabled=!value;if(!value){bool pending=queue.Items.Cast<ListViewItem>().Any(r=>r.SubItems[2].Text!="Copied");send.Text="Copy to microSD";send.Enabled=pending && File.Exists(tool);}}
    async void Send(object sender,EventArgs e) {
        if(busy){stop=true;send.Enabled=false;send.Text="Stopping after ROM…";return;}
        try { tool=PrepareDeployer(); } catch(Exception ex){lastLog=ex.Message;details.Enabled=true;status.Text="USB deployer unavailable. Open the log for details.";return;}
        var pending=queue.Items.Cast<ListViewItem>().Where(r=>r.SubItems[2].Text!="Copied").ToList();
        string folder;
        try { folder = RomDestination.Normalize(destination.Text); }
        catch (ArgumentException ex) { MessageBox.Show(this, ex.Message, "SD destination"); destination.Focus(); return; }
        destination.Text = folder;
        if(MessageBox.Show(this,"Copy "+pending.Count+" file(s) to "+folder+" on the microSD card? Existing files with matching names may be replaced. Keep the N64 powered off and USB connected during copying.","Copy files",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        Lock(true);stop=false;send.Text="Stop after current file";progress.Value=0;progress.Maximum=pending.Count;lastLog="";
        try {
            status.Text = "Preparing SD folder " + folder;
            await RomDestination.EnsureFolders(folder, (verb, path) => MenuUpdate.Command(tool, verb, path, null));
            foreach(var row in pending){
            if(stop) break;
            status.Text="Copying "+(progress.Value+1)+" of "+pending.Count+" · "+row.Text;row.SubItems[2].Text="Copying…";row.EnsureVisible();lastLog+=row.Text+Environment.NewLine;
            try {string path=(string)row.Tag;if(!File.Exists(path))throw new IOException("Source file is missing.");await MenuUpdate.Command(tool,"upload",path,RomDestination.FilePath(folder,path));row.ToolTipText=path+"  →  "+RomDestination.FilePath(folder,path);}
            catch(Exception ex){row.SubItems[2].Text="Failed";lastLog+=ex.Message+Environment.NewLine;status.Text="Stopped at "+row.Text+". Open the log for details.";return;}
            row.SubItems[2].Text="Copied";progress.Value++;if(stop)break;
        }status.Text=progress.Value==pending.Count?"Transfer complete · "+progress.Value+" file(s) copied.":"Stopped after "+progress.Value+" file(s). Remaining files are queued.";}
        catch (Exception ex) { lastLog += folder + Environment.NewLine + ex.Message; status.Text = "Could not prepare " + folder + ". Open the log for details."; }
        finally {Lock(false);details.Enabled=true;}
    }
}
