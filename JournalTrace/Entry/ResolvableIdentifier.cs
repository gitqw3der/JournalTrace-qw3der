using JournalTrace.Native;
using Microsoft.Win32.SafeHandles;

namespace JournalTrace.Entry
{
    public class ResolvableIdentifier
    {
        public ulong ID { get; set; }

        public string ResolvedID
        {
            get => ResolvedPath ?? "FRN " + ID;
            set
            {
                ResolvedPath = value;
                IsHistorical = false;
            }
        }
        internal string ResolvedPath { get; private set; }
        internal bool IsHistorical { get; private set; }
        internal bool HasLivePath => ResolvedPath != null && !IsHistorical;

        public ResolvableIdentifier(ulong iD)
        {
            ID = iD;
        }

        internal void Resolve(SafeFileHandle volumeRoot)
        {
            ResolvedID = FileID.GetFilePath((long)ID, volumeRoot);
        }

        internal void SetHistoricalPath(string path)
        {
            ResolvedPath = path;
            IsHistorical = true;
        }
    }
}
