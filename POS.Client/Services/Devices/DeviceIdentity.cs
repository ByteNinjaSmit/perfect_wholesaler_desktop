using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using POS.Client.Constants;

namespace POS.Client.Services.Devices;

/// <summary>Stable, anonymous id of this computer. Only the hash of the Windows machine GUID leaves the PC.</summary>
public sealed class DeviceIdentity
{
    private const string CryptographyKey = @"SOFTWARE\Microsoft\Cryptography";
    private const string MachineGuidValue = "MachineGuid";

    private readonly Lazy<string> _id;

    public DeviceIdentity() : this(ReadMachineGuid, Environment.MachineName) { }

    public DeviceIdentity(Func<string> readMachineGuid, string machineName)
    {
        MachineName = machineName;
        _id = new Lazy<string>(() => Compute(readMachineGuid(), machineName));
    }

    public string MachineName { get; }

    /// <summary>64 lower-case hex characters.</summary>
    public string DeviceId => _id.Value;

    public static string Compute(string machineGuid, string machineName) =>
        Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes($"{DeviceMonitorConstants.DeviceIdSalt}|{machineGuid}|{machineName}")))
            .ToLowerInvariant();

    private static string ReadMachineGuid()
    {
        try
        {
            using var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hive.OpenSubKey(CryptographyKey);
            return key?.GetValue(MachineGuidValue) as string ?? string.Empty;
        }
        catch { return string.Empty; } // the machine name alone still identifies the PC
    }
}
