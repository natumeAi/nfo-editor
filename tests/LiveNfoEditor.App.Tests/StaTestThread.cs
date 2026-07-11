using System.Windows.Threading;

namespace LiveNfoEditor.App.Tests;

internal static class StaTestThread
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    public static Task RunAsync(Action testBody)
    {
        ArgumentNullException.ThrowIfNull(testBody);

        return RunAsync(
            () =>
            {
                testBody();
                return Task.CompletedTask;
            });
    }

    public static Task RunAsync(Func<Task> testBody)
    {
        return RunAsync(testBody, DefaultTimeout);
    }

    internal static async Task RunAsync(
        Func<Task> testBody,
        TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(testBody);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            timeout,
            TimeSpan.Zero);

        var completion = new TaskCompletionSource<object?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var dispatcherReady = new TaskCompletionSource<Dispatcher>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var threadExited = new TaskCompletionSource<object?>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var thread = new Thread(
            () => RunDispatcher(
                testBody,
                completion,
                dispatcherReady,
                threadExited))
        {
            IsBackground = true,
            Name = "LiveNfoEditor WPF test thread",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        try
        {
            await completion.Task.WaitAsync(timeout).ConfigureAwait(false);
        }
        finally
        {
            if (dispatcherReady.Task.IsCompletedSuccessfully)
            {
                Dispatcher dispatcher = await dispatcherReady.Task.ConfigureAwait(false);
                dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
            }

            await threadExited.Task.WaitAsync(timeout).ConfigureAwait(false);
        }
    }

    private static void RunDispatcher(
        Func<Task> testBody,
        TaskCompletionSource<object?> completion,
        TaskCompletionSource<Dispatcher> dispatcherReady,
        TaskCompletionSource<object?> threadExited)
    {
        try
        {
            Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherSynchronizationContext(dispatcher));
            dispatcherReady.TrySetResult(dispatcher);

            Task testTask = dispatcher.InvokeAsync(testBody).Task.Unwrap();
            _ = testTask.ContinueWith(
                completedTask => CompleteTest(
                    completedTask,
                    completion,
                    dispatcher),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);

            Dispatcher.Run();
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
        finally
        {
            threadExited.TrySetResult(null);
        }
    }

    private static void CompleteTest(
        Task testTask,
        TaskCompletionSource<object?> completion,
        Dispatcher dispatcher)
    {
        if (testTask.IsCanceled)
        {
            completion.TrySetCanceled();
        }
        else if (testTask.Exception is { } exception)
        {
            completion.TrySetException(exception.InnerExceptions);
        }
        else
        {
            completion.TrySetResult(null);
        }

        dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
    }
}
