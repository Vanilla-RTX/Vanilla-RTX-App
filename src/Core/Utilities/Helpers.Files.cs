using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using Vanilla_RTX_App.Core.Minecraft;
using Vanilla_RTX_App.Modules.Packs;

namespace Vanilla_RTX_App.Core.Utilities;

public static partial class Helpers
{
    private static string? _localStateFolder;
    private static bool _localStateResolved;

    /// <summary>
    /// The app's writable folder, and the root of every cache it keeps.
    ///
    /// <para>In the packaged app this is always <c>ApplicationData.Current.LocalFolder</c>.
    /// Reading it needs package identity, which a plain console host (a test harness driving
    /// this assembly) does not have - there it falls back to a folder under the user's temp
    /// directory, so the storage layers stay exercisable outside the app rather than silently
    /// turning themselves off. Resolved once; null only if even the fallback fails.</para>
    /// </summary>
    public static string? LocalStateFolder
    {
        get
        {
            if (_localStateResolved) return _localStateFolder;
            _localStateResolved = true;

            try
            {
                _localStateFolder = Windows.Storage.ApplicationData.Current.LocalFolder.Path;
            }
            catch
            {
                try
                {
                    var fallback = Path.Combine(Path.GetTempPath(), "VanillaRTXApp_LocalState");
                    Directory.CreateDirectory(fallback);
                    _localStateFolder = fallback;
                    Trace.WriteLine($"[Helpers] No packaged app data - using '{fallback}' for local state.");
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"[Helpers] No writable local state at all: {ex.Message}");
                    _localStateFolder = null;
                }
            }

            return _localStateFolder;
        }
    }

    /// <summary>
    /// 0 or 1 - whether an elevated replace is currently in flight, process-wide.
    /// See <see cref="ReplaceFilesWithElevation"/> for why this exists.
    /// </summary>
    private static int _elevatedReplaceInFlight;

    /// <summary>
    /// True while an elevated replace is running anywhere in the app. Callers don't need to
    /// consult this - <see cref="ReplaceFilesWithElevation"/> enforces it on its own - but a
    /// UI that wants to reflect the state can read it.
    /// </summary>
    public static bool IsElevatedReplaceInFlight => Volatile.Read(ref _elevatedReplaceInFlight) != 0;

    /// <summary>
    /// Copies a set of files using a single elevated batch script (one UAC prompt for all files).
    /// Returns true only if the script exits 0 <b>and</b> every destination then holds exactly
    /// its source's bytes - the files are the evidence, an exit code only says how the last
    /// command went.
    ///
    /// <para><b>What the script does is <see cref="BuildReplaceScript"/>'s contract</b>: every
    /// source is copied beside its destination first, and only once all of them are there are
    /// they renamed over the originals. A copy that fails therefore changes nothing.</para>
    ///
    /// <para><b>One at a time, process-wide.</b> Each call writes its own .bat to the temp
    /// folder and launches an elevated cmd for it, so N overlapping calls means N scripts and
    /// N UAC prompts queued up behind each other - what an impatient double-click on an install
    /// button would produce. A call that arrives while another is
    /// still running is therefore <b>refused outright</b> (returns false) rather than queued:
    /// queuing is the symptom, not the fix, and a prompt the user has already stopped expecting
    /// is worse than no prompt at all.</para>
    ///
    /// <para>This is the backstop, not the user-facing story. Every window that starts one of
    /// these also refuses re-entry itself, so a second click is a clean no-op there and never
    /// reaches this check. The check exists so that the invariant survives a caller that
    /// forgets - including any added later.</para>
    ///
    /// <para>The flag is held for the whole operation, UAC prompt included, and released in a
    /// finally - so a declined prompt, a failed copy or a thrown exception all clear it.</para>
    /// </summary>
    /// <param name="filesToReplace">List of (sourcePath, destPath) pairs to copy.</param>
    /// <param name="logPrefix">Tag used in Trace output, e.g. "[ShaderMods]", "[DLSS]", "[LUTManager]".</param>
    /// <param name="tempFilePrefix">Prefix for the temp batch file name, to keep temp files identifiable per-feature.</param>
    public static async Task<bool> ReplaceFilesWithElevation(List<(string sourcePath, string destPath)> filesToReplace,
        string logPrefix = "[Helpers]", string tempFilePrefix = "file_replace")
    {
        if (filesToReplace == null || filesToReplace.Count == 0)
        {
            Trace.WriteLine($"{logPrefix} ReplaceFilesWithElevation called with no files - nothing to do");
            return false;
        }

        var exitCode = await RunElevatedBatchAsync(BuildReplaceScript(filesToReplace), logPrefix, tempFilePrefix);
        if (exitCode is null) return false;

        var notLanded = await Task.Run(() => filesToReplace
            .Where(pair => !FilesHaveSameContent(pair.sourcePath, pair.destPath))
            .ToList());
        foreach (var (sourcePath, destPath) in notLanded)
            Trace.WriteLine($"{logPrefix} ✗ {destPath} doesn't hold {Path.GetFileName(sourcePath)} after the copy");

        return exitCode == 0 && notLanded.Count == 0;
    }

    /// <summary>Suffix of the copy staged beside each destination before it replaces the original.</summary>
    private const string StagedCopySuffix = ".rtxapp-new";

    /// <summary>
    /// The batch <see cref="ReplaceFilesWithElevation"/> runs, in two phases.
    ///
    /// <para><b>Stage, then swap.</b> Each source is copied to <c>destination.rtxapp-new</c>; the
    /// first copy that fails deletes every staged file and exits 1, so nothing in the destination
    /// changed. Only then is each staged file moved over its destination - a rename within one
    /// folder, which leaves the original alone if it fails (a file the game holds open, say) and
    /// sets the exit code. Never copy straight over a destination: <c>copy</c> deletes it when it
    /// fails partway, which leaves the game without the files it was being given.</para>
    ///
    /// <para><b><c>/D</c> is what makes the copy work at all on some installs.</b> The app's data
    /// folder is EFS-encrypted when the app lives on a drive other than the system's, and
    /// <c>copy</c> keeps a source's encryption unless told otherwise - it fails, deleting the
    /// destination, where the destination can't be encrypted, which is the game's folder. With
    /// <c>/D</c> such a file is written decrypted. Measured here on an encrypted file whose
    /// destination <i>could</i> be encrypted: <c>/D</c> keeps the encryption, so it changes
    /// nothing on an ordinary install.</para>
    ///
    /// <para><b><c>chcp 65001</c> is the first command</b> because cmd decodes each line of a batch
    /// with the console's code page as it reads it, and the file is written as UTF-8: without it
    /// a path holding any non-ASCII character - a user name with an accent - is mangled and its
    /// copy fails. The lines before it are ASCII, so they read the same either way. <c>%</c> is
    /// doubled because a batch expands <c>%name%</c> even inside quotes.</para>
    /// </summary>
    internal static List<string> BuildReplaceScript(IReadOnlyList<(string sourcePath, string destPath)> files)
    {
        static string Quote(string path) => "\"" + path.Replace("%", "%%") + "\"";

        var lines = new List<string> { "@echo off", "chcp 65001 >nul" };
        foreach (var (sourcePath, destPath) in files)
            lines.Add($"copy /Y /D {Quote(sourcePath)} {Quote(destPath + StagedCopySuffix)} >nul 2>&1 || goto failed");

        lines.Add("set \"rc=0\"");
        foreach (var (_, destPath) in files)
        {
            var staged = Quote(destPath + StagedCopySuffix);
            lines.Add($"move /Y {staged} {Quote(destPath)} >nul 2>&1 || (set \"rc=1\" & del /F /Q {staged} >nul 2>&1)");
        }
        lines.Add("exit %rc%");

        lines.Add(":failed");
        foreach (var (_, destPath) in files)
            lines.Add($"del /F /Q {Quote(destPath + StagedCopySuffix)} >nul 2>&1");
        lines.Add("exit 1");

        return lines;
    }

    /// <summary>
    /// Copies a file the app produced in its own data or temp folder out to a folder something
    /// else reads, as a new file written from its bytes. Use it rather than <see cref="File.Copy(string, string, bool)"/>
    /// for anything leaving those folders: they are EFS-encrypted when the app is installed on a
    /// drive other than the system's, and a copy keeps the source's encryption - failing where the
    /// destination can't be encrypted, or leaving the file readable only by this app where it can.
    /// A file written fresh takes its folder's own encryption setting, which is none.
    /// </summary>
    public static void CopyAsNewFile(string sourcePath, string destPath)
    {
        using var source = File.OpenRead(sourcePath);
        using var destination = File.Create(destPath);
        source.CopyTo(destination);
    }

    /// <summary>Whether two files hold the same bytes. False when either can't be read.</summary>
    private static bool FilesHaveSameContent(string a, string b)
    {
        try
        {
            var infoA = new FileInfo(a);
            var infoB = new FileInfo(b);
            if (!infoA.Exists || !infoB.Exists || infoA.Length != infoB.Length) return false;

            using var streamA = infoA.OpenRead();
            using var streamB = infoB.OpenRead();
            var bufferA = new byte[1 << 16];
            var bufferB = new byte[1 << 16];
            int read;
            while ((read = streamA.ReadAtLeast(bufferA, bufferA.Length, throwOnEndOfStream: false)) > 0)
            {
                if (streamB.ReadAtLeast(bufferB, read, throwOnEndOfStream: false) != read ||
                    !bufferA.AsSpan(0, read).SequenceEqual(bufferB.AsSpan(0, read)))
                    return false;
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Force-ends the given processes from one elevated batch script (one UAC prompt), for a
    /// process the app's own token isn't allowed to terminate. The caller has already decided
    /// which processes qualify; this only ends them.
    ///
    /// <para>Each line names the PID <b>and</b> the image name it was matched as, so a PID the
    /// system reused for something else in the seconds before the prompt was answered is not
    /// what dies. Returns whether the script ran and exited 0; the caller should check the
    /// processes themselves, since <c>taskkill</c> also fails on one that exited meanwhile.</para>
    ///
    /// <para>Shares <see cref="ReplaceFilesWithElevation"/>'s one-at-a-time rule and flag: the
    /// invariant is one UAC prompt at a time, whatever it is for.</para>
    /// </summary>
    public static async Task<bool> KillProcessesWithElevation(IReadOnlyCollection<(int Pid, string ImageName)> processes,
        string logPrefix = "[Helpers]")
    {
        if (processes == null || processes.Count == 0)
            return false;

        var scriptLines = new List<string> { "@echo off", "set rc=0" };
        foreach (var (pid, imageName) in processes)
            scriptLines.Add($"taskkill /F /PID {pid} /FI \"IMAGENAME eq {imageName}\" >nul 2>&1 || set rc=1");
        scriptLines.Add("exit %rc%");

        return await RunElevatedBatchAsync(scriptLines, logPrefix, "process_kill") == 0;
    }

    /// <summary>
    /// Writes <paramref name="scriptLines"/> to a temp .bat and runs it in an elevated, hidden
    /// cmd, holding the process-wide one-elevated-action flag for the whole run, UAC prompt
    /// included. Returns the script's exit code, or null when it never ran - a refused overlap,
    /// a declined prompt or any other failure, none of which throw.
    /// </summary>
    private static async Task<int?> RunElevatedBatchAsync(List<string> scriptLines, string logPrefix, string tempFilePrefix)
    {
        if (Interlocked.CompareExchange(ref _elevatedReplaceInFlight, 1, 0) != 0)
        {
            Trace.WriteLine($"{logPrefix} An elevated action is already running - refusing this one rather than queueing a second UAC prompt");
            return null;
        }

        try
        {
            return await Task.Run<int?>(() =>
            {
                var batchScript = string.Join("\r\n", scriptLines);
                var tempBatchPath = Path.Combine(
                    Path.GetTempPath(),
                    $"{tempFilePrefix}_{Guid.NewGuid():N}.bat");

                File.WriteAllText(tempBatchPath, batchScript);

                Trace.WriteLine($"{logPrefix} Batch script: {tempBatchPath}");
                Trace.WriteLine($"{logPrefix} Contents:\n{batchScript}");

                try
                {
                    var startInfo = new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = $"/c \"{tempBatchPath}\"",
                        Verb = "runas",
                        UseShellExecute = true,
                        CreateNoWindow = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    };

                    var process = Process.Start(startInfo);
                    if (process != null)
                    {
                        process.WaitForExit();
                        Trace.WriteLine($"{logPrefix} Exit code: {process.ExitCode}");
                        return process.ExitCode;
                    }

                    Trace.WriteLine($"{logPrefix} Process.Start returned null");
                    return null;
                }
                finally
                {
                    try
                    {
                        Thread.Sleep(300);
                        if (File.Exists(tempBatchPath))
                            File.Delete(tempBatchPath);
                    }
                    catch { }
                }
            });
        }
        catch (Exception ex)
        {
            // Includes the user declining the UAC prompt, which Process.Start surfaces as a
            // Win32Exception rather than a null process.
            Trace.WriteLine($"{logPrefix} Elevated action failed: {ex.Message}");
            return null;
        }
        finally
        {
            Volatile.Write(ref _elevatedReplaceInFlight, 0);
        }
    }


    /// <summary>
    /// The physical location of a folder: <paramref name="path"/> with every symlink and
    /// junction along it followed to the end - at the folder itself or at any folder above it -
    /// along with a <c>subst</c>-mapped drive. Returns the path unchanged when there is nothing to
    /// resolve or resolution fails, so it is safe to call on any path.
    ///
    /// <para><b>Why it matters, and why it is only called at the roots.</b> Most file APIs
    /// follow links transparently, so a linked path works until something *compares* paths -
    /// prefix checks, relative paths, a cache keyed by path, a rename that has to stay in the same
    /// parent - and a linked and a physical spelling of one folder disagree. Every path in the app
    /// is built from four roots (each edition's install and user data folder), so the two
    /// locators resolve those once, as they are cached, and everything built from them is
    /// physical by construction.</para>
    ///
    /// <para><b>Asks Windows for the open folder's final path</b>
    /// (<c>GetFinalPathNameByHandle</c>) rather than reading link targets one at a time:
    /// <see cref="Directory.ResolveLinkTarget(string, bool)"/> only resolves the last folder in
    /// the path, so a junction on a parent - a redirected AppData, for instance - goes unnoticed.
    /// That remains the fallback for a folder that can't be opened (access-restricted locations
    /// like WindowsApps), where it at least covers the common case of the folder itself being a
    /// link.</para>
    /// </summary>
    public static string ResolveToPhysicalPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;

        var resolved = TryGetFinalPath(path) ?? TryResolveLinkTarget(path);
        if (resolved is null || !Directory.Exists(resolved)
            || string.Equals(resolved.TrimEnd('\\'), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            return path;

        Trace.WriteLine($"[Paths] Resolved to physical path: {path} -> {resolved}");
        return resolved;
    }

    private static string? TryGetFinalPath(string path)
    {
        try
        {
            // No access rights are needed just to ask where a handle points; backup semantics
            // is what lets CreateFile open a directory at all.
            using var handle = CreateFileW(path, 0, FileShareAll, IntPtr.Zero,
                OpenExisting, FileFlagBackupSemantics, IntPtr.Zero);
            if (handle.IsInvalid) return null;

            var buffer = new char[512];
            var length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Length, 0);
            if (length > buffer.Length)
            {
                // Too small: the return value is the size needed, terminator included.
                buffer = new char[length];
                length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Length, 0);
            }
            if (length == 0 || length > buffer.Length) return null;

            // The answer comes back in the \\?\ form; strip it to an ordinary path.
            var final = new string(buffer, 0, (int)length);
            if (final.StartsWith(@"\\?\UNC\", StringComparison.Ordinal)) return @"\\" + final[8..];
            if (final.StartsWith(@"\\?\", StringComparison.Ordinal)) return final[4..];
            return final;
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[Paths] Couldn't get the final path of {path}: {ex.Message}");
            return null;
        }
    }

    private static string? TryResolveLinkTarget(string path)
    {
        try { return Directory.ResolveLinkTarget(path, returnFinalTarget: true)?.FullName; }
        catch (Exception ex)
        {
            Trace.WriteLine($"[Paths] ResolveLinkTarget failed for {path}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// True if the folder and everything in it can be opened for deletion right now: nothing holds
    /// any of it without sharing delete access. Changes nothing. Links are not followed, since a
    /// delete removes only the link, and anything that can't be examined counts as in use.
    /// </summary>
    public static bool CanDeleteTree(string folder)
    {
        try
        {
            var root = new DirectoryInfo(folder);
            if (!CanOpenForDelete(root.FullName)) return false;
            if (root.Attributes.HasFlag(System.IO.FileAttributes.ReparsePoint)) return true;

            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = System.IO.FileAttributes.ReparsePoint,
                IgnoreInaccessible = false
            };
            return root.EnumerateFileSystemInfos("*", options).All(item => CanOpenForDelete(item.FullName));
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[Paths] Couldn't examine {folder}: {ex.Message}");
            return false;
        }
    }

    private static bool CanOpenForDelete(string fullPath)
    {
        // The \\?\ form: unlike .NET's own file calls, this one stops at 260 characters without it,
        // and a pack's deepest textures can run past that.
        var path = fullPath.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + fullPath[2..] : @"\\?\" + fullPath;
        using var handle = CreateFileW(path, DeleteAccess, FileShareAll, IntPtr.Zero,
            OpenExisting, FileFlagBackupSemantics | FileFlagOpenReparsePoint, IntPtr.Zero);
        return !handle.IsInvalid;
    }

    private const uint DeleteAccess = 0x00010000;
    private const uint FileShareAll = 0x1 | 0x2 | 0x4; // read | write | delete
    private const uint OpenExisting = 3;
    private const uint FileFlagBackupSemantics = 0x02000000;
    private const uint FileFlagOpenReparsePoint = 0x00200000;

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial SafeFileHandle CreateFileW(string lpFileName, uint dwDesiredAccess,
        uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition,
        uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    /// <summary>
    /// Opens <paramref name="pid"/> with only <c>PROCESS_QUERY_LIMITED_INFORMATION</c> and
    /// <c>SYNCHRONIZE</c>, or returns null. That right is granted for almost every process a user
    /// can see, where <see cref="Process.MainModule"/> needs to read the target's memory and is
    /// refused by games run through the Xbox app. Holding the handle pins the process object, so
    /// a check made through it cannot land on a different process that reused the PID.
    /// </summary>
    public static SafeProcessHandle? OpenProcessForQuery(int pid)
    {
        var handle = OpenProcess(ProcessQueryLimitedInformation | Synchronize, false, pid);
        if (!handle.IsInvalid) return handle;

        Trace.WriteLine($"[Helpers] OpenProcess({pid}) failed: error {Marshal.GetLastPInvokeError()}");
        handle.Dispose();
        return null;
    }

    /// <summary>The full Win32 path of the process's executable, or null if it can't be read.</summary>
    public static string? GetProcessImagePath(SafeProcessHandle handle)
    {
        var buffer = new char[32768];
        var length = (uint)buffer.Length;
        if (QueryFullProcessImageNameW(handle, 0, buffer, ref length))
            return new string(buffer, 0, (int)length);

        Trace.WriteLine($"[Helpers] QueryFullProcessImageName failed: error {Marshal.GetLastPInvokeError()}");
        return null;
    }

    /// <summary>Waits up to <paramref name="timeout"/> for the process to end; true if it has.</summary>
    public static Task<bool> WaitForProcessExitAsync(SafeProcessHandle handle, TimeSpan timeout) =>
        Task.Run(() => WaitForSingleObject(handle, (uint)timeout.TotalMilliseconds) == WaitObject0);

    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint Synchronize = 0x00100000;
    private const uint WaitObject0 = 0;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial SafeProcessHandle OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, int dwProcessId);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryFullProcessImageNameW(SafeProcessHandle hProcess, uint dwFlags,
        [Out] char[] lpExeName, ref uint lpdwSize);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial uint WaitForSingleObject(SafeProcessHandle hHandle, uint dwMilliseconds);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial uint GetFinalPathNameByHandleW(SafeFileHandle hFile, [Out] char[] lpszFilePath,
        uint cchFilePath, uint dwFlags);

    /// <summary>
    /// Whether <paramref name="path"/> carries an Authenticode signature Windows trusts, from a
    /// certificate whose organisation is <paramref name="organization"/>. Revocation isn't checked:
    /// this runs on a file just downloaded over HTTPS from the signer's own server, and a
    /// revocation lookup is a network round trip to a third party that can hang for its whole
    /// timeout. Never throws.
    /// </summary>
    public static bool IsAuthenticodeSignedBy(string path, string organization)
    {
        var filePath = Marshal.StringToHGlobalUni(path);
        var fileInfo = new WinTrustFileInfo
        {
            cbStruct = (uint)Marshal.SizeOf<WinTrustFileInfo>(),
            pcwszFilePath = filePath
        };
        var fileInfoHandle = GCHandle.Alloc(fileInfo, GCHandleType.Pinned);
        var data = new WinTrustData
        {
            cbStruct = (uint)Marshal.SizeOf<WinTrustData>(),
            dwUIChoice = 2,                  // WTD_UI_NONE
            fdwRevocationChecks = 0,         // WTD_REVOKE_NONE
            dwUnionChoice = 1,               // WTD_CHOICE_FILE
            pFile = fileInfoHandle.AddrOfPinnedObject(),
            dwStateAction = 1,               // WTD_STATEACTION_VERIFY
            dwProvFlags = 0x10               // WTD_REVOCATION_CHECK_NONE
        };
        var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2

        try
        {
            var trust = WinVerifyTrust(IntPtr.Zero, ref action, ref data);
            data.dwStateAction = 2;          // WTD_STATEACTION_CLOSE, releasing what the verify held
            _ = WinVerifyTrust(IntPtr.Zero, ref action, ref data);

            if (trust != 0)
            {
                Trace.WriteLine($"[Signature] {Path.GetFileName(path)} isn't trusted (0x{trust:X8})");
                return false;
            }

            using var signer = System.Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(path);
            var matches = signer.Subject.Contains($"O={organization}", StringComparison.OrdinalIgnoreCase)
                || signer.Subject.Contains($"O=\"{organization}\"", StringComparison.OrdinalIgnoreCase);
            if (!matches)
                Trace.WriteLine($"[Signature] {Path.GetFileName(path)} is signed by {signer.Subject}, not {organization}");
            return matches;
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[Signature] Checking {Path.GetFileName(path)} failed: {ex.Message}");
            return false;
        }
        finally
        {
            fileInfoHandle.Free();
            Marshal.FreeHGlobal(filePath);
        }
    }

    // WINTRUST_FILE_INFO and WINTRUST_DATA, blittable so they marshal without help under trimming.
    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustFileInfo
    {
        public uint cbStruct;
        public IntPtr pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustData
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [LibraryImport("wintrust.dll")]
    private static partial int WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, ref WinTrustData pWVTData);


    /// <summary>
    /// A filesystem helper that recursively finds files matching <paramref name="searchPattern"/> whose directory
    /// depth relative to <paramref name="rootDirectory"/> falls within [minDepth, maxDepth].
    /// Depth 0 = rootDirectory itself, depth 1 = its immediate subfolders, etc.
    /// Stops descending once maxDepth is reached (won't walk deeper subtrees unnecessarily).
    /// Silently skips directories it can't access.
    /// </summary>
    public static IEnumerable<string> FindFilesAtDepth(
        string rootDirectory, string searchPattern, int minDepth, int maxDepth)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minDepth);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDepth, minDepth);

        return Traverse(rootDirectory, 0);

        IEnumerable<string> Traverse(string dir, int depth)
        {
            if (depth >= minDepth)
            {
                string[] files = Array.Empty<string>();
                try { files = Directory.GetFiles(dir, searchPattern); }
                catch (UnauthorizedAccessException) { }
                catch (DirectoryNotFoundException) { }

                foreach (var f in files)
                    yield return f;
            }

            if (depth < maxDepth)
            {
                string[] subdirs = Array.Empty<string>();
                try { subdirs = Directory.GetDirectories(dir); }
                catch (UnauthorizedAccessException) { }
                catch (DirectoryNotFoundException) { }

                foreach (var sub in subdirs)
                    foreach (var f in Traverse(sub, depth + 1))
                        yield return f;
            }
        }
    }


    /// <summary>
    /// The zip-entry equivalent of <see cref="FindFilesAtDepth"/>: finds every entry named
    /// <paramref name="fileName"/> (case-insensitive) whose depth within the archive falls in
    /// [minDepth, maxDepth]. Depth is the number of '/' separators in the entry's own
    /// <c>FullName</c> - 0 for an entry sitting at the archive root, 1 for one inside a single
    /// top-level folder (e.g. the branch-named folder a GitHub codeload zipball wraps everything
    /// in), 2 for one folder deeper, and so on. Zip entries always use '/' regardless of OS.
    /// Exists so callers can locate manifests (or anything else) inside a zip by shape rather
    /// than by hardcoding folder names that belong to whoever authored the archive, not to us.
    /// </summary>
    public static IEnumerable<ZipArchiveEntry> FindZipEntriesAtDepth(
        ZipArchive archive, string fileName, int minDepth, int maxDepth)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minDepth);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDepth, minDepth);

        foreach (var entry in archive.Entries)
        {
            // A directory-marker entry's FullName ends in '/', which makes its Name empty -
            // that can never equal a real file name, so no separate directory check is needed.
            if (!entry.Name.Equals(fileName, StringComparison.OrdinalIgnoreCase))
                continue;

            var depth = entry.FullName.Count(c => c == '/');
            if (depth >= minDepth && depth <= maxDepth)
                yield return entry;
        }
    }


    /// <summary>
    /// Resolves every zip entry that lives under <paramref name="folderPrefixInZip"/> (a folder's
    /// own <c>FullName</c>, trailing '/' included) to where it belongs under
    /// <paramref name="destinationDirectory"/>, with the prefix stripped and '/' converted to the
    /// platform separator. Pure path computation only - it does not touch disk or open any entry,
    /// so it carries none of a caller's I/O or threading strategy. That is deliberate: PackUpdater
    /// (already running off the UI thread via its caller) writes files inline, while ExpImpDel's
    /// import runs directly off a UI-thread button handler and wraps each file in its own
    /// <c>Task.Run</c> to keep the window responsive during a large pack - sharing this enumerator
    /// lets both use the same "which entries, what target path" logic without forcing either one
    /// onto the other's threading model.
    ///
    /// <para>An entry that would land outside the destination is dropped and logged
    /// (<see cref="ResolveZipEntryPath"/>).</para>
    /// </summary>
    public static IEnumerable<(ZipArchiveEntry Entry, string TargetPath, bool IsDirectory)> EnumerateZipFolderExtraction(
        ZipArchive archive, string folderPrefixInZip, string destinationDirectory)
    {
        foreach (var entry in archive.Entries)
        {
            if (!entry.FullName.StartsWith(folderPrefixInZip, StringComparison.OrdinalIgnoreCase))
                continue;

            var relativePath = entry.FullName[folderPrefixInZip.Length..].Replace('/', Path.DirectorySeparatorChar);
            if (string.IsNullOrEmpty(relativePath)) continue;

            var targetPath = ResolveZipEntryPath(destinationDirectory, relativePath);
            if (targetPath == null)
            {
                Trace.WriteLine($"[Helpers] Skipped a zip entry that would land outside its folder: {entry.FullName}");
                continue;
            }

            yield return (entry, targetPath, entry.FullName.EndsWith('/'));
        }
    }

    /// <summary>
    /// Where a zip entry lands under <paramref name="folder"/>, or null if it would land anywhere else.
    /// A zip stores its entry names as free text, so <c>../../x</c> or <c>C:\x</c> are legal, and
    /// <see cref="Path.Combine(string, string)"/> follows them out of the folder. <c>ZipFile.ExtractToDirectory</c>
    /// checks this itself; extracting entry by entry doesn't, so every such loop over a file the user was
    /// handed has to come through here, or a crafted pack can write anywhere the app can.
    /// </summary>
    public static string? ResolveZipEntryPath(string folder, string entryPath)
    {
        try
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
            var target = Path.GetFullPath(Path.Combine(root, entryPath));
            return target.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? target : null;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }


    /// <summary>
    /// A custom implementation of generating a proper texture set, utilizes the custom implementation of TextureSetHelpers class in Processor.cs
    /// </summary>
    public static void GenerateTexturesLists(string rootDirectory)
    {
        static string FormatMinecraftJson(List<string> paths)
        {
            if (paths == null || paths.Count == 0)
                return "[]";
            var formattedItems = paths.Select(path => $"    \"{path}\"");
            return "[\n" + string.Join(",\n", formattedItems) + "\n]";
        }

        if (!Directory.Exists(rootDirectory))
            throw new DirectoryNotFoundException($"Directory not found: {rootDirectory}");

        // ── Find all "textures" directories (unchanged) ───────────────────────────
        var texturesDirectories = Directory
            .GetDirectories(rootDirectory, "textures", SearchOption.AllDirectories)
            .ToList();

        if (Path.GetFileName(rootDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
                .Equals("textures", StringComparison.OrdinalIgnoreCase))
            texturesDirectories.Add(rootDirectory);

        if (texturesDirectories.Count == 0)
            return;

        string[] imageExtensions = { ".tga", ".png", ".jpg", ".jpeg" };

        foreach (string texturesDir in texturesDirectories)
        {
            // ── Collect all non-color file paths to exclude ───────────────────────
            //
            // ResolveTextureSets validates every texture set in one pass and gives us
            // structured access to each layer. We exclude any real-file path that
            // belongs to a non-color layer (MER/MERS, normal, heightmap).
            // Inline layers (RGB arrays / hex values) have no FilePath, so nothing
            // is added to the exclusion set for them.

            var pbrTextures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var resolvedSets = TextureSetHelper.ResolveTextureSets(texturesDir);

            foreach (var rs in resolvedSets)
            {
                // MER / MERS layer
                if (rs.Mer is { IsInline: false, FilePath: not null } mer)
                    pbrTextures.Add(mer.FilePath);

                // Normal or heightmap layer
                if (rs.NormalOrHeight is { IsInline: false, FilePath: not null } normalOrHeight)
                    pbrTextures.Add(normalOrHeight.FilePath);
            }

            // ── Collect all image files (unchanged) ───────────────────────────────
            var imageFiles = new List<string>();
            foreach (string ext in imageExtensions)
            {
                imageFiles.AddRange(Directory.GetFiles(texturesDir, $"*{ext}", SearchOption.AllDirectories));
                imageFiles.AddRange(Directory.GetFiles(texturesDir, $"*{ext.ToUpper()}", SearchOption.AllDirectories));
            }

            // ── Build relative paths, filtering out non-color PBR textures ────────
            var filteredPaths = new List<string>();
            foreach (string filePath in imageFiles.Distinct())
            {
                if (pbrTextures.Contains(filePath))
                    continue;

                string relativePath = Path.GetRelativePath(texturesDir, filePath).Replace('\\', '/');
                string pathWithoutExtension = Path.ChangeExtension(relativePath, null);
                filteredPaths.Add("textures/" + pathWithoutExtension);
            }

            // Distinct AFTER stripping extensions, not just on file paths: the same texture
            // name can legitimately exist under two extensions, and the game resolves that
            // to one texture (.tga > .png > .jpg > .jpeg). Alchitex creates exactly this
            // situation when it rewrites a colour texture as .tga next to the original -
            // without this the list carries the same entry twice.
            filteredPaths = filteredPaths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            filteredPaths.Sort();

            File.WriteAllText(
                Path.Combine(texturesDir, "textures_list.json"),
                FormatMinecraftJson(filteredPaths));
        }
    }


    /// <summary>
    /// Every file the game writes into an installed pack for its own use - caches and
    /// signatures, never authored content. Both spellings of the textures list (and of the
    /// signature file) are here because packs in the wild carry either.
    /// </summary>
    private static readonly string[] BookkeepingFileNames =
    {
        "contents.json", "textures_list.json", "texture_list.json", "signatures.json", "signature.json",
    };

    /// <summary>
    /// Strips every game-generated bookkeeping file out of a pack, recursively.
    ///
    /// Used when a pack leaves the app (export): the game treats these as authoritative
    /// caches, so shipping a stale one is strictly worse than shipping none - anything it
    /// fails to list simply doesn't load. Also the first half of RegenerateBookkeepingFiles,
    /// since the singular "texture_list.json" and the signature files are never regenerated
    /// and so have to be deleted rather than overwritten.
    ///
    /// contents.json is written read-only by the game, hence the attribute clearing. A file
    /// that can't be deleted (locked by the game, AV, indexing) is logged and skipped rather
    /// than aborting the sweep.
    /// </summary>
    public static void RemoveBookkeepingFiles(string packRoot)
    {
        if (!Directory.Exists(packRoot)) return;

        foreach (var name in BookkeepingFileNames)
        {
            string[] matches;
            try { matches = Directory.GetFiles(packRoot, name, SearchOption.AllDirectories); }
            catch (Exception ex)
            {
                Trace.WriteLine($"[Bookkeeping] Couldn't scan '{packRoot}' for '{name}': {ex.Message}");
                continue;
            }

            foreach (var file in matches)
                TryDeleteBookkeepingFile(file);
        }
    }

    /// <summary>
    /// Writes the bookkeeping files an *installed* pack is expected to have: a
    /// textures_list.json in every textures folder (GenerateTexturesLists) plus an empty
    /// contents.json next to manifest.json.
    ///
    /// Only ever for packs this app produced or deployed itself - Vanilla RTX installs
    /// (PackUpdater) and Alchitex's generated RTX packs, where regenerating caches is part
    /// of the job we were asked to do. Deliberately NOT done on plain imports: an imported
    /// pack is somebody else's work, and rewriting its bookkeeping would be mutilating it
    /// rather than importing it.
    ///
    /// contents.json is the game's own file-location cache and can't be authored by us; an
    /// empty object is enough for the game to rebuild it, and is what keeps it from trusting
    /// whatever stale one was there before.
    ///
    /// Each half is independently guarded - a failure to list textures shouldn't cost the
    /// pack its contents.json, and neither is worth failing a whole install/generation over.
    /// </summary>
    public static void GenerateBookkeepingFiles(string packRoot)
    {
        try
        {
            GenerateTexturesLists(packRoot);
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[Bookkeeping] textures_list.json generation failed for '{packRoot}': {ex.Message}");
        }

        var contentsPath = Path.Combine(packRoot, "contents.json");
        try
        {
            if (File.Exists(contentsPath)) TryDeleteBookkeepingFile(contentsPath);
            File.WriteAllText(contentsPath, "{}");
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[Bookkeeping] Couldn't write '{contentsPath}': {ex.Message}");
        }
    }

    /// <summary>
    /// Clears out every stale bookkeeping file and then writes fresh ones. For packs whose
    /// contents we just changed on disk (Alchitex): overwriting isn't enough on its own,
    /// because the file names we no longer generate would otherwise survive and keep
    /// pointing at a pack that no longer looks like that.
    /// </summary>
    public static void RegenerateBookkeepingFiles(string packRoot)
    {
        RemoveBookkeepingFiles(packRoot);
        GenerateBookkeepingFiles(packRoot);
    }

    private static void TryDeleteBookkeepingFile(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & System.IO.FileAttributes.ReadOnly) != 0)
                File.SetAttributes(path, attributes & ~System.IO.FileAttributes.ReadOnly);

            File.Delete(path);
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[Bookkeeping] Couldn't delete '{path}': {ex.Message}");
        }
    }
}
