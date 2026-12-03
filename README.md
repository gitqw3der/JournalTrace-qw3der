# JournalTrace
A Windows application for inspecting the NTFS USN journal and Windows Prefetch. This edition is based on [ponei/JournalTrace](https://github.com/ponei/JournalTrace) and includes the qw3der modifications.

Build JournalTrace.sln in Visual Studio with the .NET desktop development workload and the .NET Framework 4.8 Developer Pack. See the [Russian user guide](README.ru.md) for features and usage.

## License
This project is subject to the [GNU General Public License v3.0](LICENSE). 

## Licensed content
### OpenByFiledId
[OpenByFileId](https://github.com/nolanblew/openbyfileid) is a wrapper of the OpenByFileId Win32 API in C#. We use this to resolve file identifiers that otherwise wouldn't be readable.

### StCroixSkippers
[StCroixSkippers](https://www.dreamincode.net/forums/blog/1017-stcroixskippers) wrote the wrapper of the UsnJournal Win32 API to C#. Without this wrapper the project wouldn't even see the light of day. 
