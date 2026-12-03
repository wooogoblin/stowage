using System.ComponentModel;
using System.Runtime.InteropServices;
using Stowage.Core.Execution;

namespace Stowage.Service.FileSystem {
    public static class HardLinkNative {
        const int LinuxCrossDevice = 18;
        const int LinuxFileExists = 17;
        const int WindowsNotSameDevice = 17;
        const int WindowsFileExists = 80;
        const int WindowsAlreadyExists = 183;
        const int ReadOnlyFlag = 0;
        const string CrossDeviceText =
            "Источник и назначение на разных файловых системах. Выберите в категории «Копия» или смонтируйте их в одну ФС.";

        [DllImport("libc", EntryPoint = "link", SetLastError = true)]
        static extern int LinuxLink(string existingPath, string newPath);

        [DllImport("libc", EntryPoint = "open", SetLastError = true)]
        static extern int LinuxOpen(string path, int flags);

        [DllImport("libc", EntryPoint = "fsync", SetLastError = true)]
        static extern int LinuxFsync(int descriptor);

        [DllImport("libc", EntryPoint = "close", SetLastError = true)]
        static extern int LinuxClose(int descriptor);

        [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool WindowsCreateHardLink(string newFileName, string existingFileName, IntPtr securityAttributes);

        public static void CreateHardLink(string existingPath, string newPath) {
            if(OperatingSystem.IsWindows()) {
                if(!WindowsCreateHardLink(newPath, existingPath, IntPtr.Zero)) {
                    int error = Marshal.GetLastPInvokeError();
                    Throw(error, error == WindowsNotSameDevice, error is WindowsFileExists or WindowsAlreadyExists, newPath);
                }

                return;
            }

            if(LinuxLink(existingPath, newPath) != 0) {
                int error = Marshal.GetLastPInvokeError();
                Throw(error, error == LinuxCrossDevice, error == LinuxFileExists, newPath);
            }
        }

        public static void FlushDirectory(string path) {
            if(!OperatingSystem.IsLinux()) {
                return;
            }

            int descriptor = LinuxOpen(path, ReadOnlyFlag);
            if(descriptor < 0) {
                throw new IOException(new Win32Exception(Marshal.GetLastPInvokeError()).Message);
            }

            try {
                if(LinuxFsync(descriptor) != 0) {
                    throw new IOException(new Win32Exception(Marshal.GetLastPInvokeError()).Message);
                }
            } finally {
                LinuxClose(descriptor);
            }
        }

        static void Throw(int error, bool crossDevice, bool exists, string path) {
            if(crossDevice) {
                throw new PlacementException(CrossDeviceText);
            }

            if(exists) {
                throw new IOException($"Файл уже существует: {path}");
            }

            throw new IOException(new Win32Exception(error).Message);
        }
    }
}
