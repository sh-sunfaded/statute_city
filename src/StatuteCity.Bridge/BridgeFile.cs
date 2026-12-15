using System;
using System.IO;
using System.Text;
using StatuteCity.Core;

namespace StatuteCity.Bridge
{
    /// <summary>bridge.json: tells clients where the bridge listens and which token to send.</summary>
    public static class BridgeFile
    {
        public static JsonValue Build(int port, string token)
        {
            return new JsonObjectBuilder()
                .Add("host", "127.0.0.1")
                .Add("port", port)
                .Add("token", token)
                .Add("pid", CurrentPid())
                .Add("protocolVersion", BridgeOptions.ProtocolVersion)
                .Build();
        }

        /// <summary>Writes atomically (temp file + move) so a polling client never reads half a file.</summary>
        public static string Write(string path, int port, string token)
        {
            try
            {
                string full = Path.GetFullPath(path);
                string dir = Path.GetDirectoryName(full);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = full + ".tmp";
                File.WriteAllText(tmp, CanonicalJson.Write(Build(port, token)) + "\n", new UTF8Encoding(false));
                if (File.Exists(full)) File.Delete(full);
                File.Move(tmp, full);
                return null;
            }
            catch (Exception ex)
            {
                return "cannot write " + path + ": " + ex.Message;
            }
        }

        public static void Delete(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
            }
            catch (Exception)
            {
            }
        }

        private static int CurrentPid()
        {
            try
            {
                return System.Diagnostics.Process.GetCurrentProcess().Id;
            }
            catch (Exception)
            {
                return -1; // not available on some IL2CPP platforms
            }
        }
    }
}
