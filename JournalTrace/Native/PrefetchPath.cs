using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace JournalTrace.Native
{
    internal static class PrefetchPath
    {
        private static readonly Regex VolumePrefix = new Regex(@"^\\Volume\{[0-9a-f]{16}-([0-9a-f]{8})\}\\",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string ToExplorerPath(string recordedPath)
        {
            string path = recordedPath;
            if (path.StartsWith(@"\??\", StringComparison.Ordinal) || path.StartsWith(@"\\?\", StringComparison.Ordinal))
                path = path.Substring(4);

            if (path.Length > 3 && path[1] == ':' && path[2] == '\\' &&
                char.ToUpperInvariant(path[0]) >= 'A' && char.ToUpperInvariant(path[0]) <= 'Z')
                return path;

            Match volume = VolumePrefix.Match(path);
            if (volume.Success)
            {
                uint serial = uint.Parse(volume.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                string root = null;
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if ((drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable) ||
                        !drive.IsReady || !GetVolumeInformationW(drive.Name, IntPtr.Zero, 0, out uint currentSerial,
                            IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0) || currentSerial != serial)
                        continue;
                    if (root != null)
                        return null;
                    root = drive.Name;
                }
                return root == null ? null : root + path.Substring(volume.Length);
            }

            if (path.StartsWith(@"\Device\HarddiskVolume", StringComparison.OrdinalIgnoreCase))
            {
                var device = new StringBuilder(4096);
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    device.Clear();
                    if (QueryDosDeviceW(drive.Name.TrimEnd('\\'), device, device.Capacity) == 0)
                        continue;
                    string prefix = device.ToString() + "\\";
                    if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        return drive.Name + path.Substring(prefix.Length);
                }
            }
            return null;
        }

        public static bool TrySelectInExplorer(string path)
        {
            if (!File.Exists(path))
                return false;

            int result = SHParseDisplayName(path, IntPtr.Zero, out IntPtr item, 0, IntPtr.Zero);
            try
            {
                if (result >= 0 && item != IntPtr.Zero &&
                    SHOpenFolderAndSelectItems(item, 0, IntPtr.Zero, 0) >= 0)
                    return true;
            }
            finally
            {
                Marshal.FreeCoTaskMem(item);
            }

            // Explorer can run under a different Windows token than JournalTrace.
            try
            {
                var explorer = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                    Arguments = "/select,\"" + path + "\"",
                    UseShellExecute = false
                };
                using (Process process = Process.Start(explorer))
                    return process != null;
            }
            catch (Win32Exception)
            {
                return false;
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetVolumeInformationW(string rootPath, IntPtr volumeName, uint volumeNameSize,
            out uint serial, IntPtr maxComponentLength, IntPtr flags, IntPtr fileSystemName, uint fileSystemNameSize);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern uint QueryDosDeviceW(string deviceName, StringBuilder targetPath, int max);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int SHParseDisplayName(string name, IntPtr bindContext, out IntPtr item,
            uint requestedAttributes, IntPtr attributes);

        [DllImport("shell32.dll", ExactSpelling = true)]
        private static extern int SHOpenFolderAndSelectItems(IntPtr item, uint count, IntPtr children, uint flags);
    }
}
