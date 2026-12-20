using System;
using System.Runtime.InteropServices;

namespace OC2DIYChef
{
    internal static class ProcessMemory
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Counters
        {
            internal uint Size, PageFaults;
            internal UIntPtr PeakWorkingSet, WorkingSet, PeakPagedPool, PagedPool,
                PeakNonPagedPool, NonPagedPool, PagefileUsage, PeakPagefileUsage, PrivateUsage;
        }
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus
        {
            internal uint Length, Load;
            internal ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile,
                TotalVirtual, AvailableVirtual, ExtendedVirtual;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        internal static bool HasCacheSpace()
        {
            var status = new MemoryStatus();
            status.Length = (uint)Marshal.SizeOf(typeof(MemoryStatus));
            const ulong reserve = 512UL * 1024 * 1024;
            return GlobalMemoryStatusEx(ref status) && status.AvailableVirtual >= reserve &&
                status.AvailablePhysical >= reserve && status.AvailablePageFile >= reserve;
        }
        [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr process, ref Counters counters, uint size);
        internal static ulong Peak()
        {
            var counters = new Counters();
            counters.Size = (uint)Marshal.SizeOf(typeof(Counters));
            return GetProcessMemoryInfo(GetCurrentProcess(), ref counters, counters.Size) ? counters.PeakWorkingSet.ToUInt64() : 0;
        }
        internal static string Read()
        {
            var counters = new Counters();
            counters.Size = (uint)Marshal.SizeOf(typeof(Counters));
            return GetProcessMemoryInfo(GetCurrentProcess(), ref counters, counters.Size) ?
                " privateBytes=" + counters.PrivateUsage.ToUInt64() + " workingSet=" + counters.WorkingSet.ToUInt64() :
                " processMemory=unavailable";
        }
    }
}
