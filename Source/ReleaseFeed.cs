using System.Net;
using System.Net.Http;
using System.Security.Cryptography;

namespace GuideRunner;

internal sealed record UpdatePackage(long Id,string Name,long Bytes,string Digest,bool Patch);
internal sealed record AppRelease(Version Version,string Notes,UpdatePackage? Package,bool Private);

internal static class ReleaseFeed {
    const string Repo="repos/SSS19898684/Lumoway/releases/";
    static readonly HttpClient client=new(){
        BaseAddress=new Uri("https://api.github.com/"),Timeout=Timeout.InfiniteTimeSpan,
        DefaultRequestHeaders={{"User-Agent","Lumoway-Updater"}}
    };
    internal static readonly Version Current=Version.Parse(typeof(Main).Assembly.GetName().Version!.ToString(3));
    internal static string DisplayVersion(Version version)=>version.ToString(version.Build==0?2:3);
#if DEBUG
    static readonly string GitHub=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"GitHub CLI","gh.exe");
#endif
    internal static AppRelease? Parse(string json,Version current,bool authenticated){
        using var doc=JsonDocument.Parse(json);
        var r=doc.RootElement;
        if(r.GetProperty("draft").GetBoolean()||r.GetProperty("prerelease").GetBoolean())return null;
        var tag=r.GetProperty("tag_name").GetString()??"";
        if(!Regex.IsMatch(tag,@"^v?\d+\.\d+\.\d+$")||!Version.TryParse(tag.TrimStart('v'),out var version))
            throw new InvalidDataException("无法识别发布版本号。");
        if(version<=current)return null;
        UpdatePackage? package=null;
        foreach(var entry in r.GetProperty("assets").EnumerateArray()){
            string name=entry.GetProperty("name").GetString()??"";
            var match=Regex.Match(name,@"^Lumoway-update-(?<from>\d+\.\d+\.\d+(?:-\d+\.\d+\.\d+)*)-to-(?<to>\d+\.\d+\.\d+)-win-x64\.zip$");
            bool patch=match.Success&&match.Groups["to"].Value==version.ToString()&&
                match.Groups["from"].Value.Split('-').Contains(current.ToString());
            if(!patch&&name!=$"Lumoway-{version}-win-x64.zip")continue;
            if(!entry.TryGetProperty("digest",out var hash)||hash.GetString() is not string digest||
                !Regex.IsMatch(digest,@"^sha256:[0-9a-fA-F]{64}$"))continue;
            long bytes=entry.GetProperty("size").GetInt64(),id=entry.GetProperty("id").GetInt64();
            if(bytes<=0||bytes>2L*1024*1024*1024||id<=0)continue;
            package=new(id,name,bytes,digest[7..],patch);
            if(patch)break;
        }
        string notes=r.TryGetProperty("body",out var body)?body.GetString()??"":"";
        return new(version,notes.Trim(),package,authenticated);
    }

#if DEBUG
    // For private beta releases let the signed-in CLI perform the API request.
    // Never read a token or pass credentials to the browser.
    static async Task FromCli(string endpoint,bool asset,Func<Stream,Task> consume,CancellationToken token){
        if(!File.Exists(GitHub))throw new InvalidOperationException("当前无法访问发布页。私有测试需要已登录且有仓库权限的 GitHub CLI。");
        var info=new ProcessStartInfo(GitHub){
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,
            WorkingDirectory=Path.GetDirectoryName(GitHub)!,
            ArgumentList={"api","--hostname","github.com",Repo+endpoint}
        };
        if(asset){info.ArgumentList.Add("-H");info.ArgumentList.Add("Accept: application/octet-stream");}
        info.Environment["GH_PROMPT_DISABLED"]="1";
        using var p=Process.Start(info)!;
        using var reg=token.Register(()=>{try{p.Kill();}catch(Exception){}});
        var errors=p.StandardError.ReadToEndAsync();
        try{
            await consume(p.StandardOutput.BaseStream);
            await p.WaitForExitAsync(token);
            await errors;
            if(p.ExitCode!=0)throw new InvalidOperationException("无法读取发布信息，请检查网络及 GitHub CLI 的仓库访问权限。");
        }finally{if(!p.HasExited)p.Kill();}
    }

#endif
    internal static async Task<AppRelease?> Check(Version current,CancellationToken token){
        using var response=await client.GetAsync(Repo+"latest",token).ConfigureAwait(false);
#if DEBUG
        bool auth=response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized;
        string json="";
        if(auth){
            await FromCli("latest",false,async stream=>{
                using var reader=new StreamReader(stream);
                json=await reader.ReadToEndAsync(token);
            },token);
        }else json=await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync(token);
        return Parse(json,current,auth);
#else
        return Parse(await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync(token),current,false);
#endif
    }
    internal static async Task Download(AppRelease release,string destination,IProgress<double> progress,CancellationToken token){
        var asset=release.Package!;
        var endpoint="assets/"+asset.Id;
        async Task Receive(Stream stream){
            await using var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true);
            await CopyVerified(stream,output,asset,progress,token);
        }
#if DEBUG
        if(release.Private){await FromCli(endpoint,true,Receive,token);return;}
#endif
        {
            using var request=new HttpRequestMessage(HttpMethod.Get,Repo+endpoint);
            request.Headers.Accept.ParseAdd("application/octet-stream");
            using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
            await Receive(await response.EnsureSuccessStatusCode().Content.ReadAsStreamAsync(token));
        }
    }
    internal static async Task CopyVerified(Stream input,Stream output,UpdatePackage asset,IProgress<double> progress,CancellationToken token){
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer=new byte[131072];
        long total=0,last=0;
        int n;
        while((n=await input.ReadAsync(buffer,token))>0){
            total+=n;
            if(total>asset.Bytes)throw new InvalidDataException("下载文件大小异常。");
            hash.AppendData(buffer,0,n);
            await output.WriteAsync(buffer.AsMemory(0,n),token);
            if(total-last>524288||total==asset.Bytes){progress.Report((double)total/asset.Bytes);last=total;}
        }
        if(total!=asset.Bytes||!Convert.ToHexString(hash.GetHashAndReset()).Equals(asset.Digest,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("更新包校验失败，已取消安装。");
    }
}
