using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace DWM.Shared.Integrations;

/// <summary>Generic Windows credentials, protected for the signed-in user; never a repo or JSON export.</summary>
public sealed class WindowsSecretStore(string appId) : ISecretStore
{
    private static readonly object Sync=new();
    private string Target(string key) => $"{appId}/Productivity/{key}";
    public string? Read(string key)
    {
        lock(Sync) return ReadCore(key);
    }
    private string? ReadCore(string key)
    {
        var head=ReadRaw(key);
        if(head==null || !head.StartsWith("chunks:",StringComparison.Ordinal)) return head;
        var parts=head.Split(':'); var count=int.Parse(parts[2],System.Globalization.CultureInfo.InvariantCulture);
        if(count is <1 or >100) throw new InvalidDataException("Invalid protected credential manifest.");
        return string.Concat(Enumerable.Range(0,count).Select(i=>ReadRaw(key+"/"+parts[1]+"/"+i)??throw new InvalidDataException("Protected credential is incomplete. Reconnect.")));
    }
    private string? ReadRaw(string key)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (!CredRead(Target(key),1,0,out var pointer))
        {
            var error=Marshal.GetLastWin32Error(); if(error==1168) return null; throw new Win32Exception(error);
        }
        try
        {
            var c=Marshal.PtrToStructure<Credential>(pointer); var data=new byte[c.Size];
            Marshal.Copy(c.Blob,data,0,data.Length); return Encoding.Unicode.GetString(data);
        }
        finally { CredFree(pointer); }
    }
    public void Write(string key,string value)
    {
        lock(Sync) WriteCore(key,value);
    }
    private void WriteCore(string key,string value)
    {
        var old=ReadRaw(key); var version=Guid.NewGuid().ToString("N"); const int chunk=1100;
        var count=Math.Max(1,(value.Length+chunk-1)/chunk);
        if(count>100) throw new ArgumentException("Credential is too large.");
        for(var i=0;i<count;i++) WriteRaw(key+"/"+version+"/"+i,value.Substring(i*chunk,Math.Min(chunk,value.Length-i*chunk)));
        WriteRaw(key,$"chunks:{version}:{count}");
        DeleteParts(key,old);
    }
    private void WriteRaw(string key,string value)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var data=Encoding.Unicode.GetBytes(value);
        if(data.Length>2560) throw new ArgumentException("Credential exceeds Windows Credential Manager capacity.");
        var ptr=Marshal.StringToCoTaskMemUni(value);
        try
        {
            Marshal.Copy(data,0,ptr,data.Length);
            var c=new Credential {Type=1,Target=Target(key),Size=(uint)data.Length,Blob=ptr,Persist=2,UserName=appId};
            if(!CredWrite(ref c,0)) throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally { Marshal.ZeroFreeCoTaskMemUnicode(ptr); Array.Clear(data); }
    }
    public void Delete(string key)
    { lock(Sync) {var head=ReadRaw(key); DeleteRaw(key); DeleteParts(key,head);} }
    private void DeleteParts(string key,string? head)
    {
        if(head==null || !head.StartsWith("chunks:",StringComparison.Ordinal)) return;
        var parts=head.Split(':'); if(!int.TryParse(parts[2],out var count) || count is <1 or >100) return;
        for(var i=0;i<count;i++) DeleteRaw(key+"/"+parts[1]+"/"+i);
    }
    private void DeleteRaw(string key)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if(!CredDelete(Target(key),1,0) && Marshal.GetLastWin32Error()!=1168) throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] private struct Credential
    {
        public uint Flags,Type; public string? Target,Comment; public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint Size; public IntPtr Blob; public uint Persist,AttributeCount; public IntPtr Attributes; public string? Alias,UserName;
    }
    [DllImport("advapi32.dll",EntryPoint="CredReadW",CharSet=CharSet.Unicode,SetLastError=true)] private static extern bool CredRead(string target,uint type,uint flags,out IntPtr credential);
    [DllImport("advapi32.dll",EntryPoint="CredWriteW",CharSet=CharSet.Unicode,SetLastError=true)] private static extern bool CredWrite(ref Credential credential,uint flags);
    [DllImport("advapi32.dll",EntryPoint="CredDeleteW",CharSet=CharSet.Unicode,SetLastError=true)] private static extern bool CredDelete(string target,uint type,uint flags);
    [DllImport("advapi32.dll")] private static extern void CredFree(IntPtr credential);
}
