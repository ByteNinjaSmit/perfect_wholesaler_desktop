using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using POS.Client.Models.Devices;

namespace POS.Client.Services.Devices;

public interface ISystemInfoReader
{
    OsInfo ReadOs();
    SystemDetails ReadSystem();
}

/// <summary>Windows edition, memory, system disk and screen size. A value that cannot be read is left null.</summary>
public sealed class SystemInfoReader : ISystemInfoReader
{
    private const string CurrentVersionKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
    private const string ProductNameValue = "ProductName";
    private const int FirstWindows11Build = 22000;
    private const long BytesPerMb = 1024 * 1024;
    private const long BytesPerGb = BytesPerMb * 1024;
    private const int ScreenWidthMetric = 0;
    private const int ScreenHeightMetric = 1;

    public OsInfo ReadOs()
    {
        var version = Environment.OSVersion.Version;
        return new OsInfo
        {
            Name = OsName(ReadProductName(), version.Build),
            Version = $"{version.Major}.{version.Minor}.{version.Build}",
            Arch = RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant(),
        };
    }

    /// <summary>The registry still says "Windows 10" on Windows 11.</summary>
    public static string OsName(string? productName, int build)
    {
        var name = string.IsNullOrWhiteSpace(productName) ? "Windows" : productName.Trim();
        return build >= FirstWindows11Build ? name.Replace("Windows 10", "Windows 11") : name;
    }

    public SystemDetails ReadSystem()
    {
        var details = new SystemDetails { Screen = ReadScreen() };

        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (GlobalMemoryStatusEx(ref memory))
            details = details with
            {
                RamTotalMb = (long)memory.TotalPhysical / BytesPerMb,
                RamFreeMb = (long)memory.AvailablePhysical / BytesPerMb,
            };

        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            details = details with
            {
                DiskTotalGb = drive.TotalSize / BytesPerGb,
                DiskFreeGb = drive.AvailableFreeSpace / BytesPerGb,
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }

        return details;
    }

    private static string? ReadProductName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(CurrentVersionKey);
            return key?.GetValue(ProductNameValue) as string;
        }
        catch { return null; }
    }

    private static string? ReadScreen()
    {
        int width = GetSystemMetrics(ScreenWidthMetric), height = GetSystemMetrics(ScreenHeightMetric);
        return width > 0 && height > 0 ? $"{width}x{height}" : null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
