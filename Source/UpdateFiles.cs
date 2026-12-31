using System.IO.Compression;
using System.Reflection;

namespace GuideRunner;

internal static class UpdateFiles {
    internal static readonly string Folder=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    internal static readonly bool Portable=Path.GetFileName(Folder).Equals("App",StringComparison.OrdinalIgnoreCase)
        &&File.Exists(Path.Combine(Folder,"..","伴途.exe"));
    internal static readonly string Root=Portable?Directory.GetParent(Folder)!.FullName:Folder;

    internal static void Stage(string work,AppRelease release,bool portable,CancellationToken token){
        string zip=Path.Combine(work,"download.zip");
        string payload=Path.Combine(work,"payload");
        Directory.CreateDirectory(payload);
        long total=0;
        using(var archive=ZipFile.OpenRead(zip)){
            if(archive.Entries.Count>10000)throw new InvalidDataException("更新文件数量异常。");
            foreach(var entry in archive.Entries){
                token.ThrowIfCancellationRequested();
                string path=entry.FullName;
                if(!path.StartsWith("伴途/",StringComparison.Ordinal)||path.Contains('\\')||path.Contains(':')||
                    path.Split('/').Any(p=>p.Length==0||p.EndsWith('.')||p.EndsWith(' ')||p.IndexOfAny(Path.GetInvalidFileNameChars())>=0))
                    throw new InvalidDataException("更新包内的文件路径无效。");
                string rel=path["伴途/".Length..];
                if(rel.StartsWith("App/",StringComparison.Ordinal)){
                    string appPath=rel[4..];
                    if(appPath.Split('/').Any(p=>p.Equals("Data",StringComparison.OrdinalIgnoreCase)||p.StartsWith('.')||
                        p.Equals("preferences.json",StringComparison.OrdinalIgnoreCase))||
                        appPath.Equals("GuideRunner.exe",StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("更新不得写入个人数据或本机启动器。");
                    if(!portable){
                        if(appPath.StartsWith("WebView2/",StringComparison.OrdinalIgnoreCase))continue;
                        rel=appPath;
                    }
                }else if(rel=="伴途.exe"){
                    if(!portable)continue;
                }else if(rel!="使用说明.txt")throw new InvalidDataException("更新包目录结构无效。");
                if(entry.Length>1024L*1024*1024||(total+=entry.Length)>4L*1024*1024*1024)
                    throw new InvalidDataException("解压大小超出限制。");
                string dest=Path.Combine(payload,rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                entry.ExtractToFile(dest);
            }
        }
        string app=portable?Path.Combine(payload,"App"):payload;
        string dll=Path.Combine(app,"GuideRunner.dll");
        if(!File.Exists(dll)||AssemblyName.GetAssemblyName(dll).Version?.ToString(3)!=release.Version.ToString())
            throw new InvalidDataException("更新包与发布版本不一致。");
        if(!release.Package!.Patch&&(!File.Exists(Path.Combine(app,"GuideRunner.runtimeconfig.json"))||
            !File.Exists(Path.Combine(app,"hostfxr.dll"))||!File.Exists(Path.Combine(app,"GuideRunner.deps.json"))||
            portable&&!File.Exists(Path.Combine(payload,"伴途.exe"))))
            throw new InvalidDataException("完整安装包缺少启动文件。");
        File.Delete(zip);
        using var source=typeof(UpdateFiles).Assembly.GetManifestResourceStream("LumowayInstaller.exe")
            ??throw new InvalidOperationException("找不到更新程序。");
        using var output=File.Open(Path.Combine(work,"install.exe"),FileMode.CreateNew,FileAccess.Write);
        source.CopyTo(output);
    }

    internal static void Start(string work,bool portable,int pid){
        var info=new ProcessStartInfo(Path.Combine(work,"install.exe")){
            WorkingDirectory=work,UseShellExecute=false,
            ArgumentList={pid.ToString(),portable?"portable":"local"}
        };
        using var installer=Process.Start(info)??throw new InvalidOperationException("更新程序未能启动。");
    }
    internal static async Task Prepare(AppRelease release,IProgress<double> progress,CancellationToken token){
        string work=Path.Combine(Root,".lumoway-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try{
            await ReleaseFeed.Download(release,Path.Combine(work,"download.zip"),progress,token);
            await Task.Run(()=>Stage(work,release,Portable,token),token);
            token.ThrowIfCancellationRequested();
            Start(work,Portable,Environment.ProcessId);
        }catch{
            try{Directory.Delete(work,true);}catch(IOException){}catch(UnauthorizedAccessException){}
            throw;
        }
    }
    internal static async Task Cleanup(Guid id){
        string work=Path.Combine(Root,".lumoway-"+id.ToString("N"));
        for(int i=0;i<30;i++){
            await Task.Delay(1000);
            if(!Directory.Exists(work))return;
            try{
                if((File.GetAttributes(work)&FileAttributes.ReparsePoint)!=0)return;
                File.Delete(Path.Combine(work,"install.exe"));
                Directory.Delete(work);return;
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
