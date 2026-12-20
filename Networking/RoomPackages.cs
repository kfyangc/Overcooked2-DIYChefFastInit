using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Steamworks;

namespace OC2DIYChef
{
    internal sealed class RoomPackages
    {
        const string V1Key = "oc2.diychef.packages";
        const string V2Key = "oc2.diychef.packages.v2";
        readonly SteamChannel channel;
        readonly Func<string, bool, bool> canShare;
        readonly OnlineCache cache = new OnlineCache(PackageStore.Root);
        readonly Dictionary<string, Job> jobs = new Dictionary<string, Job>();
        readonly Dictionary<ulong, Dictionary<string, PackageReference>> declarations =
            new Dictionary<ulong, Dictionary<string, PackageReference>>();
        readonly Dictionary<ulong, ulong> members = new Dictionary<ulong, ulong>();
        readonly Dictionary<string, double> attempts = new Dictionary<string, double>();
        readonly HashSet<string> failedSources = new HashSet<string>();
        string lastV1, lastV2;
        Job worker;
        volatile bool closed;

        sealed class Job
        {
            internal PackageReference Reference;
            internal AppearanceSource Local;
            internal byte[] Download, Ready;
            internal string Body, Error;
            internal bool Checked;
            internal volatile bool Done, Cancelled;
        }

        internal RoomPackages(ulong session, int kib, Func<string, bool, bool> canShare = null)
        {
            this.canShare = canShare;
            channel = new SteamChannel(session, kib);
            channel.Transfer.Completed = (hash, bytes) =>
            {
                Job job;
                if (jobs.TryGetValue(hash, out job) && job.Ready == null) job.Download = bytes;
            };
        }

        bool Shareable(string source, bool hat)
        {
            return canShare == null || canShare(source, hat);
        }

        static AppearanceSource Installed(string hash)
        {
            foreach (var chef in DIYChefCustomisation.Catalog.Installed.Values)
                if (chef.Resources.Source != null && chef.Resources.Source.Hash == hash) return chef.Resources.Source;
            foreach (var hat in DIYChefCustomisation.diyHats)
                if (hat.Resources.Source != null && hat.Resources.Source.Hash == hash) return hat.Resources.Source;
            return null;
        }

        void Publish(CSteamID lobby, AppearanceSnapshot local, bool v1, ref string last,
            Dictionary<string, PackageReference> required)
        {
            string value = PackageReference.Encode(local, (source, hat) =>
            {
                if (!Shareable(source, hat)) return null;
                var found = Installed(source);
                if (found == null) return null;
                if (v1 && required != null && found.PackageHash != null && found.ProtocolV1PackageHash == null)
                    AppearanceNotice.Report(found, AppearanceNotice.Reason.ProtocolV1);
                return v1 ? found.ProtocolV1PackageHash : found.PackageHash;
            });
            if (last != value)
            {
                SteamMatchmaking.SetLobbyMemberData(lobby, v1 ? V1Key : V2Key, value);
                last = value;
            }
            if (required != null) Include(required, PackageReference.Decode(0, local, value));
        }

        void Run(Job job)
        {
            try
            {
                Func<bool> cancel = () => closed || job.Cancelled;
                if (job.Local != null)
                {
                    using (PackageStore.Load(job.Local, cancel, validateOnly: true)) { }
                    if (job.Local.PackageHash == null) throw new IOException("Local cache unavailable");
                    return;
                }
                var item = job.Reference;
                if (job.Download == null && !Shareable(item.Source, item.Hat) && Installed(item.Source) != null)
                    return;
                var bytes = job.Download ?? PackageStore.Read(PackageStore.PathFor(item.Hash, false), item.Hash)
                    ?? cache.Read(item.Hash);
                if (bytes == null) return;
                using (AppearancePackage.Decode(bytes, item.Hash, item.Source, item.Hat ? "Hat" : null,
                    DIYChefAvatarData.AllowsPart, cancel, out job.Body, validateOnly: true)) { }
                if (cancel()) return;
                if (job.Download != null && !cache.Store(item.Hash, bytes))
                    throw new IOException("Online cache is full");
                job.Ready = bytes;
            }
            catch (Exception error) { job.Error = error.Message; }
            finally { job.Done = true; }
        }

        void Start(Job job)
        {
            worker = job;
            job.Done = false;
            new Thread(() => Run(job)) { IsBackground = true, Name = "DIYChef packages" }.Start();
        }

        void Finish()
        {
            if (worker == null || !worker.Done) return;
            var job = worker;
            worker = null;
            job.Checked = true;
            job.Download = null;
            if (job.Cancelled) return;
            if (job.Error != null)
            {
                if (job.Local != null) failedSources.Add(job.Local.Hash);
                DIYChefPlugin.Warn("Room package: " + job.Error);
                return;
            }
        }

        void Include(Dictionary<string, PackageReference> required, Dictionary<string, PackageReference> refs)
        {
            foreach (var reference in refs.Values)
                if (!required.ContainsKey(reference.Hash)) required.Add(reference.Hash, reference);
        }

