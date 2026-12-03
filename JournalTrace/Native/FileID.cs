using Microsoft.Win32.SafeHandles;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace JournalTrace.Native
{
    public static class FileID
    {
        private const FileAttributes _FILE_FLAG_BACKUP_SEMANTICS = (FileAttributes)0x02000000;
        private const uint FileReadAttributes = 0x80;
        private const int FileNameOpened = 0x8;
        private const FileShare ShareAll = FileShare.Read | FileShare.Write | FileShare.Delete;

        internal static SafeFileHandle OpenVolumeRoot(string volumeRoot)
        {
            return string.IsNullOrEmpty(volumeRoot) ? null : _CreateSafeFileHandle(volumeRoot);
        }

        internal static string GetFilePath(long fileSystemId, SafeFileHandle volumeHint)
        {
            if (volumeHint == null || volumeHint.IsInvalid)
                return null;

            var descriptor = new FILE_ID_DESCRIPTOR
            {
                Type = FILE_ID_TYPE.FileIdType,
                FileId = fileSystemId,
                dwSize = Marshal.SizeOf(typeof(FILE_ID_DESCRIPTOR))
            };

            using (var file = _OpenFileById(volumeHint, ref descriptor, FileReadAttributes, ShareAll,
                IntPtr.Zero, _FILE_FLAG_BACKUP_SEMANTICS))
            {
                if (!file.IsInvalid)
                    return GetFinalPath(file, 0) ?? GetFinalPath(file, FileNameOpened);
            }
            using (var file = _OpenFileById(volumeHint, ref descriptor, 0, ShareAll,
                IntPtr.Zero, _FILE_FLAG_BACKUP_SEMANTICS))
            {
                return file.IsInvalid ? null : GetFinalPath(file, 0) ?? GetFinalPath(file, FileNameOpened);
            }
        }

        private static string GetFinalPath(SafeFileHandle handle, int flags)
        {
            var path = new StringBuilder(260);
            int length = _GetFinalPathNameByHandleW(handle, path, path.Capacity, flags);
            if (length >= path.Capacity)
            {
                path = new StringBuilder(length);
                length = _GetFinalPathNameByHandleW(handle, path, path.Capacity, flags);
            }
            if (length == 0 || length >= path.Capacity)
                return null;

            string fullPath = path.ToString();
            if (fullPath.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
                return @"\\" + fullPath.Substring(8);
            if (fullPath.StartsWith(@"\\?\", StringComparison.Ordinal) && fullPath.Length > 6 &&
                fullPath[5] == ':' && fullPath[6] == '\\')
                return fullPath.Substring(4);
            return fullPath;
        }

        public static long GetFileSystemId(string path)
        {
            var fileInfo = _Get_File_Information(path);
            return ((long)fileInfo.FileIndexHigh << 32) + (long)fileInfo.FileIndexLow;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateFileW")]
        private static extern SafeFileHandle _CreateFileW(
            [In, MarshalAs(UnmanagedType.LPWStr)] string lpFileName,
            uint dwDesiredAccess,
            [In, MarshalAs(UnmanagedType.U4)] FileShare dwShareMode,
            [In] IntPtr lpSecurityAttributes,
            [In, MarshalAs(UnmanagedType.U4)] FileMode dwCreationDisposition,
            [In, MarshalAs(UnmanagedType.U4)] FileAttributes dwFlagsAndAttributes,
            [In] IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "OpenFileById")]
        private static extern SafeFileHandle _OpenFileById(
            [In] SafeFileHandle hVolumeHint,
            [In, Out] ref FILE_ID_DESCRIPTOR lpFileId,
            uint dwDesiredAccess,
            [In, MarshalAs(UnmanagedType.U4)] FileShare dwShareMode,
            [In] IntPtr lpSecurityAttributes,
            [In, MarshalAs(UnmanagedType.U4)] FileAttributes dwFlagsAndAttributes
        );

        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "GetFileInformationByHandle")]
        private static extern bool _GetFileInformationByHandle(
            SafeFileHandle hFile,
            out BY_HANDLE_FILE_INFORMATION lpFileInformation);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "GetFinalPathNameByHandleW")]
        private static extern int _GetFinalPathNameByHandleW(
            SafeFileHandle hFile,
            StringBuilder lpszFilePath,
            int cchFilePath,
            int dwFlags);

        /// <exception cref="System.IO.FileNotFoundException"><paramref name="path" /> was not found.</exception>
        /// <exception cref="System.IO.DirectoryNotFoundException"><paramref name="path" /> was not found.</exception>
        private static BY_HANDLE_FILE_INFORMATION _Get_File_Information(string path)
        {
            using (var handle = _CreateSafeFileHandle(path))
            {
                if (handle == null || handle.IsInvalid)
                {
                    Marshal.ThrowExceptionForHR(Marshal.GetHRForLastWin32Error());
                }

                if (_GetFileInformationByHandle(handle, out var hInfo) == false)
                {
                    Marshal.ThrowExceptionForHR(Marshal.GetHRForLastWin32Error());
                }

                return hInfo;
            }
        }

        private static SafeFileHandle _CreateSafeFileHandle(string path) =>
            _CreateFileW(
                path,
                0,
                ShareAll,
                IntPtr.Zero,
                FileMode.Open,
                _FILE_FLAG_BACKUP_SEMANTICS,
                IntPtr.Zero);

    }

    [StructLayout(LayoutKind.Explicit)]
    public struct FILE_ID_DESCRIPTOR
    {
        [FieldOffset(0)]
        public int dwSize;

        [FieldOffset(4)]
        public FILE_ID_TYPE Type;

        [FieldOffset(8)]
        public long FileId;

        [FieldOffset(8)]
        public Guid ObjectId;

        [FieldOffset(8)]
        public Guid ExtendedFileId; //Use for ReFS; need to use v3 structures or later instead of v2 as done in this sample
    }

    internal struct BY_HANDLE_FILE_INFORMATION
    {
        public uint FileAttributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }

    public enum FILE_ID_TYPE
    {
        FileIdType = 0,
        ObjectIdType = 1,
        ExtendedFileIdType = 2,
        MaximumFileIdType
    };
}
