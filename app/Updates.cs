using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;

namespace LichDay;

public record Release(string Version,string Sha256,string Signature)
{
    public bool Valid(ECDsa key)=>key.VerifyData(Encoding.UTF8.GetBytes($"LichDay-win-x64\n{Version}\n{Sha256}"),
        Convert.FromBase64String(Signature),HashAlgorithmName.SHA256);
}

public static class Updates
{
    const string PublicKey="MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEVKnHQOAZBJp5g9OWY2fgztISV27cC3aKD3vIhHW3aiktZTny0L4oD0irMSYpSfuSvxh324iC3DPDiitPH50mxg==";
    public static readonly string Root=Path.GetDirectoryName(Environment.ProcessPath!)!;
    static readonly string Target=Path.Combine(Root,"LichDay.exe");
    static readonly string Next=Target+".new";
    static readonly string Previous=Target+".previous";
    static readonly string Helper=Path.Combine(Root,"LichDay.Update.exe");
    static readonly string Manifest=Target+".release";
    static readonly Version Current=typeof(Updates).Assembly.GetName().Version!;

    internal static Release Verify(string json)
    {
        var release=JsonSerializer.Deserialize<Release>(json);
        using var key=ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKey),out _);
        if(release==null || !release.Valid(key))throw new InvalidDataException("Chữ ký bản phát hành không hợp lệ.");
        return release;
    }
    static void VerifyFile(Release release)
    {
        using var input=File.OpenRead(Next);
        if(Convert.ToHexString(SHA256.HashData(input))!=release.Sha256 ||
            FileVersionInfo.GetVersionInfo(Next).FileVersion!=release.Version+".0")
            throw new InvalidDataException("Tệp cập nhật sai phiên bản hoặc bị hỏng.");
    }
    public static async Task<bool> Check(string? token,Action<string> progress)
    {
        using var feed=new PrivateFeed(token);
        using var limit=new CancellationTokenSource(TimeSpan.FromMinutes(15));
        progress("Đang kiểm tra…");
        var release=await feed.Latest(limit.Token);
        if(Version.Parse(release.Version)<=Current)return false;
        progress($"Đang tải {release.Version}…");
        try
        {
            using var response=await feed.Download(limit.Token);
            response.EnsureSuccessStatusCode();
            await using(var input=await response.Content.ReadAsStreamAsync(limit.Token))
            await using(var output=new FileStream(Next,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
            {
                var buffer=new byte[81920];
                int n;
                while((n=await input.ReadAsync(buffer,limit.Token))!=0)
                {
                    if(output.Length+n>350_000_000)throw new InvalidDataException("Bản cập nhật quá lớn.");
                    await output.WriteAsync(buffer.AsMemory(0,n),limit.Token);
                    progress($"Đang tải {release.Version} · {output.Length/1048576} MB");
                }
            }
            progress("Đang xác minh…");
            await Task.Run(()=>VerifyFile(release));
            File.WriteAllText(Manifest,JsonSerializer.Serialize(release));
            File.Copy(Target,Helper,true);
            Start(Helper,"--apply "+Environment.ProcessId);
            return true;
        }
        catch{File.Delete(Next);throw;}
    }
    static Process Start(string file,string args)=>Process.Start(new ProcessStartInfo(file,args){
        WorkingDirectory=Root,UseShellExecute=false})!;

    public static void Ready(string[] args)
    {
        if(args.Length==2 && args[0]=="--ready" && Guid.TryParseExact(args[1],"N",out _)
            && EventWaitHandle.TryOpenExisting(@"Local\LichDay-"+args[1],out var evt))
        {
            using(evt)evt.Set();
        }
        else if(string.Equals(Environment.ProcessPath,Target,StringComparison.OrdinalIgnoreCase))
        {
            try{File.Delete(Helper);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    public static void Apply(string[] args)
    {
        if(!string.Equals(Environment.ProcessPath,Helper,StringComparison.OrdinalIgnoreCase)
            || args.Length!=2 || !int.TryParse(args[1],out int pid))return;
        bool replaced=false;
        try
        {
            try
            {
                using var old=Process.GetProcessById(pid);
                if(!old.WaitForExit(30000))throw new TimeoutException("Phiên cũ chưa đóng.");
            }
            catch(ArgumentException){} // Parent already exited.
            var release=Verify(File.ReadAllText(Manifest));
            if(Version.Parse(release.Version)<=Current)throw new InvalidDataException("Phiên bản không mới hơn.");
            VerifyFile(release);
            var token=Guid.NewGuid().ToString("N");
            using var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\LichDay-"+token);
            File.Replace(Next,Target,Previous);
            replaced=true;
            using var next=Start(Target,"--ready "+token);
            for(int i=0;i<120;i++)
            {
                if(ready.WaitOne(500))
                {
                    replaced=false;
                    try{File.Delete(Previous);File.Delete(Manifest);}
                    catch(IOException){}catch(UnauthorizedAccessException){}
                    return;
                }
                if(next.HasExited)break;
            }
            if(!next.HasExited){next.Kill();next.WaitForExit();}
            throw new IOException("Bản mới không khởi động được.");
        }
        catch(Exception ex)
        {
            try
            {
                if(replaced)File.Replace(Previous,Target,null);
                if(File.Exists(Target))Start(Target,"");
            }
            catch(Exception recovery){MessageBox.Show(recovery.Message,"Lỗi khôi phục");}
            MessageBox.Show(ex.Message,"Không thể hoàn tất cập nhật");
        }
    }
}
