namespace DWM.Shared.Tooling.Uav;
public static class FlightLogFinalizer
{
    public static async Task WaitForStableAsync(string path, ISitlProcess owner, TimeSpan timeout, CancellationToken ct)
    {
        var end=DateTime.UtcNow+timeout; long size=-1;DateTime stamp=DateTime.MinValue;DateTime stable=DateTime.UtcNow;
        while(DateTime.UtcNow<end)
        {
            ct.ThrowIfCancellationRequested();if(!owner.IsRunning)throw new IOException("Simulator exited before log finalization.");
            var f=new FileInfo(path);f.Refresh();
            if(f.Exists && f.Length>0)
            {
                if(f.Length!=size || f.LastWriteTimeUtc!=stamp){size=f.Length;stamp=f.LastWriteTimeUtc;stable=DateTime.UtcNow;}
                else if(DateTime.UtcNow-stable>=TimeSpan.FromSeconds(2))return;
            }
            await Task.Delay(200,ct);
        }
        throw new TimeoutException("Flight log did not stabilize before simulator shutdown.");
    }
}
