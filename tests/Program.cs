using System.IO;
using System.Windows;
using LichDay;

class Checks {
    static void Check(bool ok,string name) {
        if(!ok) throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    [STAThread] static void Main(){
        var folder=Directory.CreateTempSubdirectory();
        var path=Path.Combine(folder.FullName,"test.db");
        var s=new Store(path);
        var d=new DateOnly(2024,2,29);
        s.Save(d,"");
        Check(s.Read()[d]=="","optional");
        s.Save(d,"Luyện nói '📚'\nBài 2");
        s.Save(d.AddDays(1),"");
        var rows=new Store(path).Read();
        Check(rows.Count==2 && rows[d].Contains("📚"),"restart and unique date");
        Check(Store.Total(rows,d)==250000 && Store.Total(rows)==500000,"month vs cumulative");
        var backup=s.Export();
        s.Delete(d);
        Check(s.Read().Count==1,"delete");
        foreach(var bad in new[]{"{}","null","[{}]",backup.Replace("2024-03-01","2024-02-29"),backup.Replace("250000","1")}){
            try {s.Restore(bad);} catch(Exception){continue;}
            throw new Exception("accepted invalid backup");
        }
        Check(s.Read().Count==1,"invalid backup preserves data");
        s.Restore(backup);
        Check(s.Read()[d]==rows[d],"restore");
        var portable=Path.Combine(folder.FullName,"Lịch dạy mới");
        var copy=Store.Portable(portable,path,()=>true);
        Check(copy.Export()==backup && File.Exists(Path.Combine(portable,"Data","lich.db")),"copy legacy");
        copy.Delete(d);
        Check(s.Export()==backup && Store.Portable(portable,path,()=>throw new Exception()).Read().Count==1,"independent and never overwrite");
        Check(Store.Portable(Path.Combine(folder.FullName,"clean"),path,()=>false).Read().Count==0,"decline migration");
        Check(Store.Portable(Path.Combine(folder.FullName,"fresh"),path+".absent",()=>throw new Exception()).Read().Count==0,"new machine");
        Check(PrivateFeed.Api=="https://api.github.com/repos/ccthhne/LichDay/releases/","fixed GitHub API");
        Check(PrivateFeed.CliPath==Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"GitHub CLI","gh.exe"),"trusted CLI path");
        Check(PrivateFeed.SafeRedirect(new Uri("https://release-assets.githubusercontent.com/foo"))
            && !PrivateFeed.SafeRedirect(new Uri("https://release-assets.githubusercontent.com.example.org/foo"))
            && !PrivateFeed.SafeRedirect(new Uri("http://release-assets.githubusercontent.com/foo")),"asset host restriction");
        var vault=new TokenVault("LichDay-Test-"+Guid.NewGuid());
        try{
            vault.Save("dummy-test-value");
            Check(vault.Read()=="dummy-test-value","Windows credential roundtrip");
        }finally{vault.Clear();}
        Check(vault.Read()==null,"forget credential");
        if(Environment.GetEnvironmentVariable("LICHDAY_RELEASE_TEST")=="1"){
            using var feed=new PrivateFeed(Console.ReadLine()!);
            var info=feed.Latest(default).GetAwaiter().GetResult();
            Check(info.Version=="1.2.1","authenticated signed manifest");
            using var asset=feed.Download(default).GetAwaiter().GetResult();
            using var stream=asset.Content.ReadAsStream();
            Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream))==info.Sha256,"authenticated binary hash");
        }
        using var signing=System.Security.Cryptography.ECDsa.Create();
        var hash=new string('A',64);
        var signature=Convert.ToBase64String(signing.SignData(System.Text.Encoding.UTF8.GetBytes("LichDay-win-x64\n1.3.0\n"+hash),System.Security.Cryptography.HashAlgorithmName.SHA256));
        var release=new Release("1.3.0",hash,signature);
        Check(release.Valid(signing) && !(release with {Version="1.4.0"}).Valid(signing)
            && !(release with {Sha256=new string('B',64)}).Valid(signing),"signed version and digest");
        var app=new Application();
        var w=new MainWindow(s);
        w.Show();
        w.Display(new DateOnly(2024,3,1));
        Check(w.Cells.Children.Count==35 && w.Count.Text=="1 buổi","March leap boundary");
        w.Display(new DateOnly(2026,11,1));
        Check(w.Cells.Children.Count==42 && w.Count.Text=="0 buổi","six weeks");
        var link=Path.Combine(folder.FullName,"Lịch dạy.lnk");
        Shortcuts.Set(link,true);
        Check(File.Exists(link),"shortcut");
        Shortcuts.Set(link,false);
        Check(!File.Exists(link),"remove shortcut");
        var panel=(System.Windows.Controls.Grid)w.Content;
        var bar=(System.Windows.Controls.DockPanel)panel.Children[0];
        void Click(System.Windows.Controls.Button b)=>b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        void Probe(System.Windows.Controls.Button b,string title,bool save=false){
            bool found=false;
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
            timer.Tick+=(_,_)=>{
                foreach(var dialog in app.Windows.OfType<Window>().Where(x=>x.Owner==w).ToList()){
                    if(!dialog.IsLoaded || !dialog.IsVisible)continue;
                    timer.Stop();
                    var body=(System.Windows.Controls.StackPanel)dialog.Content;
                    found=((System.Windows.Controls.TextBlock)body.Children[0]).Text.StartsWith(title);
                    if(title=="Phần mềm điểm danh lịch học")
                        found &= body.Children.OfType<System.Windows.Controls.TextBlock>().Any(t=>t.Text=="Phiên bản: 1.2.1");
                    if(save) Click(body.Children.OfType<System.Windows.Controls.StackPanel>().Single().Children
                        .OfType<System.Windows.Controls.Button>().Single(x=>Equals(x.Content,"Lưu buổi")));
                    else dialog.Close();
                }
            };
            timer.Start();
            Click(b);
            Check(found,title);
        }
        Probe((System.Windows.Controls.Button)bar.Children[0],"Cài đặt");
        Probe((System.Windows.Controls.Button)bar.Children[1],"Phần mềm điểm danh lịch học");
        Probe((System.Windows.Controls.Button)((System.Windows.Controls.Border)w.Cells.Children[8]).Child,"Ghi buổi dạy",true);
        Check(w.Count.Text=="1 buổi","save from UI");
        var backupPath=Path.Combine(folder.FullName,"save.json");
        File.WriteAllText(backupPath,"old");
        s.ExportTo(backupPath);
        Check(File.ReadAllText(backupPath)==s.Export(),"replace backup");
        Check(Shortcuts.Location(Environment.SpecialFolder.Startup).EndsWith("LichDay-Portable-6bb386ca.lnk"),"private startup name");
        w.Close();
        folder.Delete(true);
    }
}
