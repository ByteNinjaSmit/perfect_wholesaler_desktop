using System.Runtime.InteropServices;
using System.Text;

namespace POS.Client.Services.Devices;

/// <summary>SetupAPI enumeration of the present USB device nodes and their children. No admin rights needed.</summary>
public static class PnpDeviceEnumerator
{
    private const int PresentDevices = 0x02;      // DIGCF_PRESENT
    private const int AllClasses = 0x04;          // DIGCF_ALLCLASSES
    private const int MaxInstanceIdLength = 400;
    private const int PropertyBufferBytes = 1024;
    private static readonly IntPtr InvalidHandle = new(-1);

    private static readonly Guid DeviceFmt = new("a45c254e-df1c-4efd-8020-67d146a850e0");
    private static readonly DevPropKey Description = new() { FmtId = DeviceFmt, PropertyId = 2 };
    private static readonly DevPropKey Service = new() { FmtId = DeviceFmt, PropertyId = 6 };
    private static readonly DevPropKey ClassName = new() { FmtId = DeviceFmt, PropertyId = 9 };
    private static readonly DevPropKey FriendlyName = new() { FmtId = DeviceFmt, PropertyId = 14 };
    private static readonly DevPropKey Parent = new() { FmtId = new("4340a6c5-93fa-4706-972c-7b648008a5a7"), PropertyId = 8 };
    private static readonly DevPropKey BusReportedName = new() { FmtId = new("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), PropertyId = 4 };

    public static IReadOnlyList<PnpRecord> PresentUsbDevices()
    {
        var set = SetupDiGetClassDevsW(IntPtr.Zero, null, IntPtr.Zero, PresentDevices | AllClasses);
        if (set == InvalidHandle) throw new InvalidOperationException($"SetupDiGetClassDevs failed ({Marshal.GetLastWin32Error()}).");
        try
        {
            var records = new List<PnpRecord>();
            var data = new DevInfoData { Size = (uint)Marshal.SizeOf<DevInfoData>() };
            var id = new StringBuilder(MaxInstanceIdLength);
            var buffer = new byte[PropertyBufferBytes];
            for (uint index = 0; SetupDiEnumDeviceInfo(set, index, ref data); index++)
            {
                if (!SetupDiGetDeviceInstanceIdW(set, ref data, id, id.Capacity, out _)) continue;
                var instanceId = id.ToString();
                if (!PeripheralClassifier.IsUsbFamily(instanceId)) continue;
                records.Add(new PnpRecord(
                    instanceId,
                    Read(set, ref data, Parent, buffer),
                    Read(set, ref data, ClassName, buffer),
                    Read(set, ref data, Service, buffer),
                    Read(set, ref data, BusReportedName, buffer),
                    Read(set, ref data, FriendlyName, buffer),
                    Read(set, ref data, Description, buffer)));
            }
            return records;
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    private static string? Read(IntPtr set, ref DevInfoData data, DevPropKey key, byte[] buffer)
    {
        if (!SetupDiGetDevicePropertyW(set, ref data, ref key, out _, buffer, buffer.Length, out var size, 0)) return null;
        var text = Encoding.Unicode.GetString(buffer, 0, Math.Min(size, buffer.Length));
        var end = text.IndexOf('\0');
        if (end >= 0) text = text[..end];
        return text.Trim() is { Length: > 0 } value ? value : null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DevInfoData
    {
        public uint Size;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DevPropKey
    {
        public Guid FmtId;
        public uint PropertyId;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string? enumerator, IntPtr parent, int flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref DevInfoData data);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref DevInfoData data, StringBuilder id, int size, out int required);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref DevInfoData data, ref DevPropKey key,
        out uint type, byte[] buffer, int size, out int required, uint flags);

    [DllImport("setupapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
}
