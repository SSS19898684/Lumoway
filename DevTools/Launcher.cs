using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("伴途")]
[assembly: System.Reflection.AssemblyProduct("伴途 · lumoway")]

internal static class Launcher
{
    [STAThread]
    static int Main(string[] args)
    {
        string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Release", "GuideRunner");
        string program = Path.Combine(folder, "GuideRunner.exe");
        try
        {
            var start = new ProcessStartInfo(program, args.Length == 1 && args[0] == "--render" ? "--render" : "")
            {
                WorkingDirectory = folder,
                UseShellExecute = false
            };
            using (Process app = Process.Start(start))
            {
                if (start.Arguments.Length == 0) return 0;
                app.WaitForExit();
                return app.ExitCode;
            }
        }
        catch (Exception error)
        {
            MessageBox.Show("无法打开伴途。请保留伴途文件夹内的 Release 目录。\n\n" +
                program + "\n" + error.Message, "伴途", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }
}
