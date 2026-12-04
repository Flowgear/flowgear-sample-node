namespace AcmeCrm.Tests;

/// <summary>
/// An input stream that records whether its enumerator was disposed, to prove the Node releases its input.
/// </summary>
internal sealed class TrackingAsyncEnumerable<T>(IEnumerable<T> items) : IAsyncEnumerable<T>
{
    /// <summary>Whether the enumerator handed out has been disposed.</summary>
    public bool Disposed { get; private set; }

    /// <inheritdoc />
    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
        new Enumerator(this, items.GetEnumerator(), cancellationToken);

    /// <summary>
    /// Walks the items and reports disposal to its owner.
    /// </summary>
    private sealed class Enumerator(TrackingAsyncEnumerable<T> owner, IEnumerator<T> inner, CancellationToken cancellationToken)
        : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;

        public ValueTask<bool> MoveNextAsync()
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(inner.MoveNext());
        }

        public ValueTask DisposeAsync()
        {
            inner.Dispose();
            owner.Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
