using System.Collections;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace Anarchy.Toolkit.Automation.Build.Component.Tasks;

/// <summary>
/// Windows-only detached process launch for the background mock server.
/// </summary>
internal static class WindowsMockServerLaunch
{
    private const uint ProcThreadAttributeHandleList = 0x00020002;
    private const uint StartfUseStdHandles = 0x00000100;

    private const uint ExtendedStartupInfoPresent = 0x00080000;
    private const uint CreateUnicodeEnvironment = 0x00000400;
    private const uint CreateNoWindow = 0x08000000;

    private const uint FileAppendData = 0x00000004;
    private const uint GenericRead = 0x80000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint FileShareDelete = 0x00000004;
    private const uint OpenAlways = 4;
    private const uint OpenExisting = 3;
    private const uint FileAttributeNormal = 0x00000080;

    private const uint CleanupWaitMs = 5_000;

    /// <summary>
    /// Starts a detached child process with stdout/stderr redirected to <paramref name="logFile"/> through inherited
    /// native handles (no shell).
    /// </summary>
    /// <param name="command">Executable and arguments; index 0 is the executable name/path.</param>
    /// <param name="workingDirectory">Working directory for the process.</param>
    /// <param name="logFile">Log file path for both stdout and stderr.</param>
    /// <returns>A <see cref="Process"/> instance bound to the launched PID.</returns>
    /// <exception cref="PlatformNotSupportedException">Not running on Windows.</exception>
    [SupportedOSPlatform("windows")]
    internal static Process Start(IReadOnlyList<string> command, string workingDirectory, string logFile)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException($"{nameof(WindowsMockServerLaunch)} is supported only on Windows.");
        }

        ArgumentNullException.ThrowIfNull(command);
        if (command.Count == 0 || string.IsNullOrWhiteSpace(command[0]))
        {
            throw new ArgumentException("The command must contain an executable in its first entry.", nameof(command));
        }

        if (string.IsNullOrWhiteSpace(workingDirectory))
        {
            throw new ArgumentException("Working directory must not be empty.", nameof(workingDirectory));
        }

        if (string.IsNullOrWhiteSpace(logFile))
        {
            throw new ArgumentException("Log file must not be empty.", nameof(logFile));
        }

        var fullWorkingDirectory = Path.GetFullPath(workingDirectory);
        if (!Directory.Exists(fullWorkingDirectory))
        {
            throw new DirectoryNotFoundException($"Working directory does not exist: {fullWorkingDirectory}");
        }

        var fullLogFile = Path.GetFullPath(logFile);
        if (Path.GetDirectoryName(fullLogFile) is { } logDirectory)
        {
            Directory.CreateDirectory(logDirectory);
        }

        var commandLine = BuildCommandLine(command);
        var commandLineBuffer = new StringBuilder(commandLine);

        using var logHandle = OpenInheritableFile(fullLogFile, FileAppendData, OpenAlways);
        using var inputHandle = OpenInheritableFile("NUL", GenericRead, OpenExisting);
        using var startupInfo = StartupInfoExHandle.Create(inputHandle.Value, logHandle.Value);
        var startupInfoValue = startupInfo.Value;

        ProcessInformation processInfo = default;
        var environmentBlock = CreateEnvironmentBlock();
        try
        {
            if (!NativeMethods.CreateProcessW(
                    lpApplicationName: null,
                    lpCommandLine: commandLineBuffer,
                    lpProcessAttributes: IntPtr.Zero,
                    lpThreadAttributes: IntPtr.Zero,
                    bInheritHandles: true,
                    dwCreationFlags: ExtendedStartupInfoPresent | CreateNoWindow | CreateUnicodeEnvironment,
                    lpEnvironment: environmentBlock,
                    lpCurrentDirectory: fullWorkingDirectory,
                    lpStartupInfo: ref startupInfoValue,
                    lpProcessInformation: out processInfo))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not start the Windows mock-server process.");
            }

            try
            {
                var process = Process.GetProcessById(checked((int)processInfo.ProcessId));
                try
                {
                    // Acquire a managed handle before releasing the native handle to this process.
                    _ = process.SafeHandle;
                    return process;
                }
                catch
                {
                    process.Dispose();
                    throw;
                }
            }
            catch
            {
                TryTerminateAndWait(processInfo.Process);
                throw;
            }
        }
        finally
        {
            Marshal.FreeHGlobal(environmentBlock);
            if (processInfo.Thread != IntPtr.Zero)
            {
                NativeMethods.CloseHandle(processInfo.Thread);
            }

            if (processInfo.Process != IntPtr.Zero)
            {
                NativeMethods.CloseHandle(processInfo.Process);
            }
        }
    }

    private static IntPtr CreateEnvironmentBlock()
    {
        var variables = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            variables.Add((string)entry.Key, (string)entry.Value!);
        }

        variables["NO_COLOR"] = "1";
        return Marshal.StringToHGlobalUni(string.Join("\0", variables.Select(pair => $"{pair.Key}={pair.Value}")) + '\0');
    }

    internal static string BuildCommandLine(IReadOnlyList<string> command)
    {
        var builder = new StringBuilder();
        for (var index = 0; index < command.Count; index++)
        {
            var value = command[index] ?? throw new ArgumentException($"Command argument at index {index} is null.", nameof(command));
            if (value.Contains('\0'))
            {
                throw new ArgumentException($"Command argument at index {index} contains a NUL character.", nameof(command));
            }

            if (index > 0)
            {
                builder.Append(' ');
            }

            AppendWindowsArgument(builder, value);
        }

        return builder.ToString();
    }

    private static void AppendWindowsArgument(StringBuilder commandLine, string argument)
    {
        if (argument.Length == 0)
        {
            commandLine.Append("\"\"");
            return;
        }

        var requiresQuotes = argument.Any(static character => character is ' ' or '\t' or '\n' or '\v' or '"');
        if (!requiresQuotes)
        {
            commandLine.Append(argument);
            return;
        }

        commandLine.Append('"');
        var pendingBackslashes = 0;
        foreach (var character in argument)
        {
            if (character == '\\')
            {
                pendingBackslashes++;
                continue;
            }

            if (character == '"')
            {
                commandLine.Append('\\', pendingBackslashes * 2 + 1);
                commandLine.Append('"');
                pendingBackslashes = 0;
                continue;
            }

            if (pendingBackslashes > 0)
            {
                commandLine.Append('\\', pendingBackslashes);
                pendingBackslashes = 0;
            }

            commandLine.Append(character);
        }

        if (pendingBackslashes > 0)
        {
            commandLine.Append('\\', pendingBackslashes * 2);
        }

        commandLine.Append('"');
    }

    private static InheritableHandle OpenInheritableFile(string path, uint access, uint creationDisposition)
    {
        var securityAttributes = new SecurityAttributes
        {
            Length = (uint)Marshal.SizeOf<SecurityAttributes>(),
            InheritHandle = true,
            SecurityDescriptor = IntPtr.Zero,
        };

        var handle = NativeMethods.CreateFileW(
            lpFileName: path,
            dwDesiredAccess: access,
            dwShareMode: FileShareRead | FileShareWrite | FileShareDelete,
            lpSecurityAttributes: ref securityAttributes,
            dwCreationDisposition: creationDisposition,
            dwFlagsAndAttributes: FileAttributeNormal,
            hTemplateFile: IntPtr.Zero);

        if (handle == new IntPtr(-1))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Could not open '{path}' for child stream redirection.");
        }

        return new InheritableHandle(handle);
    }

    private static void TryTerminateAndWait(IntPtr processHandle)
    {
        if (processHandle == IntPtr.Zero)
        {
            return;
        }

        _ = NativeMethods.TerminateProcess(processHandle, 1);
        _ = NativeMethods.WaitForSingleObject(processHandle, CleanupWaitMs);
    }

    private sealed class InheritableHandle : SafeHandle
    {
        // The lease keeps the raw handle valid through startup-info construction and CreateProcess.
        public InheritableHandle(IntPtr value) : base(IntPtr.Zero, ownsHandle: true) => SetHandle(value);

        public override bool IsInvalid => handle == IntPtr.Zero || handle == new IntPtr(-1);

        public IntPtr Value => handle;

        protected override bool ReleaseHandle() => NativeMethods.CloseHandle(handle);
    }

    private sealed class StartupInfoExHandle : IDisposable
    {
        private IntPtr _attributeList = IntPtr.Zero;
        private IntPtr _allowedHandles = IntPtr.Zero;
        private bool _attributeListInitialized;

        private StartupInfoExHandle()
        {
        }

        public StartupInfoEx Value { get; private set; }

        public static StartupInfoExHandle Create(IntPtr inputHandle, IntPtr logHandle)
        {
            var handle = new StartupInfoExHandle();
            try
            {
                handle.Initialize(inputHandle, logHandle);
                return handle;
            }
            catch
            {
                handle.Dispose();
                throw;
            }
        }

        private void Initialize(IntPtr inputHandle, IntPtr logHandle)
        {
            nuint requiredSize = 0;
            _ = NativeMethods.InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref requiredSize);
            if (requiredSize == 0)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not size the Windows process attribute list.");
            }

            _attributeList = Marshal.AllocHGlobal(checked((int)requiredSize));
            if (!NativeMethods.InitializeProcThreadAttributeList(_attributeList, 1, 0, ref requiredSize))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not initialize the Windows process attribute list.");
            }

            _attributeListInitialized = true;

            _allowedHandles = Marshal.AllocHGlobal(2 * IntPtr.Size);
            Marshal.WriteIntPtr(_allowedHandles, inputHandle);
            Marshal.WriteIntPtr(_allowedHandles, IntPtr.Size, logHandle);

            if (!NativeMethods.UpdateProcThreadAttribute(
                    _attributeList,
                    0,
                    (IntPtr)ProcThreadAttributeHandleList,
                    _allowedHandles,
                    (IntPtr)(2 * IntPtr.Size),
                    IntPtr.Zero,
                    IntPtr.Zero))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not set the Windows process handle allowlist.");
            }

            Value = new StartupInfoEx
            {
                StartupInfo = new StartupInfo
                {
                    Size = (uint)Marshal.SizeOf<StartupInfoEx>(),
                    Flags = StartfUseStdHandles,
                    StandardInput = inputHandle,
                    StandardOutput = logHandle,
                    StandardError = logHandle,
                },
                AttributeList = _attributeList,
            };
        }

        public void Dispose()
        {
            if (_attributeList != IntPtr.Zero)
            {
                if (_attributeListInitialized)
                {
                    NativeMethods.DeleteProcThreadAttributeList(_attributeList);
                }

                Marshal.FreeHGlobal(_attributeList);
                _attributeList = IntPtr.Zero;
                _attributeListInitialized = false;
            }

            if (_allowedHandles != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_allowedHandles);
                _allowedHandles = IntPtr.Zero;
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr Process;
        public IntPtr Thread;
        public uint ProcessId;
        public uint ThreadId;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public uint Size;
        public IntPtr Reserved;
        public IntPtr Desktop;
        public IntPtr Title;
        public uint X;
        public uint Y;
        public uint Width;
        public uint Height;
        public uint Columns;
        public uint Rows;
        public uint FillAttribute;
        public uint Flags;
        public ushort ShowWindow;
        public ushort ReservedSize;
        public IntPtr ReservedBuffer;
        public IntPtr StandardInput;
        public IntPtr StandardOutput;
        public IntPtr StandardError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfoEx
    {
        public StartupInfo StartupInfo;
        public IntPtr AttributeList;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        public uint Length;
        public IntPtr SecurityDescriptor;

        [MarshalAs(UnmanagedType.Bool)]
        public bool InheritHandle;
    }

    private static class NativeMethods
    {
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CreateProcessW(
            string? lpApplicationName,
            StringBuilder lpCommandLine,
            IntPtr lpProcessAttributes,
            IntPtr lpThreadAttributes,
            [MarshalAs(UnmanagedType.Bool)] bool bInheritHandles,
            uint dwCreationFlags,
            IntPtr lpEnvironment,
            string? lpCurrentDirectory,
            ref StartupInfoEx lpStartupInfo,
            out ProcessInformation lpProcessInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool InitializeProcThreadAttributeList(
            IntPtr lpAttributeList,
            int dwAttributeCount,
            int dwFlags,
            ref nuint lpSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UpdateProcThreadAttribute(
            IntPtr lpAttributeList,
            uint dwFlags,
            IntPtr attribute,
            IntPtr lpValue,
            IntPtr cbSize,
            IntPtr lpPreviousValue,
            IntPtr lpReturnSize);

        [DllImport("kernel32.dll")]
        public static extern void DeleteProcThreadAttributeList(IntPtr lpAttributeList);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
        public static extern IntPtr CreateFileW(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            ref SecurityAttributes lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool TerminateProcess(IntPtr hProcess, uint uExitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CloseHandle(IntPtr hObject);
    }
}
