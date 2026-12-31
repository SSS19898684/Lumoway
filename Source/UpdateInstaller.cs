// Shared with the small Windows installer compiled separately so that no file
// from the running .NET 8 application is locked during replacement.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
#if INSTALLER
using System.Windows.Forms;
#endif

namespace GuideRunner {
    internal static class UpdateInstaller {
        internal static void Apply(string root,string work,Action restart){
            string incoming=Path.Combine(work,"payload"),backup=Path.Combine(work,"original");
            var changed=new Stack<string>();
            try{
                foreach(string file in Directory.GetFiles(incoming,"*",SearchOption.AllDirectories)){
                    string rel=file.Substring(incoming.Length+1);
                    string target=Path.Combine(root,rel),old=Path.Combine(backup,rel);
                    string folder=Path.GetDirectoryName(target)??String.Empty;
                    for(var d=new DirectoryInfo(folder);d!=null&&!String.Equals(d.FullName,root,StringComparison.OrdinalIgnoreCase);d=d.Parent)
                        if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("目标目录包含链接。");
                    Directory.CreateDirectory(folder);
                    if(File.Exists(target)){
                        if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("目标文件包含链接。");
                        Directory.CreateDirectory(Path.GetDirectoryName(old)??String.Empty);
                        File.Replace(file,target,old);
                    }else File.Move(file,target);
                    changed.Push(rel);
                }
                restart();
            }catch{
                bool restored=true;
                foreach(string rel in changed){
                    string target=Path.Combine(root,rel),old=Path.Combine(backup,rel);
                    try{
                        if(File.Exists(old))File.Copy(old,target,true);
                        else File.Delete(target);
                    }catch{restored=false;}
                }
                if(!restored)throw new IOException("未能完全还原，请保留备份目录并手动恢复。\n"+backup);
                throw;
            }
        }
#if INSTALLER
        [STAThread] static int Main(string[] args){
            var dir=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            Guid id;
            int pid;
            if(args.Length!=2||!Int32.TryParse(args[0],out pid)||!dir.Name.StartsWith(".lumoway-")||
               !Guid.TryParseExact(dir.Name.Substring(9),"N",out id))return 2;
            string root=dir.Parent.FullName;
            string exe=Path.Combine(root,args[1]=="portable"?"伴途.exe":"GuideRunner.exe");
            try{
                try{
                    using(var parent=Process.GetProcessById(pid))
                        if(!parent.WaitForExit(30000))throw new IOException("伴途尚未退出，请稍后再试。");
                }catch(ArgumentException){ /* already closed */ }
                if(!File.Exists(exe))throw new IOException("找不到伴途启动程序。");
                bool owner;
                using(var guard=new Mutex(true,@"Local\GuideRunner.Desktop.01",out owner)){
                    if(!owner)throw new IOException("伴途已重新打开，请退出后再试。");
                    Apply(root,dir.FullName,delegate{
                        guard.ReleaseMutex();
                        guard.Dispose();
                        Process.Start(new ProcessStartInfo(exe,"--updated "+id.ToString("N")){WorkingDirectory=root,UseShellExecute=false});
                    });
                }
                try{
                    Directory.Delete(Path.Combine(dir.FullName,"payload"),true);
                    if(Directory.Exists(Path.Combine(dir.FullName,"original")))Directory.Delete(Path.Combine(dir.FullName,"original"),true);
                }catch(IOException){}catch(UnauthorizedAccessException){}
                return 0;
            }catch(Exception ex){
                MessageBox.Show("本次更新未完成。\n"+ex.Message,"伴途 · 更新",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return 1;
            }
        }
#endif
    }
}