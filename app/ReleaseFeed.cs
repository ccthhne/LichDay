using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace LichDay;

public sealed class ReleaseFeed : IDisposable
{
    public const string Api="https://api.github.com/repos/ccthhne/LichDay/releases/";
    readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false});
    long executable;
    public ReleaseFeed()
    {
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LichDay-Windows/"+typeof(ReleaseFeed).Assembly.GetName().Version!.ToString(3));
    }
    public static bool SafeRedirect(Uri location)=>location.IsAbsoluteUri && location.Scheme=="https"
        && location.IsDefaultPort && location.UserInfo=="" &&
        location.Host is "release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "github-releases.githubusercontent.com";

    async Task<HttpResponseMessage> Get(string path,bool asset,CancellationToken ct)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,Api+path);
        request.Headers.Accept.ParseAdd(asset?"application/octet-stream":"application/vnd.github+json");
        var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
        if(asset && response.StatusCode==HttpStatusCode.Found)
        {
            var url=response.Headers.Location;
            response.Dispose();
            if(url==null || !SafeRedirect(url))throw new InvalidDataException("Địa chỉ tải tệp không hợp lệ.");
            response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct);
        }
        if(response.StatusCode==HttpStatusCode.OK)return response;
        var code=(int)response.StatusCode;
        response.Dispose();
        throw new IOException($"GitHub trả về {code}. Hãy thử lại sau.");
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
