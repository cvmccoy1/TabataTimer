using System.Windows.Threading;

namespace TabataTimer.Services
{
    /// <summary>
    /// A single long-lived STA thread running a Dispatcher loop, used to own
    /// WPF <see cref="System.Windows.Media.MediaPlayer"/> instances.
    /// MediaPlayer needs a running Dispatcher on the thread that created it for
    /// its events (MediaOpened, MediaEnded) to fire, and the thread must stay
    /// alive for the whole time a sound is playing.
    /// </summary>
    internal sealed class MediaPlaybackThread : IDisposable
    {
        private readonly Dispatcher _dispatcher;

        public MediaPlaybackThread(string name)
        {
            Dispatcher? dispatcher = null;
            using var ready = new ManualResetEventSlim();

            var thread = new Thread(() =>
            {
                dispatcher = Dispatcher.CurrentDispatcher;
                ready.Set();
                Dispatcher.Run();
            })
            {
                IsBackground = true,
                Name = name
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();

            // Wait for the thread to publish its Dispatcher (not for it to exit).
            ready.Wait();
            _dispatcher = dispatcher!;
        }

        private bool IsAlive => !_dispatcher.HasShutdownStarted;

        /// <summary>Queue an action on the playback thread without waiting.</summary>
        public void Post(Action action)
        {
            if (!IsAlive) return;
            _dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
            {
                try { action(); } catch { /* never crash over audio */ }
            });
        }

        /// <summary>Run an action on the playback thread and wait (bounded) for it.</summary>
        public void Invoke(Action action, TimeSpan timeout)
        {
            if (!IsAlive) return;
            try
            {
                _dispatcher.Invoke(action, DispatcherPriority.Send, CancellationToken.None, timeout);
            }
            catch { /* never crash over audio */ }
        }

        public void Dispose()
        {
            if (IsAlive)
                _dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
        }
    }
}
