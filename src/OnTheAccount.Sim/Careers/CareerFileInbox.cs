using System.IO.Pipes;
using System.Text;

namespace OnTheAccount.Sim;

/// <summary>Passes one local career path to an existing game. Only the current user may connect.</summary>
public sealed class CareerFileInbox(string name)
{
    private const int MaxPathBytes = 32768;

    public static bool CanForward(string path) => Path.IsPathFullyQualified(path) && !path.Contains('\0') &&
        Path.GetExtension(path).Equals(".career", StringComparison.OrdinalIgnoreCase) && File.Exists(path);

    public async Task<string?> Receive(CancellationToken stop)
    {
        using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await server.WaitForConnectionAsync(stop).ConfigureAwait(false);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            var size = new byte[4];
            await server.ReadExactlyAsync(size, timeout.Token).ConfigureAwait(false);
            var length = BitConverter.ToInt32(size);
            if (length is <= 0 or > MaxPathBytes) return null;
            var bytes = new byte[length];
            await server.ReadExactlyAsync(bytes, timeout.Token).ConfigureAwait(false);
            var path = Encoding.UTF8.GetString(bytes);
            if (!CanForward(path)) return null;
            await server.WriteAsync(new byte[] { 1 }, timeout.Token).ConfigureAwait(false);
            return path;
        }
        catch (IOException) { return null; }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { return null; }
    }

    public async Task<bool> ForwardAsync(string path, CancellationToken stop = default)
    {
        try
        {
            path = Path.GetFullPath(path);
            if (!CanForward(path)) return false;
            var bytes = Encoding.UTF8.GetBytes(path);
            if (bytes.Length > MaxPathBytes) return false;

            using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await client.ConnectAsync(400, stop).ConfigureAwait(false);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            await client.WriteAsync(BitConverter.GetBytes(bytes.Length), timeout.Token).ConfigureAwait(false);
            await client.WriteAsync(bytes, timeout.Token).ConfigureAwait(false);
            var ack = new byte[1];
            await client.ReadExactlyAsync(ack, timeout.Token).ConfigureAwait(false);
            return ack[0] == 1;
        }
        catch (Exception error) when (error is IOException or TimeoutException or OperationCanceledException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }
}
