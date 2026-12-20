using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace TarkovLocator
{
    public sealed class ShotCleanupStamp
    {
        public string FullPath { get; private set; }
        public DateTime LastWriteUtc { get; private set; }
        internal readonly ShotCleanupSession Owner;
        internal readonly ShotCleanupSession.FileState State;
        internal ShotCleanupStamp(ShotCleanupSession owner, string path, ShotCleanupSession.FileState state)
        { Owner = owner; FullPath = path; State = state; LastWriteUtc = DateTime.FromFileTimeUtc(state.LastWrite); }
    }

    // Create a session only while the caller's opt-in setting is enabled. Event nomination,
    // a completed initial read, and a successful automatic fix are three separate gates.
    public sealed class ShotCleanupSession
    {
        private readonly object gate = new object();
        private readonly string folder;
        private readonly FileState directoryState;
        private readonly DateTime startedUtc;
        private readonly HashSet<string> baseline;
        private readonly Dictionary<string, FileState> observed = new Dictionary<string, FileState>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> consumed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool initialRead;
        private volatile bool stopped;
        private const uint ReadAttributes = 0x80, DeleteAccess = 0x10000;
        private const uint ShareRead = 1, ShareWrite = 2, ShareDelete = 4;
        private const uint OpenExisting = 3, OpenReparsePoint = 0x00200000, BackupSemantics = 0x02000000;
        private const uint DirectoryAttribute = 0x10, ReparseAttribute = 0x400, OfflineAttribute = 0x1000;
        private const uint TemporaryAttribute = 0x100;
        private const int EAbort = unchecked((int)0x80004004);
        private const int ENotImpl = unchecked((int)0x80004001);
        private const uint TsfRecycleIfPossible = 0x80;
        private const uint FoSilent = 0x4, FoNoConfirmation = 0x10, FoAllowUndo = 0x40, FoNoErrorUi = 0x400;
        private const uint FoWantNukeWarning = 0x4000, FoxRecycleOnDelete = 0x80000, FoxEarlyFailure = 0x100000;
        private const uint SigDnFileSystemPath = 0x80058000;
        private const int FileRenameInfo = 3;
        private const int MaxNameLength = 247;
        private const int MaxCandidates = 4096;
        private static readonly Guid FileOperationClsid = new Guid("3AD05575-8857-4850-9277-11B85BDB8E09");
        private static readonly Regex NativeName = new Regex(@"^\d{4}-\d{2}-\d{2}\[\d{2}-\d{2}(?:-\d{2})?\]_", RegexOptions.CultureInvariant);

        private ShotCleanupSession(string root, FileState state, DateTime began, HashSet<string> names)
        { folder = root; directoryState = state; startedUtc = began; baseline = names; }

        public static bool TryStart(string directory, out ShotCleanupSession session, out string reason)
        {
            session = null; reason = null;
            try
            {
                DateTime began = DateTime.UtcNow;
                string path = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (path.Length < 4 || path[1] != ':' || path[2] != '\\' || path.Length > MaxNameLength)
                { reason = "只支持固定本地磁盘上的普通截图目录。"; return false; }
                DriveInfo drive = new DriveInfo(Path.GetPathRoot(path));
                if (drive.DriveType != DriveType.Fixed || !String.Equals(drive.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase) || IsSubstituted(drive.Name))
                { reason = "当前目录不在受支持的本地 NTFS 磁盘上；截图会保留。"; return false; }
                // Reject all ancestor junctions too, and require the OS-resolved path to match.
                for (DirectoryInfo part = new DirectoryInfo(path); part != null; part = part.Parent)
                    if ((part.Attributes & FileAttributes.ReparsePoint) != 0)
                    { reason = "截图目录或其上级是链接或重新分析点；截图会保留。"; return false; }
                using (SafeFileHandle handle = Open(path, true, ReadAttributes, ShareRead | ShareWrite | ShareDelete))
                {
                    FileState state = State(handle);
                    if (!IsOrdinaryDirectory(state) || !SameFinalName(handle, path))
                    { reason = "文件系统解析出的截图目录不一致；截图会保留。"; return false; }
                    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    // Remember every existing basename, including an unfinished or malformed image.
                    foreach (string existing in Directory.EnumerateFileSystemEntries(path)) names.Add(Path.GetFileName(existing));
                    session = new ShotCleanupSession(path, state, began, names);
                }
                return true;
            }
            catch (Exception ex) { reason = "未启用截图回收：" + ex.Message; return false; }
        }

        public void MarkInitialRead() { lock (gate) { if (!stopped) initialRead = true; } }
        public void Stop() { stopped = true; }

        // Call only for a Created event, or a Renamed event whose prior name was not itself
        // a valid screenshot. Never call from Changed, the initial scan, or manual entry.
        public bool Observe(string path)
        {
            if (stopped) return false;
            try
            {
                string full = NormalizeCandidate(path);
                if (full == null) return false;
                string name = Path.GetFileName(full);
                lock (gate)
                    if (stopped || baseline.Contains(name) || consumed.Contains(name) || observed.Count >= MaxCandidates) return false;
                using (SafeFileHandle handle = Open(full, false, ReadAttributes, ShareRead | ShareWrite | ShareDelete))
                {
                    FileState state = State(handle);
                    if (!EligibleState(state) || !SameFinalName(handle, full)) return false;
                    lock (gate)
                    {
                        if (stopped || baseline.Contains(name) || consumed.Contains(name)) return false;
                        FileState prior;
                        // Never let a second event assign an existing nomination to a different file.
                        if (observed.TryGetValue(name, out prior)) return SameFile(prior, state);
                        observed.Add(name, state);
                        return true;
                    }
                }
            }
            catch { return false; }
        }

        public bool TryCapture(string path, DateTime expectedLastWriteUtc, out ShotCleanupStamp stamp)
        {
            stamp = null;
            if (stopped || expectedLastWriteUtc.Kind != DateTimeKind.Utc) return false;
            try
            {
                string full = NormalizeCandidate(path);
                if (full == null) return false;
                string name = Path.GetFileName(full);
                FileState seen;
                lock (gate)
                    if (stopped || !initialRead || baseline.Contains(name) || consumed.Contains(name) || !observed.TryGetValue(name, out seen)) return false;
                // No write sharing. An image still being written can be located by its name,
                // but is not a recycle candidate until it is stable and has nonzero contents.
                using (SafeFileHandle handle = Open(full, false, ReadAttributes, ShareRead | ShareDelete))
                {
                    FileState actual = State(handle);
                    if (!EligibleState(actual) || actual.Length <= 0 || !SameFile(seen, actual) || !SameFinalName(handle, full) ||
                        actual.LastWrite != expectedLastWriteUtc.ToFileTimeUtc()) return false;
                    stamp = new ShotCleanupStamp(this, full, actual);
                    return !stopped;
                }
            }
            catch { return false; }
        }

        internal bool StillEligible(ShotCleanupStamp stamp)
        {
            if (stopped || stamp == null || stamp.Owner != this) return false;
            try
            {
                using (SafeFileHandle handle = Open(stamp.FullPath, false, ReadAttributes, ShareRead | ShareDelete))
                    return SameSnapshot(stamp.State, State(handle)) && SameFinalName(handle, stamp.FullPath);
            }
            catch { return false; }
        }

        public bool TryRecycle(ShotCleanupStamp stamp, out string reason)
        {
            reason = null;
            if (stamp == null || stamp.Owner != this || stopped) return false;
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            { reason = "回收操作须在 Windows STA 线程执行；原截图已保留。"; return false; }
            string full = stamp.FullPath;
            string name = Path.GetFileName(full);
            lock (gate)
            {
                FileState seen;
                if (stopped || !initialRead || baseline.Contains(name) || consumed.Contains(name) || !observed.TryGetValue(name, out seen) || !SameFile(seen, stamp.State)) return false;
                observed.Remove(name); consumed.Add(name);
            }
            string staged = null, stagingDirectory = null;
            bool stagingCreated = false, moved = false, recycled = false;
            try
            {
                // Deny directory renaming while paths are checked and while the shell runs.
                using (SafeFileHandle rootLock = Open(folder, true, ReadAttributes, ShareRead | ShareWrite))
                {
                    if (!SameFile(directoryState, State(rootLock)) || !SameFinalName(rootLock, folder) || stopped)
                    { reason = "监视目录已更改；原截图已保留。"; return false; }

                    stagingDirectory = Path.Combine(folder, ".tarkov-recycle-" + Guid.NewGuid().ToString("N"));
                    staged = Path.Combine(stagingDirectory, name);
                    if (staged.Length > MaxNameLength)
                    { reason = "截图路径过长，已跳过回收。"; return false; }
                    if (!CreateDirectory(stagingDirectory, IntPtr.Zero)) throw LastWin32Error();
                    stagingCreated = true;
                    using (SafeFileHandle stagingLock = Open(stagingDirectory, true, ReadAttributes, ShareRead | ShareWrite))
                    {
                        if (!IsOrdinaryDirectory(State(stagingLock)) || !SameFinalName(stagingLock, stagingDirectory))
                            throw new IOException("暂存目录发生变更。");

                        // No delete/write sharing: another process cannot replace the checked file
                        // between handle inspection and its atomic move to a unique staging name.
                        using (SafeFileHandle exact = Open(full, false, ReadAttributes | DeleteAccess, ShareRead))
                        {
                            FileState actual = State(exact);
                            if (!EligibleState(actual) || !SameSnapshot(stamp.State, actual) || !SameFinalName(exact, full) || stopped)
                            { reason = "截图在读取后有变动；未执行回收。"; return false; }
                            MoveExact(exact, staged);
                            moved = true;
                        }

                        try
                        {
                            if (!stopped) recycled = RecycleThroughShell(staged, stamp.State, out reason);
                            else reason = "截图回收已停止。";
                        }
                        finally
                        {
                            if (moved && !recycled && File.Exists(staged))
                            {
                                try
                                {
                                    using (SafeFileHandle exact = Open(staged, false, ReadAttributes | DeleteAccess, ShareRead))
                                    {
                                        if (!SameSnapshot(stamp.State, State(exact)) || !SameFinalName(exact, staged)) throw new IOException("暂存文件身份已变化。");
                                        MoveExact(exact, full); // Never overwrite a newly created screenshot.
                                        moved = false;
                                    }
                                }
                                catch (Exception ex) { reason = (reason ?? "回收未完成。") + " 原截图未覆盖同名文件，暂存位置：" + staged + "（" + ex.Message + "）"; }
                            }
                        }
                    }
                }
                if (!recycled && String.IsNullOrEmpty(reason)) reason = "Windows 未确认回收完成。";
                return recycled;
            }
            catch (Exception ex)
            {
                reason = "回收截图未完成：" + ex.Message;
                if (moved && staged != null && File.Exists(staged)) reason += "；暂存位置：" + staged;
                return false;
            }
            finally
            {
                // Remove only the empty directory created for this transaction, never its contents.
                // On successful recycling, Windows Restore can recreate this parent if needed.
                if (stagingCreated && (!moved || recycled))
                    try { if (Directory.Exists(stagingDirectory) && (File.GetAttributes(stagingDirectory) & FileAttributes.ReparsePoint) == 0) Directory.Delete(stagingDirectory, false); } catch { }
            }
        }

        private string NormalizeCandidate(string value)
        {
            if (String.IsNullOrEmpty(value) || !Path.IsPathRooted(value)) return null;
            string full = Path.GetFullPath(value);
            if (full.Length > MaxNameLength || !String.Equals(Path.GetDirectoryName(full), folder, StringComparison.OrdinalIgnoreCase)) return null;
            string name = Path.GetFileName(full);
            if (String.IsNullOrEmpty(name) || name.IndexOf(':') >= 0 || !NativeName.IsMatch(name) || !ShotParser.IsImage(name)) return null;
            PositionFix fix;
            return ShotParser.TryParse(name, out fix) ? full : null;
        }

        private bool EligibleState(FileState state)
        {
            long start = startedUtc.ToFileTimeUtc();
            return (state.Attributes & (DirectoryAttribute | ReparseAttribute | OfflineAttribute | TemporaryAttribute)) == 0 &&
                state.Links == 1 && state.Volume == directoryState.Volume && state.Index != 0 && state.Creation >= start && state.LastWrite >= start;
        }

        private bool RecycleThroughShell(string path, FileState expected, out string reason)
        {
            reason = null;
            IShellItem item = null; IFileOperation operation = null;
            var sink = new RecycleProgress(this, path, expected);
            try
            {
                var shellId = typeof(IShellItem).GUID;
                Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(path, IntPtr.Zero, ref shellId, out item));
                operation = (IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(FileOperationClsid, true));
                // WANTNUKEWARNING is a further guard; PreDeleteItem rejects shell plans lacking
                // recycle capability, even when operation flags prefer recycling.
                Marshal.ThrowExceptionForHR(operation.SetOperationFlags(FoSilent | FoNoConfirmation | FoAllowUndo | FoNoErrorUi | FoWantNukeWarning | FoxRecycleOnDelete | FoxEarlyFailure));
                Marshal.ThrowExceptionForHR(operation.DeleteItem(item, sink));
                int hr = operation.PerformOperations();
                bool aborted;
                int status = operation.GetAnyOperationsAborted(out aborted);
                if (hr >= 0 && status >= 0 && !aborted && sink.Recycled) return true;
                reason = sink.Reason ?? "Windows 未确认文件已进入回收站 (0x" + (hr < 0 ? hr : status).ToString("X8") + ")。";
                return false;
            }
            catch (Exception ex) { reason = sink.Reason ?? "回收站操作失败：" + ex.Message; return false; }
            finally
            {
                if (operation != null) Marshal.ReleaseComObject(operation);
                if (item != null) Marshal.ReleaseComObject(item);
                GC.KeepAlive(sink);
            }
        }

        [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
        private sealed class RecycleProgress : IFileOperationProgressSink
        {
            private readonly ShotCleanupSession session;
            private readonly string path;
            private readonly FileState expected;
            public string Reason;
            public bool Recycled;

            internal RecycleProgress(ShotCleanupSession owner, string name, FileState stamp)
            { session = owner; path = name; expected = stamp; }
            public int StartOperations() { return session.stopped ? EAbort : 0; }
            public int FinishOperations(int result) { return 0; }
            public int PreDeleteItem(uint flags, IShellItem item)
            {
                try
                {
                    if (session.stopped) { Reason = "截图回收已停止。"; return EAbort; }
                    if ((flags & TsfRecycleIfPossible) == 0) { Reason = "Windows 无法将此文件移入回收站。"; return EAbort; }
                    if (!String.Equals(ShellPath(item), path, StringComparison.OrdinalIgnoreCase)) { Reason = "Windows 返回了非预期的目标路径。"; return EAbort; }
                    using (SafeFileHandle exact = Open(path, false, ReadAttributes, ShareRead | ShareDelete))
                    {
                        if (!SameSnapshot(expected, State(exact)) || !SameFinalName(exact, path))
                        { Reason = "文件在进入回收站前发生变化。"; return EAbort; }
                    }
                    return session.stopped ? EAbort : 0;
                }
                catch (Exception ex) { Reason = "无法复核待回收文件：" + ex.Message; return EAbort; }
            }
            public int PostDeleteItem(uint flags, IShellItem item, int result, IShellItem newItem)
            {
                // When Windows recycles an item, this callback supplies the resulting shell item.
                Recycled = result >= 0 && (flags & TsfRecycleIfPossible) != 0 && newItem != null;
                return 0;
            }
            public int PreRenameItem(uint f, IShellItem i, string n) { return ENotImpl; }
            public int PostRenameItem(uint f, IShellItem i, string n, int r, IShellItem a) { return ENotImpl; }
            public int PreMoveItem(uint f, IShellItem i, IShellItem d, string n) { return ENotImpl; }
            public int PostMoveItem(uint f, IShellItem i, IShellItem d, string n, int r, IShellItem a) { return ENotImpl; }
            public int PreCopyItem(uint f, IShellItem i, IShellItem d, string n) { return ENotImpl; }
            public int PostCopyItem(uint f, IShellItem i, IShellItem d, string n, int r, IShellItem a) { return ENotImpl; }
            public int PreNewItem(uint f, IShellItem d, string n) { return ENotImpl; }
            public int PostNewItem(uint f, IShellItem d, string n, string t, uint a, int r, IShellItem i) { return ENotImpl; }
            public int UpdateProgress(uint total, uint soFar) { return 0; }
            public int ResetTimer() { return 0; }
            public int PauseTimer() { return 0; }
            public int ResumeTimer() { return 0; }
        }

        private static string ShellPath(IShellItem item)
        {
            if (item == null) return null;
            IntPtr address;
            if (item.GetDisplayName(SigDnFileSystemPath, out address) < 0 || address == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(address); }
            finally { Marshal.FreeCoTaskMem(address); }
        }

        private static bool IsSubstituted(string root)
        {
            var device = new StringBuilder(1024);
            if (QueryDosDevice(root.TrimEnd('\\'), device, device.Capacity) == 0) return true;
            return !device.ToString().StartsWith("\\Device\\HarddiskVolume", StringComparison.OrdinalIgnoreCase);
        }

        private static SafeFileHandle Open(string path, bool isDirectory, uint access, uint share)
        {
            SafeFileHandle handle = CreateFile(path, access, share, IntPtr.Zero, OpenExisting, OpenReparsePoint | (isDirectory ? BackupSemantics : 0), IntPtr.Zero);
            if (handle.IsInvalid) { Win32Exception error = LastWin32Error(); handle.Dispose(); throw error; }
            return handle;
        }

        internal struct FileState
        {
            internal uint Volume, Attributes, Links;
            internal ulong Index;
            internal long Creation, LastWrite, Length;
        }

        private static FileState State(SafeFileHandle handle)
        {
            ByHandleFileInformation info;
            if (!GetFileInformationByHandle(handle, out info)) throw LastWin32Error();
            return new FileState
            {
                Volume = info.Volume, Attributes = info.Attributes, Links = info.Links,
                Index = Join(info.IndexHi, info.IndexLo), Creation = (long)Join(info.CreatedHi, info.CreatedLo),
                LastWrite = (long)Join(info.WrittenHi, info.WrittenLo), Length = (long)Join(info.SizeHi, info.SizeLo)
            };
        }

        private static ulong Join(uint hi, uint lo) { return ((ulong)hi << 32) | lo; }
        private static bool SameFile(FileState a, FileState b) { return a.Volume == b.Volume && a.Index == b.Index && a.Creation == b.Creation; }
        private static bool SameSnapshot(FileState a, FileState b) { return SameFile(a, b) && a.LastWrite == b.LastWrite && a.Length == b.Length && a.Attributes == b.Attributes && b.Links == 1; }
        private static bool IsOrdinaryDirectory(FileState info) { return (info.Attributes & (DirectoryAttribute | ReparseAttribute)) == DirectoryAttribute; }
        private static bool SameFinalName(SafeFileHandle handle, string expected)
        {
            var sb = new StringBuilder(32768);
            uint length = GetFinalPathNameByHandle(handle, sb, (uint)sb.Capacity, 0);
            return length > 0 && length < sb.Capacity && String.Equals(sb.ToString(), "\\\\?\\" + expected, StringComparison.OrdinalIgnoreCase);
        }

        private static void MoveExact(SafeFileHandle file, string destination)
        {
            // FILE_RENAME_INFO is naturally aligned: the HANDLE follows the one-byte union
            // at 8 on x64 / 4 on x86, followed by ULONG FileNameLength and WCHAR FileName[].
            // Destination's directory stays open without delete sharing throughout this move.
            byte[] name = Encoding.Unicode.GetBytes(destination);
            int rootOffset = IntPtr.Size, sizeOffset = rootOffset + IntPtr.Size, nameOffset = sizeOffset + 4;
            int total = nameOffset + name.Length + 2;
            IntPtr memory = Marshal.AllocHGlobal(total);
            try
            {
                Marshal.Copy(new byte[total], 0, memory, total);
                Marshal.WriteInt32(memory, sizeOffset, name.Length);
                Marshal.Copy(name, 0, IntPtr.Add(memory, nameOffset), name.Length);
                if (!SetFileInformationByHandle(file, FileRenameInfo, memory, (uint)total)) throw LastWin32Error();
            }
            finally { Marshal.FreeHGlobal(memory); }
        }

        private static Win32Exception LastWin32Error() { return new Win32Exception(Marshal.GetLastWin32Error()); }

        [StructLayout(LayoutKind.Sequential)]
        private struct ByHandleFileInformation
        {
            public uint Attributes, CreatedLo, CreatedHi, AccessedLo, AccessedHi, WrittenLo, WrittenHi,
                Volume, SizeHi, SizeLo, Links, IndexHi, IndexLo;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetFileInformationByHandle(SafeFileHandle file, out ByHandleFileInformation info);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder name, uint count, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint QueryDosDevice(string device, StringBuilder name, int count);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateDirectory(string name, IntPtr security);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetFileInformationByHandle(SafeFileHandle file, int infoClass, IntPtr data, uint length);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr bindingContext, ref Guid requestedInterface, [MarshalAs(UnmanagedType.Interface)] out IShellItem result);

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IShellItem
        {
            [PreserveSig] int BindToHandler(IntPtr bindingContext, ref Guid handler, ref Guid iid, out IntPtr result);
            [PreserveSig] int GetParent(out IShellItem parent);
            [PreserveSig] int GetDisplayName(uint format, out IntPtr name);
            [PreserveSig] int GetAttributes(uint mask, out uint attributes);
            [PreserveSig] int Compare(IShellItem item, uint hint, out int order);
        }

        [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOperation
        {
            [PreserveSig] int Advise(IFileOperationProgressSink sink, out uint cookie);
            [PreserveSig] int Unadvise(uint cookie);
            [PreserveSig] int SetOperationFlags(uint flags);
            [PreserveSig] int SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string text);
            [PreserveSig] int SetProgressDialog(IntPtr dialog);
            [PreserveSig] int SetProperties(IntPtr properties);
            [PreserveSig] int SetOwnerWindow(IntPtr hwnd);
            [PreserveSig] int ApplyPropertiesToItem(IShellItem item);
            [PreserveSig] int ApplyPropertiesToItems(IntPtr items);
            [PreserveSig] int RenameItem(IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string name, IFileOperationProgressSink sink);
            [PreserveSig] int RenameItems(IntPtr items, [MarshalAs(UnmanagedType.LPWStr)] string name);
            [PreserveSig] int MoveItem(IShellItem item, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string name, IFileOperationProgressSink sink);
            [PreserveSig] int MoveItems(IntPtr items, IShellItem folder);
            [PreserveSig] int CopyItem(IShellItem item, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string name, IFileOperationProgressSink sink);
            [PreserveSig] int CopyItems(IntPtr items, IShellItem folder);
            [PreserveSig] int DeleteItem(IShellItem item, IFileOperationProgressSink sink);
            [PreserveSig] int DeleteItems(IntPtr items);
            [PreserveSig] int NewItem(IShellItem folder, uint attributes, [MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.LPWStr)] string template, IFileOperationProgressSink sink);
            [PreserveSig] int PerformOperations();
            [PreserveSig] int GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
        }

        [ComVisible(true), Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IFileOperationProgressSink
        {
            [PreserveSig] int StartOperations();
            [PreserveSig] int FinishOperations(int result);
            [PreserveSig] int PreRenameItem(uint flags, IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string name);
            [PreserveSig] int PostRenameItem(uint flags, IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string name, int result, IShellItem created);
            [PreserveSig] int PreMoveItem(uint flags, IShellItem item, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string name);
            [PreserveSig] int PostMoveItem(uint flags, IShellItem item, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string name, int result, IShellItem created);
            [PreserveSig] int PreCopyItem(uint flags, IShellItem item, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string name);
            [PreserveSig] int PostCopyItem(uint flags, IShellItem item, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string name, int result, IShellItem created);
            [PreserveSig] int PreDeleteItem(uint flags, IShellItem item);
            [PreserveSig] int PostDeleteItem(uint flags, IShellItem item, int result, IShellItem created);
            [PreserveSig] int PreNewItem(uint flags, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string name);
            [PreserveSig] int PostNewItem(uint flags, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.LPWStr)] string template, uint attributes, int result, IShellItem created);
            [PreserveSig] int UpdateProgress(uint total, uint soFar);
            [PreserveSig] int ResetTimer();
            [PreserveSig] int PauseTimer();
            [PreserveSig] int ResumeTimer();
        }
    }
}
