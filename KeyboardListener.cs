using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using KeySound.Models;

namespace KeySound;

internal sealed class KeyboardListener : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const uint WmKeyDown = 0x0100;
    private const uint WmKeyUp = 0x0101;
    private const uint WmSysKeyDown = 0x0104;
    private const uint WmSysKeyUp = 0x0105;
    private const uint WmQuit = 0x0012;

    private readonly LowLevelKeyboardProc _hookProcedure;
    private readonly Channel<RawKeyEvent> _keyEvents = Channel.CreateBounded<RawKeyEvent>(
        new BoundedChannelOptions(1_024)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = true
        });
    private readonly ManualResetEventSlim _started = new();
    private readonly KeyboardEventTracker _tracker = new();

    private Thread? _messageThread;
    private Task? _eventPublisher;
    private IntPtr _hookHandle;
    private uint _hookThreadId;
    private Exception? _startupException;
    private long _droppedEvents;

    public KeyboardListener() => _hookProcedure = HookCallback;

    public event EventHandler<GlobalKeyEventArgs>? KeyDown;
    public event EventHandler<GlobalKeyEventArgs>? KeyUp;

    public bool IsActive => _hookHandle != IntPtr.Zero;
    public long DroppedEvents => Interlocked.Read(ref _droppedEvents);

    public void Start()
    {
        if (_messageThread is not null)
        {
            return;
        }

        _eventPublisher = Task.Run(PublishKeyEventsAsync);
        _messageThread = new Thread(RunMessageLoop)
        {
            IsBackground = true,
            Name = "KeySound keyboard listener"
        };
        _messageThread.Start();
        _started.Wait();

        if (_startupException is not null)
        {
            Dispose();
            throw new InvalidOperationException("Unable to start the global keyboard listener.", _startupException);
        }
    }

    private void RunMessageLoop()
    {
        _hookThreadId = GetCurrentThreadId();
        try
        {
            _hookHandle = SetWindowsHookEx(WhKeyboardLl, _hookProcedure, IntPtr.Zero, 0);
            if (_hookHandle == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to install the keyboard hook.");
            }

            _started.Set();
            while (GetMessage(out var message, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(in message);
                DispatchMessage(in message);
            }
        }
        catch (Exception exception)
        {
            _startupException = exception;
            _started.Set();
        }
        finally
        {
            if (_hookHandle != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookHandle);
                _hookHandle = IntPtr.Zero;
            }

            _keyEvents.Writer.TryComplete();
        }
    }

    // Runs on Windows' input path: only copies fixed fields into a bounded channel and passes input through.
    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0)
            {
                var message = unchecked((uint)wParam.ToInt64());
                var isDown = message == WmKeyDown || message == WmSysKeyDown;
                var isUp = message == WmKeyUp || message == WmSysKeyUp;

                if (isDown || isUp)
                {
                    var data = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
                    if (!_keyEvents.Writer.TryWrite(new RawKeyEvent(data.VirtualKeyCode, data.ScanCode, data.Flags, isUp)))
                    {
                        Interlocked.Increment(ref _droppedEvents);
                    }
                }
            }
        }
        catch
        {
            // Managed exceptions must never escape a native hook callback.
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private async Task PublishKeyEventsAsync()
    {
        await foreach (var raw in _keyEvents.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            var args = _tracker.Process(raw.VirtualKeyCode, raw.ScanCode, raw.Flags, raw.IsKeyUp);
            if (raw.IsKeyUp)
            {
                KeyUp?.Invoke(this, args);
            }
            else
            {
                KeyDown?.Invoke(this, args);
            }
        }
    }

    public void Dispose()
    {
        if (_messageThread is null)
        {
            return;
        }

        PostThreadMessage(_hookThreadId, WmQuit, UIntPtr.Zero, IntPtr.Zero);
        _messageThread.Join(TimeSpan.FromSeconds(2));
        _keyEvents.Writer.TryComplete();
        try
        {
            _eventPublisher?.GetAwaiter().GetResult();
        }
        catch
        {
            // Ignore shutdown publisher errors.
        }

        _messageThread = null;
        _eventPublisher = null;
    }

    private readonly record struct RawKeyEvent(uint VirtualKeyCode, uint ScanCode, uint Flags, bool IsKeyUp);

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint VirtualKeyCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public IntPtr WindowHandle;
        public uint MessageId;
        public UIntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public Point Point;
        public uint Private;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc procedure, IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hookHandle);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hookHandle, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetMessage(out Message message, IntPtr windowHandle, uint minimumFilter, uint maximumFilter);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(in Message message);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(in Message message);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostThreadMessage(uint threadId, uint message, UIntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}

internal sealed class KeyboardEventTracker
{
    private readonly HashSet<string> _pressedKeys = new(StringComparer.OrdinalIgnoreCase);

    public GlobalKeyEventArgs Process(uint virtualKeyCode, uint scanCode, uint flags, bool isKeyUp)
    {
        var keyId = KeyCatalog.ResolveKeyId(virtualKeyCode, scanCode, flags);
        var trackingToken = keyId ?? $"VK_{virtualKeyCode:X2}_{(flags & 0x01) != 0}";
        var isRepeat = false;

        if (isKeyUp)
        {
            _pressedKeys.Remove(trackingToken);
        }
        else
        {
            isRepeat = !_pressedKeys.Add(trackingToken);
        }

        var ctrlDown = _pressedKeys.Contains("LeftCtrl") || _pressedKeys.Contains("RightCtrl");
        var altDown = _pressedKeys.Contains("LeftAlt") || _pressedKeys.Contains("RightAlt");
        var shiftDown = _pressedKeys.Contains("LeftShift") || _pressedKeys.Contains("RightShift");

        return new GlobalKeyEventArgs(
            virtualKeyCode,
            scanCode,
            flags,
            keyId,
            isKeyUp,
            isRepeat,
            ctrlDown,
            altDown,
            shiftDown);
    }

    public void Reset() => _pressedKeys.Clear();
}

public sealed class GlobalKeyEventArgs(
    uint virtualKeyCode,
    uint scanCode,
    uint flags,
    string? keyId,
    bool isKeyUp,
    bool isRepeat,
    bool ctrlDown,
    bool altDown,
    bool shiftDown) : EventArgs
{
    public uint VirtualKeyCode { get; } = virtualKeyCode;
    public uint ScanCode { get; } = scanCode;
    public uint Flags { get; } = flags;
    public string? KeyId { get; } = keyId;
    public bool IsKeyUp { get; } = isKeyUp;
    public bool IsRepeat { get; } = isRepeat;
    public bool CtrlDown { get; } = ctrlDown;
    public bool AltDown { get; } = altDown;
    public bool ShiftDown { get; } = shiftDown;
}
