using System;
using System.IO;
using System.Security;
using System.Threading;

namespace VSCTabs
{
    internal enum SingleInstanceCommand
    {
        None,
        Show
    }

    internal static class SingleInstanceCommandPath
    {
        internal static bool Dispatch(SingleInstanceCommand command, Action show)
        {
            if (command == SingleInstanceCommand.None) return false;
            if (command != SingleInstanceCommand.Show)
                throw new ArgumentOutOfRangeException("command");
            if (show == null) throw new ArgumentNullException("show");
            show();
            return true;
        }

        internal static bool ContinueAsPrimary(bool isPrimary,
            SingleInstanceCommand command, Action notifyExisting)
        {
            if (isPrimary) return true;
            Dispatch(command, notifyExisting);
            return false;
        }
    }

    internal sealed class SingleInstanceSession : IDisposable
    {
        internal const string LegacyMutexName = @"Local\CodeWindowTabs-9AC3910A";
        internal const string CurrentMutexName = @"Local\VSCTabs-9AC3910A";
        internal const string CommandEventName = @"Local\VSCTabs-9AC3910A-Show";

        private Mutex legacyMutex;
        private Mutex currentMutex;
        private readonly string commandEventName;
        private EventWaitHandle commandEvent;
        private bool disposed;

        internal bool IsPrimary { get; private set; }

        internal SingleInstanceSession()
            : this(LegacyMutexName, CurrentMutexName, CommandEventName) { }

        internal SingleInstanceSession(string legacyName, string currentName,
            string commandName)
        {
            if (String.IsNullOrWhiteSpace(legacyName))
                throw new ArgumentException("A legacy mutex name is required.", "legacyName");
            if (String.IsNullOrWhiteSpace(currentName))
                throw new ArgumentException("A current mutex name is required.", "currentName");
            if (String.IsNullOrWhiteSpace(commandName))
                throw new ArgumentException("A command event name is required.", "commandName");

            commandEventName = commandName;
            try
            {
                bool legacyCreated;
                bool currentCreated;
                legacyMutex = new Mutex(true, legacyName, out legacyCreated);
                currentMutex = new Mutex(true, currentName, out currentCreated);
                IsPrimary = legacyCreated && currentCreated;
                if (!IsPrimary) return;
                try
                {
                    bool commandCreated;
                    commandEvent = new EventWaitHandle(false, EventResetMode.AutoReset,
                        commandEventName, out commandCreated);
                }
                catch (UnauthorizedAccessException)
                {
                }
                catch (SecurityException)
                {
                }
                catch (IOException)
                {
                }
                catch (WaitHandleCannotBeOpenedException)
                {
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal bool ContinueAsPrimary(SingleInstanceCommand command)
        {
            if (disposed) throw new ObjectDisposedException("SingleInstanceSession");
            return SingleInstanceCommandPath.ContinueAsPrimary(IsPrimary, command,
                delegate { NotifyExisting(commandEventName); });
        }

        internal IDisposable Listen(Action<SingleInstanceCommand> dispatch)
        {
            if (disposed) throw new ObjectDisposedException("SingleInstanceSession");
            if (!IsPrimary || commandEvent == null) return null;
            return new CommandListener(commandEvent, dispatch);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (commandEvent != null)
            {
                commandEvent.Dispose();
                commandEvent = null;
            }
            if (currentMutex != null)
            {
                currentMutex.Dispose();
                currentMutex = null;
            }
            if (legacyMutex != null)
            {
                legacyMutex.Dispose();
                legacyMutex = null;
            }
        }

        private static void NotifyExisting(string commandName)
        {
            for (int attempt = 0; attempt < 25; attempt++)
            {
                try
                {
                    using (EventWaitHandle command = EventWaitHandle.OpenExisting(commandName))
                    {
                        command.Set();
                        return;
                    }
                }
                catch (WaitHandleCannotBeOpenedException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                    return;
                }
                catch (SecurityException)
                {
                    return;
                }
                catch (IOException)
                {
                    return;
                }
                if (attempt < 24) Thread.Sleep(20);
            }
        }

        private sealed class CommandListener : IDisposable
        {
            private readonly Action<SingleInstanceCommand> dispatch;
            private RegisteredWaitHandle registered;
            private volatile bool disposed;

            internal CommandListener(EventWaitHandle command,
                Action<SingleInstanceCommand> commandDispatch)
            {
                if (commandDispatch == null)
                    throw new ArgumentNullException("commandDispatch");
                dispatch = commandDispatch;
                registered = ThreadPool.RegisterWaitForSingleObject(command, Received,
                    null, Timeout.Infinite, false);
            }

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                RegisteredWaitHandle current = registered;
                registered = null;
                if (current != null) current.Unregister(null);
            }

            private void Received(object state, bool timedOut)
            {
                if (!disposed && !timedOut)
                    dispatch(SingleInstanceCommand.Show);
            }
        }
    }
}
