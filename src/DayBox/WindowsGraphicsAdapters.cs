using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace DayBox;

internal static class WindowsGraphicsAdapters
{
    private enum Property { Luid = 0, Name = 2, DedicatedMemory = 7, Hardware = 11, Integrated = 12 }
    private static readonly Guid Graphics = new("0c9ece4d-2f6e-4f01-8c96-e89e331b47b1");

    public static GraphicsAdapter[] Read()
    {
        if (DXCoreCreateAdapterFactory(typeof(IAdapterFactory).GUID, out var factory) < 0) return [];
        try
        {
            if (factory.CreateAdapterList(1, Graphics, typeof(IAdapterList).GUID, out var list) < 0) return [];
            try
            {
                var result = new List<GraphicsAdapter>();
                var count = list.GetAdapterCount();
                for (uint index = 0; index < count; index++)
                {
                    if (list.GetAdapter(index, typeof(IAdapter).GUID, out var adapter) < 0) continue;
                    try
                    {
                        if (ReadValue<byte>(adapter, Property.Hardware) != 1 ||
                            ReadValue<ulong>(adapter, Property.Luid) is not { } luid) continue;
                        bool? integrated = ReadValue<byte>(adapter, Property.Integrated) switch { 0 => false, 1 => true, _ => null };
                        var key = $"luid_0x{luid >> 32:x8}_0x{(uint)luid:x8}";
                        result.Add(new(key, ReadName(adapter) ?? "외장 GPU", ReadValue<ulong>(adapter, Property.DedicatedMemory), integrated));
                    }
                    finally { Marshal.ReleaseComObject(adapter); }
                }
                return result.ToArray();
            }
            finally { Marshal.ReleaseComObject(list); }
        }
        finally { Marshal.ReleaseComObject(factory); }
    }

    private static T? ReadValue<T>(IAdapter adapter, Property property) where T : struct
    {
        var size = Marshal.SizeOf<T>();
        var buffer = Marshal.AllocHGlobal(size);
        try { return adapter.GetProperty(property, (nuint)size, buffer) >= 0 ? Marshal.PtrToStructure<T>(buffer) : null; }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    private static string? ReadName(IAdapter adapter)
    {
        if (adapter.GetPropertySize(Property.Name, out var size) < 0 || size == 0 || size > int.MaxValue) return null;
        var buffer = Marshal.AllocHGlobal((int)size);
        try { return adapter.GetProperty(Property.Name, size, buffer) >= 0 ? Marshal.PtrToStringUTF8(buffer) : null; }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    [DllImport("dxcore.dll", ExactSpelling = true)]
    private static extern int DXCoreCreateAdapterFactory(in Guid id, [MarshalAs(UnmanagedType.Interface)] out IAdapterFactory factory);

    [ComImport, Guid("78ee5945-c36e-4b13-a669-005dd11c0f06"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAdapterFactory
    {
        [PreserveSig] int CreateAdapterList(uint count, in Guid attribute, in Guid id, [MarshalAs(UnmanagedType.Interface)] out IAdapterList list);
    }

    [ComImport, Guid("526c7776-40e9-459b-b711-f32ad76dfc28"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAdapterList
    {
        [PreserveSig] int GetAdapter(uint index, in Guid id, [MarshalAs(UnmanagedType.Interface)] out IAdapter adapter);
        [PreserveSig] uint GetAdapterCount();
    }

    [ComImport, Guid("f0db4c7f-fe5a-42a2-bd62-f2a6cf6fc83e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAdapter
    {
        [PreserveSig] [return: MarshalAs(UnmanagedType.I1)] bool IsValid();
        [PreserveSig] [return: MarshalAs(UnmanagedType.I1)] bool IsAttributeSupported(in Guid attribute);
        [PreserveSig] [return: MarshalAs(UnmanagedType.I1)] bool IsPropertySupported(Property property);
        [PreserveSig] int GetProperty(Property property, nuint size, IntPtr data);
        [PreserveSig] int GetPropertySize(Property property, out nuint size);
    }
}
