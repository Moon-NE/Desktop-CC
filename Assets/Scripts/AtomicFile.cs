using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace MintUnityFull
{
    // Serialize beside the destination. A failed write never truncates the previous file.
    internal static class AtomicFile
    {
        internal static void Json(string path, object value, string backup = null, bool durable = false)
        {
            Write(path, stream =>
            {
                using var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, true);
                JsonSerializer.CreateDefault().Serialize(writer, value);
            }, backup, durable);
        }

        internal static void Write(string path, Action<Stream> serialize, string backup = null, bool durable = false)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try
            {
                using (stream)
                {
                    serialize(stream);
                    if (durable) stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, backup);
                else File.Move(temp, path);
            }
            catch { Cleanup(temp); throw; }
        }

        static void Cleanup(string path)
        {
            try { File.Delete(path); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            { Program.Log("Temporary file cleanup failed: " + e.GetType().Name); }
        }
    }
}
