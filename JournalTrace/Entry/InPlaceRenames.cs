using JournalTrace.Native;
using System;
using System.Collections.Generic;
using System.Linq;

namespace JournalTrace.Entry
{
    internal static class InPlaceRenames
    {
        public static IEnumerable<(USNEntry Before, USNEntry After)> Find(IEnumerable<USNEntry> entries)
        {
            const uint oldName = Win32Api.USN_REASON_RENAME_OLD_NAME;
            const uint newName = Win32Api.USN_REASON_RENAME_NEW_NAME;
            const uint renameMask = oldName | newName;
            const uint close = Win32Api.USN_REASON_CLOSE;
            const uint deleted = Win32Api.USN_REASON_FILE_DELETE;
            var pending = new Dictionary<ulong, USNEntry>();

            foreach (USNEntry entry in entries.Where(item => !item.IsDirectory &&
                (item.ReasonFlags & (renameMask | close | deleted | Win32Api.USN_REASON_FILE_CREATE)) != 0)
                .OrderBy(item => item.USN))
            {
                uint rename = entry.ReasonFlags & renameMask;
                ulong file = entry.FileReference;

                // A closing record can finish a pending rename, but cannot start one.
                if (rename == 0 || rename == renameMask || string.IsNullOrEmpty(entry.Name) ||
                    (entry.ReasonFlags & deleted) != 0 || (rename == oldName && (entry.ReasonFlags & close) != 0))
                {
                    pending.Remove(file);
                    continue;
                }
                if (rename == oldName)
                {
                    pending[file] = entry;
                    continue;
                }
                if (!pending.TryGetValue(file, out USNEntry before))
                    continue;

                pending.Remove(file);
                if (before.ParentFileReference == entry.ParentFileReference &&
                    !string.Equals(before.Name, entry.Name, StringComparison.Ordinal))
                    yield return (before, entry);
            }
        }
    }
}
