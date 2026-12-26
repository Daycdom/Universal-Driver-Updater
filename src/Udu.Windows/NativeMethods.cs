using System.Runtime.InteropServices;

namespace Udu.Windows;

/// <summary>Windows' Configuration Manager functions for listing devices.</summary>
internal static partial class NativeMethods
{
    public const int Success = 0x00;
    public const int BufferTooSmall = 0x1A;
    public const uint PresentDevicesOnly = 0x100;
    public const uint HasProblem = 0x400;

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_List_SizeW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int GetDeviceIdListSize(out uint length, string? filter, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_ListW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int GetDeviceIdList(string? filter, [Out] char[] buffer, uint length, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Locate_DevNodeW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int LocateDevice(out uint device, string instanceId, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_Status")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int GetStatus(out uint status, out uint problem, uint device, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_PropertyW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int GetProperty(
        uint device, in PropertyKey key, out uint type, [Out] byte[]? buffer, ref uint size, uint flags);
}

/// <summary>Names one device property. The values come from the Windows header devpkey.h.</summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly struct PropertyKey(string category, uint id)
{
    private const string Basic = "a45c254e-df1c-4efd-8020-67d146a850e0";
    private const string Driver = "a8b865dd-2e3d-4094-ad97-e593a70c75d6";

    public static readonly PropertyKey Description = new(Basic, 2);
    public static readonly PropertyKey HardwareIds = new(Basic, 3);
    public static readonly PropertyKey CompatibleIds = new(Basic, 4);
    public static readonly PropertyKey ClassName = new(Basic, 9);
    public static readonly PropertyKey DriverKey = new(Basic, 11);
    public static readonly PropertyKey FriendlyName = new(Basic, 14);
    public static readonly PropertyKey Location = new(Basic, 15);
    public static readonly PropertyKey DriverDate = new(Driver, 2);
    public static readonly PropertyKey DriverVersion = new(Driver, 3);
    public static readonly PropertyKey DriverProvider = new(Driver, 9);
    public static readonly PropertyKey Parent = new("4340a6c5-93fa-4706-972c-7b648008a5a7", 8);
    public static readonly PropertyKey ProductName = new("540b947e-8b40-45bc-a8a2-6a0b894cbda2", 4);
    public static readonly PropertyKey ProductId = new("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c", 2);

    private readonly Guid _category = new(category);
    private readonly uint _id = id;
}
