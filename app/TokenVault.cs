using System.ComponentModel;
using System.Runtime.InteropServices;

namespace LichDay;

public sealed class TokenVault(string target)
{
    const int Generic=1, LocalMachine=2, NotFound=1168;
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Credential
    {
        public int Flags,Type;
        public string Target;
        public IntPtr Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public int Size;
        public IntPtr Blob;
        public int Persist,Count;
        public IntPtr Attributes,Alias;
        public string User;
    }
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CredReadW(string target,int type,int flags,out IntPtr result);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CredWriteW(ref Credential entry,int flags);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CredDeleteW(string target,int type,int flags);
    [DllImport("advapi32.dll")] static extern void CredFree(IntPtr ptr);
    public string? Read()
    {
        if(!CredReadW(target,Generic,0,out var ptr))
        {
            var code=Marshal.GetLastWin32Error();
            if(code==NotFound)return null;
            throw new Win32Exception(code);
        }
        try
        {
            var entry=Marshal.PtrToStructure<Credential>(ptr);
            return Marshal.PtrToStringUni(entry.Blob,entry.Size/2);
        }
        finally{CredFree(ptr);}
    }
    public void Save(string token)
    {
        var entry=new Credential{Target=target,Type=Generic,User="GitHub",Persist=LocalMachine,
            Size=token.Length*2,Blob=Marshal.StringToCoTaskMemUni(token)};
        try{if(!CredWriteW(ref entry,0))throw new Win32Exception(Marshal.GetLastWin32Error());}
        finally{Marshal.ZeroFreeCoTaskMemUnicode(entry.Blob);}
    }
    public void Clear()
    {
        if(!CredDeleteW(target,Generic,0) && Marshal.GetLastWin32Error()!=NotFound)
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
