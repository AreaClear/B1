using System.Runtime.InteropServices;

namespace ZufeiBooster.AimLab;

/// <summary>Relative mouse movement through SendInput - the emulator sees a real mouse.</summary>
internal static class InputSender
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public MOUSEINPUT mi; }

    private const uint INPUT_MOUSE = 0, MOVE = 0x0001;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint n, INPUT[] inputs, int size);

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vk);
    [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint ms);

    private static readonly INPUT[] One = new INPUT[1];

    public static void Move(int dx, int dy)
    {
        if (dx == 0 && dy == 0) return;
        One[0].type = INPUT_MOUSE;
        One[0].mi.dx = dx;
        One[0].mi.dy = dy;
        One[0].mi.dwFlags = MOVE;
        SendInput(1, One, Marshal.SizeOf<INPUT>());
    }

    public static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    public static void HighRes(bool on)
    {
        try { if (on) timeBeginPeriod(1); else timeEndPeriod(1); } catch { }
    }
}