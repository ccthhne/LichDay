using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Diagnostics;

namespace LichDay;

public sealed class PrivateFeed : IDisposable
{
    public const string Api="https://api.github.com/repos/ccthhne/LichDay/releases/";
    readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false});
    public static readonly string CliPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"GitHub CLI","gh.exe");
    readonly string? token;
    long executable;
    public PrivateFeed(string? credential)
    {
        token=credential;
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LichDay-Windows/1.2.1");
    }
    public static bool SafeRedirect(Uri location)=>location.IsAbsoluteUri && location.Scheme=="https"
        && location.IsDefaultPort && location.UserInfo=="" &&
        location.Host is "release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "github-releases.githubusercontent.com";

    async Task<HttpResponseMessage> Get(string path,bool asset,CancellationToken ct)
    {
        if(token==null)return await ViaCli(path,asset,ct);
        using var request=new HttpRequestMessage(HttpMethod.Get,Api+path);
        request.Headers.Authorization=new("Bearer",token);
        request.Headers.Accept.ParseAdd(asset?"application/octet-stream":"application/vnd.github+json");
        var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
        if(asset && response.StatusCode==HttpStatusCode.Found)
        {
            var url=response.Headers.Location;
            response.Dispose();
            if(url==null || !SafeRedirect(url))throw new InvalidDataException("Địa chỉ tải tệp không hợp lệ.");
            // Do not forward Authorization to the signed asset URL.
            response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct);
        }
        if(response.StatusCode==HttpStatusCode.OK)return response;
        var code=(int)response.StatusCode;
        response.Dispose();
        throw new IOException($"GitHub trả về {code}. Kiểm tra quyền đọc kho, hạn token và bản phát hành.");
    }
    static async Task<HttpResponseMessage> ViaCli(string path,bool asset,CancellationToken ct)
    {
        var start=new ProcessStartInfo(CliPath){UseShellExecute=false,CreateNoWindow=true,
            WorkingDirectory=Path.GetDirectoryName(CliPath)!,RedirectStandardOutput=true,RedirectStandardError=true};
        start.Environment["GH_PROMPT_DISABLED"]="1";
        start.Environment.Remove("GH_DEBUG");
        foreach(var arg in new[]{"api","--hostname","github.com","-H",
            asset?"Accept: application/octet-stream":"Accept: application/vnd.github+json",
            "/repos/ccthhne/LichDay/releases/"+path})start.ArgumentList.Add(arg);
        using var process=Process.Start(start)!;
        var output=new FileStream(Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()),FileMode.CreateNew,
            FileAccess.ReadWrite,FileShare.None,81920,FileOptions.DeleteOnClose|FileOptions.Asynchronous);
        try
        {
            var errors=process.StandardError.BaseStream.CopyToAsync(Stream.Null,ct);
            var buffer=new byte[81920];
            int count;
            while((count=await process.StandardOutput.BaseStream.ReadAsync(buffer,ct))>0){
                if(output.Length+count>350_000_000)throw new InvalidDataException("Tệp quá lớn.");
                await output.WriteAsync(buffer.AsMemory(0,count),ct);
            }
            await process.WaitForExitAsync(ct);
            await errors;
            if(process.ExitCode!=0)throw new IOException("Kiểm tra đăng nhập GitHub CLI và quyền truy cập ccthhne/LichDay.");
            output.Position=0;
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(output)};
        }
        catch{output.Dispose();if(!process.HasExited)process.Kill();throw;}
    }
    public async Task<Release> Latest(CancellationToken ct)
    {
        using var response=await Get("latest",false,ct);
        await response.Content.LoadIntoBufferAsync(1024*1024,ct);
        using var doc=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
        var root=doc.RootElement;
        long Asset(string name)=>root.GetProperty("assets").EnumerateArray()
            .Single(a=>a.GetProperty("name").GetString()==name).GetProperty("id").GetInt64();
        using var manifest=await Get("assets/"+Asset("release.json"),true,ct);
        await manifest.Content.LoadIntoBufferAsync(16384,ct);
        var release=Updates.Verify(await manifest.Content.ReadAsStringAsync(ct));
        if(root.GetProperty("tag_name").GetString()!="v"+release.Version)
            throw new InvalidDataException("Phiên bản không khớp với chữ ký.");
        executable=Asset("LichDay.exe");
        return release;
    }
    public Task<HttpResponseMessage> Download(CancellationToken ct)=>executable>0?
        Get("assets/"+executable,true,ct):throw new InvalidOperationException();
    public void Dispose()=>client.Dispose();
}
