using System;
using System.Threading;

namespace WaktuSholat.App.Services;

public sealed class SingleInstanceGuard : IDisposable
{
    private const string MutexName = @"Local\WaktuSholat_SingleInstance_Mutex";
    private const string SignalEventName = @"Local\WaktuSholat_ShowPopup_Event";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle? _signalEvent;
    private readonly ManualResetEventSlim? _shutdownEvent;
    private readonly Thread? _listenerThread;
    private bool _ownsMutex;
    private bool _disposed;

    public SingleInstanceGuard()
    {
        bool createdNew;
        _mutex = new Mutex(initiallyOwned: true, MutexName, out createdNew);

        if (!createdNew)
        {
            // Try acquiring an abandoned mutex so a prior crash does not block relaunch.
            try
            {
                createdNew = _mutex.WaitOne(0, false);
            }
            catch (AbandonedMutexException)
            {
                createdNew = true;
            }
        }

        IsPrimaryInstance = createdNew;
        _ownsMutex = createdNew;

        if (IsPrimaryInstance)
        {
            _signalEvent = new EventWaitHandle(false, EventResetMode.AutoReset, SignalEventName);
            _shutdownEvent = new ManualResetEventSlim(false);
            _listenerThread = new Thread(ListenForSecondaryInstances)
            {
                IsBackground = true,
                Name = "WaktuSholat.SingleInstanceListener"
            };
            _listenerThread.Start();
        }
    }

    public bool IsPrimaryInstance { get; }

    public event EventHandler? SecondaryLaunchRequested;

    public void SignalPrimaryInstance()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(SignalEventName, out EventWaitHandle? existing))
            {
                using (existing)
                {
                    existing.Set();
                }
            }
        }
        catch
        {
            // Ignore when primary instance is exiting concurrently.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _shutdownEvent?.Set();
        _listenerThread?.Join(500);

        _signalEvent?.Dispose();
        _shutdownEvent?.Dispose();

        if (_ownsMutex)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch
            {
                // Ignore if already released on another path.
            }

            _ownsMutex = false;
        }

        _mutex.Dispose();
    }

    private void ListenForSecondaryInstances()
    {
        if (_signalEvent is null || _shutdownEvent is null)
        {
            return;
        }

        WaitHandle[] handles = { _signalEvent, _shutdownEvent.WaitHandle };

        while (!_disposed)
        {
            int signaled = WaitHandle.WaitAny(handles);
            if (signaled == 1 || _disposed)
            {
                break;
            }

            SecondaryLaunchRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
