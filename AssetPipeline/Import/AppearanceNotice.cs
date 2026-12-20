using System.Collections.Generic;
using System.IO;

namespace OC2DIYChef
{
    // Only local packages can enqueue notices. Remote payloads cannot trigger UI.
    internal sealed class AppearanceNotice
    {
        internal enum Reason { Decoded, Transfer, ProtocolV1 }
        internal readonly string Name;
        internal readonly Reason Cause;
        static readonly Queue<AppearanceNotice> pending = new Queue<AppearanceNotice>();
        static readonly HashSet<string> reported = new HashSet<string>();

        AppearanceNotice(AppearanceSource source, Reason cause)
        {
            Name = Path.GetFileName(source.DirectoryPath);
            Cause = cause;
        }

        internal static void Report(AppearanceSource source, Reason cause)
        {
            lock (pending)
            {
                if (reported.Add(cause + "/" + (source.Hash ?? source.DirectoryPath)))
                    pending.Enqueue(new AppearanceNotice(source, cause));
            }
        }

        internal static AppearanceNotice Take()
        {
            lock (pending) return pending.Count == 0 ? null : pending.Dequeue();
        }
    }
}
