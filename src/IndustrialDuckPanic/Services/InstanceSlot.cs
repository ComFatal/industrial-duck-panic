using IndustrialDuckPanic.Core;

namespace IndustrialDuckPanic.Services;

/// <summary>
/// Each window open at the same time takes the lowest free slot (0, 1, 2…) and keeps it until it closes.
/// The slot picks the settings file, so every window remembers its own character and position: open the app
/// once per account and each one comes back as it was.
/// </summary>
public static class InstanceSlot
{
    private static Mutex? _held; // kept for the life of the process

    public static int Current { get; private set; }

    public static void Claim()
    {
        for (var slot = 0; slot < 32; slot++)
        {
            var mutex = new Mutex(initiallyOwned: true, $@"Local\{AppConstants.AppId}.slot.{slot}", out var createdNew);
            if (createdNew)
            {
                _held = mutex;
                Current = slot;
                return;
            }
            mutex.Dispose();
        }
        Current = 0; // 32 windows open: share the first one's settings rather than refuse to start
    }
}
