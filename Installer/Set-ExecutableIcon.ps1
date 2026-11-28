param(
    [Parameter(Mandatory = $true)][string]$ExePath,
    [Parameter(Mandatory = $true)][string]$IconPath
)

$source = @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class IconResourcePatcher
{
    [DllImport("kernel32.dll", EntryPoint = "BeginUpdateResourceW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr BeginUpdateResource(string fileName, bool deleteExistingResources);

    [DllImport("kernel32.dll", EntryPoint = "UpdateResourceW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool UpdateResource(IntPtr hUpdate, IntPtr type, IntPtr name, ushort language, byte[] data, uint size);

    [DllImport("kernel32.dll", EntryPoint = "UpdateResourceW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool UpdateResource(IntPtr hUpdate, IntPtr type, IntPtr name, ushort language, IntPtr data, uint size);

    [DllImport("kernel32.dll", EntryPoint = "EndUpdateResourceW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool EndUpdateResource(IntPtr hUpdate, bool discard);

    [DllImport("kernel32.dll", EntryPoint = "LoadLibraryExW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr LoadLibraryEx(string fileName, IntPtr file, uint flags);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool FreeLibrary(IntPtr hModule);

    [DllImport("kernel32.dll", EntryPoint = "EnumResourceNamesW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool EnumResourceNames(IntPtr hModule, IntPtr type, EnumResourceNamesProc callback, IntPtr param);

    [DllImport("kernel32.dll", EntryPoint = "EnumResourceLanguagesW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool EnumResourceLanguages(IntPtr hModule, IntPtr type, IntPtr name, EnumResourceLanguagesProc callback, IntPtr param);

    public delegate bool EnumResourceNamesProc(IntPtr hModule, IntPtr type, IntPtr name, IntPtr param);
    public delegate bool EnumResourceLanguagesProc(IntPtr hModule, IntPtr type, IntPtr name, ushort language, IntPtr param);

    private struct ResourceRef
    {
        public readonly IntPtr Type;
        public readonly IntPtr Name;
        public readonly ushort Language;

        public ResourceRef(IntPtr type, IntPtr name, ushort language)
        {
            Type = type;
            Name = name;
            Language = language;
        }
    }

    public static void Patch(string exePath, byte[] iconBytes)
    {
        if (iconBytes.Length < 6 || BitConverter.ToUInt16(iconBytes, 0) != 0 || BitConverter.ToUInt16(iconBytes, 2) != 1)
            throw new ArgumentException("Invalid icon file.");

        int count = BitConverter.ToUInt16(iconBytes, 4);
        List<byte[]> images = new List<byte[]>();
        List<byte[]> entries = new List<byte[]>();
        for (int i = 0; i < count; i++)
        {
            int offset = 6 + (i * 16);
            int size = BitConverter.ToInt32(iconBytes, offset + 8);
            int imageOffset = BitConverter.ToInt32(iconBytes, offset + 12);
            if (size < 0 || imageOffset < 0 || imageOffset + size > iconBytes.Length)
                throw new ArgumentException("Invalid icon image entry.");

            byte[] image = new byte[size];
            Buffer.BlockCopy(iconBytes, imageOffset, image, 0, size);
            images.Add(image);

            byte[] entry = new byte[14];
            Buffer.BlockCopy(iconBytes, offset, entry, 0, 12);
            BitConverter.GetBytes((ushort)(i + 1)).CopyTo(entry, 12);
            entries.Add(entry);
        }

        byte[] group = new byte[6 + (entries.Count * 14)];
        BitConverter.GetBytes((ushort)0).CopyTo(group, 0);
        BitConverter.GetBytes((ushort)1).CopyTo(group, 2);
        BitConverter.GetBytes((ushort)entries.Count).CopyTo(group, 4);
        for (int i = 0; i < entries.Count; i++)
            Buffer.BlockCopy(entries[i], 0, group, 6 + (i * 14), 14);

        IntPtr rtIcon = new IntPtr(3);
        IntPtr rtGroupIcon = new IntPtr(14);
        IntPtr module = LoadLibraryEx(exePath, IntPtr.Zero, 0x00000002);
        if (module == IntPtr.Zero)
            throw new InvalidOperationException("Could not load executable for resource enumeration: " + Marshal.GetLastWin32Error());

        List<ResourceRef> existingResources = new List<ResourceRef>();
        try
        {
            EnumResourceNames(module, rtIcon, (h, t, n, p) => { CollectLanguages(module, t, n, existingResources); return true; }, IntPtr.Zero);
            EnumResourceNames(module, rtGroupIcon, (h, t, n, p) => { CollectLanguages(module, t, n, existingResources); return true; }, IntPtr.Zero);
        }
        finally
        {
            FreeLibrary(module);
        }

        IntPtr update = BeginUpdateResource(exePath, false);
        if (update == IntPtr.Zero)
            throw new InvalidOperationException("Could not begin updating executable resources: " + Marshal.GetLastWin32Error());

        try
        {
            foreach (ResourceRef resource in existingResources)
            {
                if (!UpdateResource(update, resource.Type, resource.Name, resource.Language, IntPtr.Zero, 0))
                    throw new InvalidOperationException("Could not remove an existing icon resource: " + Marshal.GetLastWin32Error());
            }

            for (int i = 0; i < images.Count; i++)
            {
                if (!UpdateResource(update, rtIcon, new IntPtr(i + 1), 0, images[i], (uint)images[i].Length))
                    throw new InvalidOperationException("Could not add an icon resource: " + Marshal.GetLastWin32Error());
            }

            if (!UpdateResource(update, rtGroupIcon, new IntPtr(1), 0, group, (uint)group.Length))
                throw new InvalidOperationException("Could not add the icon group resource: " + Marshal.GetLastWin32Error());
        }
        finally
        {
            EndUpdateResource(update, false);
        }
    }

    private static void CollectLanguages(IntPtr module, IntPtr type, IntPtr name, List<ResourceRef> resources)
    {
        EnumResourceLanguages(module, type, name, (h, t, n, language, p) =>
        {
            resources.Add(new ResourceRef(t, n, language));
            return true;
        }, IntPtr.Zero);
    }
}
'@
Add-Type -TypeDefinition $source -ErrorAction Stop
[IconResourcePatcher]::Patch((Resolve-Path $ExePath).Path, [IO.File]::ReadAllBytes((Resolve-Path $IconPath).Path))
