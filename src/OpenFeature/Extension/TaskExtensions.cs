namespace OpenFeature.Extension;

internal static class TaskExtensions
{
    /// <summary>
    /// Waits for the task to complete, but no longer than until the token is canceled. The task itself is not canceled.
    /// Same as Task.WaitAsync(CancellationToken), which .NET Framework and .NET Standard do not have.
    /// </summary>
    /// <param name="task">The task to wait for</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> that ends the wait.</param>
    /// <exception cref="OperationCanceledException">The token was canceled before the task completed</exception>
    public static async Task WaitWithCancellationAsync(this Task task, CancellationToken cancellationToken)
    {
        var canceled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (cancellationToken.Register(() => canceled.TrySetCanceled(cancellationToken)))
        {
            var completed = await Task.WhenAny(task, canceled.Task).ConfigureAwait(false);
            await completed.ConfigureAwait(false);
        }
    }
}
