using System.Runtime.InteropServices;

namespace BotImproverSW2.Utils;

public static class MemoryPatchHelper
{
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern unsafe bool VirtualProtect(nint lpAddress, nuint dwSize, uint flNewProtect, uint* lpflOldProtect);

    [DllImport("libc", EntryPoint = "mprotect")]
    private static extern int mprotect(nint addr, nuint len, int prot);

    private const uint PAGE_EXECUTE_READWRITE = 0x40;
    private const int PROT_READ_WRITE_EXEC = 7;

    public static unsafe bool WriteBytes(nint baseAddr, int offset, byte[] patch)
    {
        nint addr = baseAddr + offset;
        int len = patch.Length;

        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                uint old = 0;
                if (!VirtualProtect(addr, (nuint)len, PAGE_EXECUTE_READWRITE, &old))
                    return false;
                Marshal.Copy(patch, 0, addr, len);
                VirtualProtect(addr, (nuint)len, old, &old);
            }
            else
            {
                // Linux: page-align the address for mprotect
                long pageSize = 4096;
                nint pageAddr = (nint)((long)addr & ~(pageSize - 1));
                nuint pageLen = (nuint)((long)addr + len - (long)pageAddr + pageSize - 1) & ~(nuint)(pageSize - 1);
                mprotect(pageAddr, pageLen, PROT_READ_WRITE_EXEC);
                Marshal.Copy(patch, 0, addr, len);
                mprotect(pageAddr, pageLen, 5); // PROT_READ | PROT_EXEC
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static unsafe bool VerifyBytes(nint baseAddr, int offset, byte[] expected)
    {
        nint addr = baseAddr + offset;
        byte[] actual = new byte[expected.Length];
        Marshal.Copy(addr, actual, 0, expected.Length);
        for (int i = 0; i < expected.Length; i++)
            if (actual[i] != expected[i]) return false;
        return true;
    }
}
