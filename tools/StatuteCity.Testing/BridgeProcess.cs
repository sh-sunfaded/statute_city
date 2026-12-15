using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using StatuteCity.Core;

namespace StatuteCity.Testing
{
    /// <summary>
    /// Launches a bridge host (the headless .NET host, or a Unity player started with -batchmode) as a child process
    /// and waits until its bridge.json appears and /health answers. "{bridgeJson}" in the arguments is replaced with
    /// the path the child must write bridge.json to.
    /// </summary>
    public sealed class BridgeProcess : IDisposable
    {
        public Process Process { get; private set; }
        public BridgeClient Client { get; private set; }
        public string BridgeJsonPath { get; private set; }

        public static async Task<Result<BridgeProcess>> Launch(IReadOnlyList<string> command, string bridgeJsonPath, TimeSpan startupTimeout)
        {
            if (command == null || command.Count == 0) return Result<BridgeProcess>.Fail(ErrorCodes.InvalidInput, "no launch command");
            string full = Path.GetFullPath(bridgeJsonPath);
            try
            {
                if (File.Exists(full)) File.Delete(full); // never attach to a stale bridge
            }
            catch (Exception ex)
            {
                return Result<BridgeProcess>.Fail(ErrorCodes.Internal, "cannot remove stale " + full + ": " + ex.Message);
            }
            var psi = new ProcessStartInfo(command[0]) { UseShellExecute = false };
            for (int i = 1; i < command.Count; i++) psi.ArgumentList.Add(command[i].Replace("{bridgeJson}", full, StringComparison.Ordinal));
            var bp = new BridgeProcess { BridgeJsonPath = full };
            try
            {
                bp.Process = Process.Start(psi);
            }
            catch (Exception ex)
            {
                return Result<BridgeProcess>.Fail(ErrorCodes.Internal, "cannot start " + command[0] + ": " + ex.Message);
            }

            var sw = Stopwatch.StartNew();
            while (sw.Elapsed < startupTimeout)
            {
                if (bp.Process.HasExited)
                {
                    int code = bp.Process.ExitCode;
                    bp.Dispose();
                    return Result<BridgeProcess>.Fail(ErrorCodes.Internal, "bridge process exited with code " + code + " before it was ready");
                }
                if (bp.Client == null && File.Exists(full))
                {
                    var c = BridgeClient.FromBridgeJson(full);
                    if (c.IsOk) bp.Client = c.Value;
                }
                if (bp.Client != null)
                {
                    try
                    {
                        var h = await bp.Client.Health().ConfigureAwait(false);
                        if (h.Ok) return Result<BridgeProcess>.Ok(bp);
                    }
                    catch (Exception)
                    {
                        // not accepting yet
                    }
                }
                await Task.Delay(100).ConfigureAwait(false);
            }
            bp.Dispose();
            return Result<BridgeProcess>.Fail(ErrorCodes.Internal, "bridge did not become ready within " + startupTimeout.TotalSeconds + " s");
        }

        public void Dispose()
        {
            if (Client != null) Client.Dispose();
            if (Process != null)
            {
                try
                {
                    if (!Process.HasExited)
                    {
                        Process.Kill(true);
                        Process.WaitForExit(10000);
                    }
                }
                catch (Exception)
                {
                }
                Process.Dispose();
            }
            try
            {
                if (BridgeJsonPath != null && File.Exists(BridgeJsonPath)) File.Delete(BridgeJsonPath);
            }
            catch (Exception)
            {
            }
        }
    }
}
