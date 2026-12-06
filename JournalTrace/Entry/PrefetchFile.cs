using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace JournalTrace.Entry
{
    internal static class PrefetchFile
    {
        private const int HeaderSize = 84;
        private const int ImageNameLength = 30;
        private const int MaximumFileSize = 32 * 1024 * 1024;
        private const ushort XpressHuffman = 4;
        private static readonly Regex FileNameSuffix =
            new Regex(@"-[0-9a-f]{8}(?:-[0-9a-f]{8})?\.pf$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool IsCandidateName(string name)
        {
            if (!name.EndsWith(".pf", StringComparison.OrdinalIgnoreCase))
                return false;

            return !HasExeExtension(ImageNameFromArtifact(name));
        }

        internal static string ImageNameFromArtifact(string name)
        {
            Match suffix = FileNameSuffix.Match(name);
            return name.Substring(0, suffix.Success ? suffix.Index : name.Length - 3);
        }

        public static bool HasExeExtension(string imageName)
        {
            return imageName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
        }

        public static string ReadImageName(string path, out DateTime? lastRun, out string[] imagePaths)
        {
            byte[] data;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new BinaryReader(stream))
            {
                if (stream.Length < 8 || stream.Length > MaximumFileSize)
                    throw new InvalidDataException("Некорректный размер файла Prefetch.");
                data = reader.ReadBytes((int)stream.Length);
            }

            if (data.Length >= 8 && data[0] == 'M' && data[1] == 'A' && data[2] == 'M')
                data = Decompress(data);

            if (data.Length < HeaderSize || BitConverter.ToUInt32(data, 4) != 0x41434353u ||
                BitConverter.ToUInt32(data, 12) != (uint)data.Length)
                throw new InvalidDataException("Некорректный заголовок SCCA.");

            string name = Encoding.Unicode.GetString(data, 16, ImageNameLength * 2);
            int end = name.IndexOf('\0');
            if (end >= 0)
                name = name.Substring(0, end);
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidDataException("В заголовке отсутствует имя программы.");

            lastRun = ReadLastRun(data);
            imagePaths = Array.Empty<string>();
            if (HasExeExtension(name))
                return name;

            string[] paths = ReadFileNames(data);
            if (name.Length >= ImageNameLength - 1)
            {
                // The header can truncate the name. The filename strings retain full paths.
                string[] prefixMatches = paths.Where(item =>
                    GetFileName(item).StartsWith(name, StringComparison.OrdinalIgnoreCase)).ToArray();
                string exe = prefixMatches.Select(GetFileName).FirstOrDefault(HasExeExtension);
                if (exe != null)
                    return exe;

                imagePaths = prefixMatches;
            }

            string[] exactMatches = paths.Where(item =>
                string.Equals(GetFileName(item), name, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (exactMatches.Length > 0)
                imagePaths = exactMatches;
            return name;
        }

        private static string GetFileName(string path) => path.Substring(path.LastIndexOf('\\') + 1);

        private static DateTime? ReadLastRun(byte[] data)
        {
            int offset;
            switch (BitConverter.ToUInt32(data, 0))
            {
                case 17:
                    offset = HeaderSize + 36;
                    break;
                case 23:
                case 26:
                case 30:
                case 31:
                    offset = HeaderSize + 44;
                    break;
                default:
                    return null;
            }

            if (data.Length < offset + sizeof(long))
                return null;

            long fileTime = BitConverter.ToInt64(data, offset);
            if (fileTime <= 0 || fileTime > DateTime.MaxValue.ToFileTimeUtc())
                return null;

            return DateTime.FromFileTimeUtc(fileTime).ToLocalTime();
        }

        private static string[] ReadFileNames(byte[] data)
        {
            if (data.Length < 108)
                return Array.Empty<string>();
            uint offset = BitConverter.ToUInt32(data, 100);
            uint size = BitConverter.ToUInt32(data, 104);
            if (offset < 108 || offset > data.Length || size > data.Length - offset || (size & 1) != 0)
                return Array.Empty<string>();

            string paths = Encoding.Unicode.GetString(data, (int)offset, (int)size);
            return paths.Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static byte[] Decompress(byte[] data)
        {
            int offset = (data[3] & 0x80) != 0 ? 12 : 8;
            uint outputSize = BitConverter.ToUInt32(data, 4);
            if ((data[3] & 0x7f) != XpressHuffman || data.Length <= offset ||
                outputSize < HeaderSize || outputSize > MaximumFileSize)
                throw new InvalidDataException("Некорректный заголовок MAM.");

            int status = RtlGetCompressionWorkSpaceSize(XpressHuffman, out _, out uint workspaceSize);
            if (status != 0)
                throw new InvalidDataException("Не удалось подготовить распаковку Prefetch.");

            byte[] compressed = new byte[data.Length - offset];
            Buffer.BlockCopy(data, offset, compressed, 0, compressed.Length);
            byte[] result = new byte[outputSize];
            IntPtr workspace = Marshal.AllocHGlobal((int)workspaceSize);
            try
            {
                status = RtlDecompressBufferEx(XpressHuffman, result, outputSize, compressed,
                    (uint)compressed.Length, out uint length, workspace);
                if (status != 0 || length != outputSize)
                    throw new InvalidDataException("Не удалось распаковать файл Prefetch.");
                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(workspace);
            }
        }

        [DllImport("ntdll.dll", ExactSpelling = true)]
        private static extern int RtlGetCompressionWorkSpaceSize(ushort format,
            out uint compressionWorkspaceSize, out uint fragmentWorkspaceSize);

        [DllImport("ntdll.dll", ExactSpelling = true)]
        private static extern int RtlDecompressBufferEx(ushort format, [Out] byte[] uncompressed,
            uint uncompressedSize, byte[] compressed, uint compressedSize, out uint finalSize, IntPtr workspace);
    }
}
