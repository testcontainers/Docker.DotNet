namespace Docker.DotNet.Ssh;

// Like the Docker CLI, this stream runs `docker system dial-stdio` on the remote
// host. The command connects its standard input and output to the Docker Engine.
internal sealed class DockerSshStream : WriteClosableStream
{
    private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(3);

#if NETSTANDARD2_0
    private static readonly object ConsoleInputEncodingLock = new object();
#endif

    private readonly TaskCompletionSource<int> _exitCode = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly Process _process = new Process();

    private readonly Stream _stdin;

    private readonly Stream _stdout;

    private readonly Task<string> _stderr;

    private int _disposed;

    public DockerSshStream(string clientPath, string arguments)
    {
        _process.StartInfo = new ProcessStartInfo(clientPath, arguments)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        _process.EnableRaisingEvents = true;
        _process.Exited += (_, _) => _exitCode.TrySetResult(_process.ExitCode);

        try
        {
            StartProcess();
        }
        catch (Win32Exception e)
        {
            _process.Dispose();
            throw new HttpRequestException($"The SSH client '{clientPath}' failed to start.", e);
        }

        _stdin = _process.StandardInput.BaseStream;
        _stdout = _process.StandardOutput.BaseStream;
        _stderr = _process.StandardError.ReadToEndAsync();
    }

    public override bool CanRead
        => true;

    public override bool CanSeek
        => false;

    public override bool CanWrite
        => true;

    public override bool CanCloseWrite
        => true;

    public override long Length
        => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    // Starting a process by its name also searches the current directory, which may
    // contain an untrusted file. Only search the absolute directories in PATH.
    public static string FindClient()
    {
        var fileName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "ssh.exe" : "ssh";

        var searchPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        var directoryPaths = searchPath.Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries);

        // On .NET Framework, Path.IsPathRooted throws if an entry contains invalid
        // characters. File.Exists returns false instead, so check it first.
        return directoryPaths
            .Select(directoryPath => directoryPath + Path.DirectorySeparatorChar + fileName)
            .FirstOrDefault(filePath => File.Exists(filePath) && Path.IsPathRooted(filePath))
            ?? throw new HttpRequestException("The SSH client was not found. Install 'ssh' or add its directory to 'PATH'.");
    }

    public override void Flush()
        => _stdin.Flush();

    public override Task FlushAsync(CancellationToken cancellationToken)
        => _stdin.FlushAsync(cancellationToken);

    public override int Read(byte[] buffer, int offset, int count)
        => ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        using var registration = KillOnCancellation(cancellationToken);

        var readBytesCount = await _stdout.ReadAsync(buffer, offset, count, cancellationToken)
            .ConfigureAwait(false);

        if (readBytesCount == 0 && count > 0)
        {
            await ThrowIfFailedAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        return readBytesCount;
    }

    public override long Seek(long offset, SeekOrigin origin)
        => throw new NotSupportedException();

    public override void SetLength(long value)
        => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count)
        => WriteAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();

    public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        using var registration = KillOnCancellation(cancellationToken);

        try
        {
            await _stdin.WriteAsync(buffer, offset, count, cancellationToken)
                .ConfigureAwait(false);

            // The standard input is buffered on Windows.
            await _stdin.FlushAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The SSH client closed its standard input. Prefer its error message.
            await ThrowIfFailedAsync(cancellationToken)
                .ConfigureAwait(false);

            throw;
        }
    }

    public override void CloseWrite()
        => _stdin.Dispose();

    protected override void Dispose(bool disposing)
    {
        if (disposing && Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            try
            {
                _stdin.Dispose();
            }
            catch (IOException)
            {
                // On Windows, disposing flushes buffered data again, which fails
                // if the SSH client has already exited.
            }

            _stdout.Dispose();
            _ = ExitAsync();
        }

        base.Dispose(disposing);
    }

    private void StartProcess()
    {
#if NETSTANDARD2_0
        // .NET Framework writes the byte order mark of the console input encoding
        // to the standard input, which corrupts the HTTP request. Use an encoding
        // without a byte order mark while the process starts.
        lock (ConsoleInputEncodingLock)
        {
            var inputEncoding = Console.InputEncoding;

            if (inputEncoding.GetPreamble().Length > 0)
            {
                // Keep UTF-16, because switching to UTF-8 changes
                // the console code page.
                Console.InputEncoding = inputEncoding is UnicodeEncoding ? new UnicodeEncoding(false, false) : new UTF8Encoding(false);

                try
                {
                    _process.Start();
                    return;
                }
                finally
                {
                    Console.InputEncoding = inputEncoding;
                }
            }
        }
#endif
        _process.Start();
    }

    private async Task ExitAsync()
    {
        // Closing the standard streams ends the SSH client. Do not kill it right
        // away, because it may share its connection with others (ControlMaster).
        var completedTask = await Task.WhenAny(_exitCode.Task, Task.Delay(ExitTimeout))
            .ConfigureAwait(false);

        if (completedTask != _exitCode.Task)
        {
            Kill();
        }

        await _exitCode.Task
            .ConfigureAwait(false);

        await WaitForStderrAsync()
            .ConfigureAwait(false);

        // Disposing the process does not dispose a standard stream that was accessed.
        _process.StandardError.Dispose();
        _process.Dispose();
    }

    private async Task ThrowIfFailedAsync(CancellationToken cancellationToken)
    {
        using var registration = cancellationToken.Register(Kill);

        var exitCode = await _exitCode.Task
            .ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        if (exitCode != 0)
        {
            await WaitForStderrAsync()
                .ConfigureAwait(false);

            var stderr = _stderr.Status == TaskStatus.RanToCompletion ? _stderr.Result : string.Empty;

            throw new IOException($"The SSH client exited with code '{exitCode}': '{stderr.Trim()}'.");
        }
    }

    // A background process of the SSH client (ControlPersist) may inherit the
    // standard error and keep it open, so do not wait for it indefinitely.
    private Task WaitForStderrAsync()
        => Task.WhenAny(_stderr, Task.Delay(ExitTimeout));

    private CancellationTokenRegistration KillOnCancellation(CancellationToken cancellationToken)
    {
        // The standard streams can be synchronous on Windows. A pending operation then
        // ignores the cancellation token and only completes when the SSH client exits.
        return RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? cancellationToken.Register(Kill) : default;
    }

    private void Kill()
    {
        try
        {
            _process.Kill();
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception)
        {
            // The SSH client has already exited.
        }
    }
}