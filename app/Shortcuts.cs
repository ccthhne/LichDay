using System.IO;

namespace LichDay;
public static class Shortcuts
{
    public static string Location(Environment.SpecialFolder folder)=>
        Path.Combine(Environment.GetFolderPath(folder,Environment.SpecialFolderOption.Create),
            folder==Environment.SpecialFolder.Startup?"LichDay-Portable-6bb386ca.lnk":"Lịch dạy Portable.lnk");
    public static void Set(string path,bool enabled)
    {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true)!)!;
        var exe=Environment.ProcessPath!;
        // WScript converts the shortcut filename to the system ANSI code page.
        var temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".lnk");
        try
        {
            if(File.Exists(path))
            {
                File.Copy(path,temp);
                if(!string.Equals((string)shell.CreateShortcut(temp).TargetPath,exe,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Đã có lối tắt cùng tên của ứng dụng khác.");
                if(!enabled)File.Delete(path);
                return;
            }
            if(!enabled)return;
            dynamic link=shell.CreateShortcut(temp);
            link.TargetPath=exe;
            link.WorkingDirectory=Path.GetDirectoryName(exe);
            link.IconLocation=exe+",0";
            link.Save();
            File.Copy(temp,path);
        }
        finally {File.Delete(temp);}
    }
}