        internal void Poll(CSteamID lobby, AppearanceSnapshot local, Dictionary<ulong, PeerAppearance> peers, double now)
        {
            members.Clear();
            declarations.Clear();
            var required = new Dictionary<string, PackageReference>();
            AppearanceSource prepare = null;
            if (local != null)
            {
                bool needsV1 = false;
                foreach (var peer in peers.Values)
                    if (peer.Current != null && peer.Current.Protocol == AppearanceSnapshot.ProtocolV1) needsV1 = true;
                Publish(lobby, local, false, ref lastV2, required);
                Publish(lobby, local, true, ref lastV1, needsV1 ? required : null);
                foreach (var slot in PackageReference.Sources(local))
                {
                    if (!Shareable(slot.Source, slot.Hat)) continue;
                    var found = Installed(slot.Source);
                    if (found != null && found.PackageHash == null && !failedSources.Contains(slot.Source))
                    { prepare = found; break; }
                }
            }
            foreach (var pair in peers)
            {
                var remote = pair.Value.Current;
                if (remote == null) continue;
                members.Add(pair.Key, remote.Session);
                var refs = PackageReference.Decode(pair.Key, remote,
                    SteamMatchmaking.GetLobbyMemberData(lobby, new CSteamID(pair.Key),
                        remote.Protocol == AppearanceSnapshot.ProtocolV1 ? V1Key : V2Key));
                declarations.Add(pair.Key, refs);
                Include(required, refs);
            }
            var pins = new List<string>(required.Keys);
            foreach (var resource in ResourceCache.All)
                if (resource.PackageHash != null && (resource.References > 0 || ChefLoading.Wants(resource)))
                    pins.Add(resource.PackageHash);
            cache.Pin(pins);
            var shareable = new List<string>();
            foreach (var pair in required)
                if (Shareable(pair.Value.Source, pair.Value.Hat)) shareable.Add(pair.Key);
            channel.Transfer.Room(members, required.Keys, shareable);
            foreach (string hash in new List<string>(jobs.Keys))
                if (!required.ContainsKey(hash))
                {
                    jobs[hash].Cancelled = true;
                    jobs.Remove(hash);
                    attempts.Remove(hash);
                }
            foreach (var pair in required)
                if (!jobs.ContainsKey(pair.Key)) jobs.Add(pair.Key, new Job { Reference = pair.Value });

            Finish();
            if (worker == null && prepare != null && prepare.PackageHash == null && !failedSources.Contains(prepare.Hash))
                Start(new Job { Local = prepare });
            long resident = 0;
            foreach (var entry in jobs.Values)
            {
                if (entry.Ready == null) continue;
                resident += entry.Ready.Length;
                // Room revokes providers when sharing stops. A completed job
                // survives that change and will never pass through Finish again.
                // Provide checks this poll's allowlist before registering bytes.
                if (entry.Checked && entry.Done && !entry.Cancelled && entry.Error == null)
                    channel.Transfer.Provide(entry.Reference.Hash, entry.Ready);
            }
            foreach (var pair in jobs)
            {
                var job = pair.Value;
                if (resident > 32L * 1024 * 1024 - AppearancePackage.MaxSize) break;
                if (worker == job || job.Error != null || job.Ready != null && job.Checked) continue;
                if (!job.Checked || job.Download != null)
                {
                    if (worker == null) Start(job);
                    continue;
                }
                var installed = Installed(job.Reference.Source);
                if (installed != null)
                {
                    if (!Shareable(job.Reference.Source, job.Reference.Hat)) continue;
                    if (worker == null && installed.PackageHash == null && !failedSources.Contains(installed.Hash))
                        Start(new Job { Local = installed });
                    if (installed.PackageHash == pair.Key || installed.ProtocolV1PackageHash == pair.Key)
                        job.Checked = false;
                    continue;
                }
                if (job.Reference.Owner == 0 || channel.Transfer.Pending != null) continue;
                double retry;
                if (attempts.TryGetValue(pair.Key, out retry) && now < retry) continue;
                attempts[pair.Key] = now + 45;
                channel.Transfer.Request(pair.Key, job.Reference.Owner, now);
            }
        }

        Job Verified(ulong owner, string source, bool hat)
        {
            Dictionary<string, PackageReference> map;
            PackageReference entry;
            Job job;
            if (!declarations.TryGetValue(owner, out map) || !map.TryGetValue(source, out entry) ||
                entry.Hat != hat || !jobs.TryGetValue(entry.Hash, out job) || job.Reference.Source != source ||
                job.Reference.Hat != hat || job.Ready == null || !job.Checked || !job.Done || job.Cancelled)
                return null;
            return job;
        }

        internal int Chef(ulong owner, string source)
        {
            var job = Verified(owner, source, false);
            return job == null ? ChefIdentity.Missing : RemoteModels.Chef(job.Reference, job.Body);
        }

        internal string Hat(ulong owner, string source)
        {
            var job = Verified(owner, source, true);
            return job == null ? PlayerHats.Inherit : RemoteModels.Hat(job.Reference);
        }

        internal void Pump(double now) { channel.Pump(now, members.Keys); }

        internal void Close()
        {
            closed = true;
            // Drop the channel state without closing or writing the game session.
            jobs.Clear();
        }
    }
}
