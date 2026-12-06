using System;
using System.IO;
using TermIdentity.Core;

namespace TermIdentity.App;

public static class Log
{
    static readonly object Gate = new();

    public static void Write(string msg)
    {
        try
        {
            lock (Gate)
            {
                var f = new FileInfo(Paths.LogFile);
                if (f.Exists && f.Length > 1_000_000) f.Delete();
                File.AppendAllText(Paths.LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}{Environment.NewLine}");
            }
        }
        catch { /* logging must never crash the app */ }
    }
}
