#if NET6_0_OR_GREATER
#nullable disable
#endif
using System;
using System.IO;
using System.Text;
using System.Threading;

namespace BigWalk.Shared
{
    public static class AtomicFile
    {
        public static string ReadText(string path, int maximumBytes)
        {
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (stream.Length > maximumBytes) throw new InvalidDataException("文件超过允许大小。");
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8)) return reader.ReadToEnd();
            }
        }
        public static void WriteText(string path, string text)
        { WriteBytes(path, new UTF8Encoding(false).GetBytes(text)); }
        public static void WriteBytes(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
                        break;
                    }
                    catch (IOException ex)
                    {
                        int code = ex.HResult & 0xffff;
                        // File scanners can briefly hold a just-written manifest.
                        // Retry the atomic operation; never delete the destination.
                        if (attempt >= 5 || (code != 32 && code != 33 && code != 1175)) throw;
                        Thread.Sleep(15 << attempt);
                    }
                }
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
