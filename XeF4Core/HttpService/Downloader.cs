using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using XeF4Core.HttpService.DownloadSource;
using Tasks = System.Threading.Tasks;

namespace XeF4Core.HttpService;

/// <summary>
/// 下载器
/// </summary>
public class Downloader : IDisposable
{
    private readonly object Locker = new();
    private HttpClient? httpClient;
    private HttpClient HttpClient
    {
        get
        {
            if (httpClient is not null) return httpClient;
            lock (Locker)
            {
                return httpClient = GetHttpClient();
            }
        }
    }
    public int MaxConnectionsPerServer
    {
        get;
        init;
    } = 256;
    public bool AllowAutoRedirect
    {
        get;
        init;
    } = true;
    public TimeSpan SendTimeout
    {
        get;
        init;
    } = TimeSpan.FromSeconds(30);
    public TimeSpan ReceiveHeadersTimeout
    {
        get;
        init;
    } = TimeSpan.FromSeconds(30);
    public TimeSpan ReceiveDataTimeout
    {
        get;
        init;
    } = TimeSpan.FromMinutes(5);
    /// <summary>
    /// 请求使用的默认头
    /// </summary>
    public HttpRequestHeaders DefaultRequestHeaders
    {
        get => HttpClient.DefaultRequestHeaders;
    }
    public int DownloadThreadLimit
    {
        get;
        set;
    } = 64;
    public Downloader()
    { }
    private HttpClient GetHttpClient()
    {
        ThrowIfDisposed();
        var client = new HttpClient(GetWinHttpHandler())
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        client.DefaultRequestHeaders.Clear();
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "*/*");
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCLC#Edition.Downloader/1.0");
        client.DefaultRequestHeaders.ConnectionClose = false; // 保持长连接
        client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };
        return client;
    }
    private WinHttpHandler GetWinHttpHandler()
    {
        var handler = new WinHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.None,
            AutomaticRedirection = AllowAutoRedirect,
            MaxAutomaticRedirections = 50,
            MaxConnectionsPerServer = this.MaxConnectionsPerServer,
            SendTimeout = SendTimeout,
            ReceiveHeadersTimeout = ReceiveHeadersTimeout,
            ReceiveDataTimeout = ReceiveDataTimeout,
            SslProtocols = SslProtocols.Tls12,
            CheckCertificateRevocationList = false,
        };
        return handler;
    }
    private bool _disposed = false;
    /// 
    protected void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(GetType().FullName);
    }
    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        HttpClient.Dispose();
    }
    public async Task<Stream> SendRequest(HttpRequestMessage request, int TimeOut = 25000)
    {

        using var cts = new CancellationTokenSource(TimeOut);

        // 发送请求
        var response = await HttpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cts.Token).ConfigureAwait(false);

        try
        {
            response.EnsureSuccess();
            return await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }
    private const int DownloadingTaskLimit_DEFAULT = 3;
    private readonly object locker = new();
    private SemaphoreSlim DownloadingControl { get; } = new(DownloadingTaskLimit_DEFAULT);
    public int DownloadingTaskLimit
    {
        get;
        set
        {
            if (value <= 0) throw new ArgumentException(nameof(value));
            lock (locker)
            {
                var Sub = value - field;
                field = value;
                var n_Sub = Sub + __locked__Needing;
                if (n_Sub > 0)
                {
                    __locked__Needing = 0;
                    DownloadingControl.Release(n_Sub);
                }
                else
                {
                    __locked__Needing += Sub;
                }
            }
        }
    } = DownloadingTaskLimit_DEFAULT;
    private int __locked__Needing = 0;
    private Dictionary<DownloadManager, int> _threads { get; } = [];
    public int UsingThreads
    {
        get
        {
            int result = 0;
            lock (_threads)
                foreach (var i in _threads)
                    result += Math.Max(i.Value, 1);
            return result;
        }
    }
    public void Download(DownloadTask downloadTask)
    {
        _ = DownloadAsync(downloadTask);
    }
    private int Add_Limitation => (int)(DownloadThreadLimit * 0.9);
    public void Refresh()
    {
        lock (_threads)
        {
            if (WaitingCallBacks.Count <= 0) return;
            var uThreads = UsingThreads;
            int c = Add_Limitation - uThreads;
            while (c-- > 0 && WaitingCallBacks.Count > 0) try { WaitingCallBacks.Dequeue().Invoke(); } catch { }
        }
    }
    private void OnOneComplete(object sender, int e)
    {
        if (sender is not DownloadManager manager) return;
        lock (_threads)
        {
            if (_threads.ContainsKey(manager))
                _threads[manager] = e;
            else return;
        }
        Refresh();
    }
    private readonly Queue<Action> WaitingCallBacks = new();
    private async Task DownloadAsync(DownloadTask downloadTask)
    {
        if (__locked__Needing < 0)
            while (true)
            {
                lock (locker)
                {
                    if (__locked__Needing < 0) __locked__Needing++;
                    else break;
                }
                await DownloadingControl.WaitAsync();
            }
        await DownloadingControl.WaitAsync();
        DownloadManager? manager = null;
        try
        {
            var call = Task<DownloadManager>.OnAction(out var notify);
            lock (_threads)
                WaitingCallBacks.Enqueue(() =>
                {
                    var manager = new DownloadManager(downloadTask, this, OnOneComplete);
                    _threads.Add(manager, 0);
                    call.Invoke(manager);
                });
            Refresh();
            manager = await notify;
            await manager.MainTask;
        }
        finally
        {
            manager?.Dispose();
            if (manager is not null)
                lock (_threads)
                    _threads.Remove(manager);
            Refresh();
            if (__locked__Needing < 0)
                lock (locker)
                {
                    if (__locked__Needing < 0) __locked__Needing++;
                    else DownloadingControl.Release();
                }
            else DownloadingControl.Release();
        }
    }
    private interface IDownloaderThread
    {
        public Task Task { get; }
        public Chunk? GetSnapshot();
    }
    private class DownloadTaskInfomation(Source[] redicted)
    {
        public Source[] Url = redicted;
        public long Length = -1;
        public string? ETag = null;
    }
    private class DownloadManager : IDisposable, IHttpServiceProvider
    {
        public DownloadTaskInfomation Infomation { get; }
        private DownloadTask Task { get; }
        private DownloadTaskSettings Settings { get; }
        private Downloader Parent { get; }
        public Task<HttpResponseMessage> SendRequestAsync(HttpRequestMessage message, HttpCompletionOption option, CancellationToken token)
        {
            if (Settings.Headers is not null)
                message.Headers.AddHeaders(Settings.Headers);
            message.Headers.AddHeaders(DownloadTaskSettings.DefaultHeaders);
            //禁止压缩
            message.Headers.Remove("Accept-Encoding");
            message.Headers.TryAddWithoutValidation("Accept-Encoding", "identity");
            return Parent.HttpClient.SendAsync(message, option, token);
        }

        private Stream? Stream { get; set; }
        private struct WriteCommand
        {
            public long position;
            public int length;
            public byte[] data;
        }
        public DownloadManager(DownloadTask task, Downloader downloader, EventHandler<int> OnOneCompleteCallback)
        {
            OnOneComplete += OnOneCompleteCallback;
            Task = task;
            Settings = task.Settings;
            Parent = downloader;
            Infomation = new(task.Target.Urls);
            TokenSource = CancellationTokenSource.CreateLinkedTokenSource(task.CancellationTokenSource.Token);
            MainTask = StartDownload();
        }
        public event EventHandler<int>? OnOneComplete;
        public readonly Task MainTask;
        private SourceCollection Collection = null!;
        private async Task StartDownload()
        {
            await Tasks.Task.Yield();

            if (TokenSource.IsCancellationRequested)
            {
                return;
            }

            Console.WriteLine("下载开始");
            Collection = new(this, Infomation.Url);

            var Tsource = new TaskCompletionSource();
            EventHandler<Exception> del = (s, ex) => Tsource.SetException(ex);
            this.OnException += del;
            try
            {
                Console.WriteLine("尝试获取源......");
                var (Source, info) = await GetNextSource() ?? throw new NoSourceAvaliableException(Task);
                AddSource(Source);
                Console.WriteLine("获取到源");
                WriteTask = WriteToStreamAsync();
                Exception? ex = null;

                if (info.Length is null)
                    Infomation.Length = 0;
                else
                    Infomation.Length = (long)info.Length;
                if (Source.IsRangeSupported == true)
                {
                    if (info.Length is not null)
                        LeaveBytes = Infomation.Length;
                    LeaveChunkCount = Settings.DefaultChunks - 1;
                    Console.WriteLine($"分块可用，信息：\n{info}");
                    if (Tsource.Task.IsFaulted || Tsource.Task.IsCanceled)
                    {
                        try { if (WriteTask is not null) await WriteTask; } catch { }
                        return;
                    }
                    downloaders.Clear();
                    ChunkTask = new SubTask(downloaders, TokenSource.Token);
                    ex = await ChunkDownload(Tsource);
                    if (Tsource.Task.IsFaulted || Tsource.Task.IsCanceled)
                    {
                        try { await ChunkTask.Task; } catch { }
                        try { if (WriteTask is not null) await WriteTask; } catch { }
                        return;
                    }
                    if (ex is null)
                    {
                        Console.WriteLine("任务成功完成");
                        await Finally();
                        return;
                    }
                }
                try { await ChunkTask.Task; } catch { }

                if (Tsource.Task.IsFaulted || Tsource.Task.IsCanceled)
                {
                    try { if (WriteTask is not null) await WriteTask; } catch { }
                    return;
                }
                downloaders.Clear();
                Console.WriteLine($"分块不可用，信息：\n{info}");
                SingleTask = new SubTask(downloaders, TokenSource.Token);
                ex = await SingleDownload(Tsource);
                if (Tsource.Task.IsFaulted || Tsource.Task.IsCanceled)
                {
                    try { await SingleTask.Task; } catch { }
                    try { if (WriteTask is not null) await WriteTask; } catch { }
                    return;
                }
                if (ex is null)
                {
                    Console.WriteLine("任务成功完成");
                    await Finally();
                    return;
                }
                else
                    SetException(ex);

            }
            catch (Exception ex)
            {
                if (ex is NoSourceAvaliableException) Console.WriteLine("没有源可用");
                Console.WriteLine(ex);
                SetException(ex);
                try { if (ChunkTask is not null) await ChunkTask.Task; } catch { }
                try { if (SingleTask is not null) await SingleTask.Task; } catch { }
                try { if (WriteTask is not null) await WriteTask; } catch { }
                return;
            }
            finally
            {
                this.OnException -= del;
            }
        }
        private async Task<Exception?> SingleDownload(TaskCompletionSource completionSource)
        {
            Console.WriteLine("开始单线程下载");
            new SingleDownloader(this, SingleTask);
            try
            {
                Console.WriteLine("设置 GetProcess");
                Task.GetProcess = () =>
                {
                    return (double)SingleTask.DownloadedBytes / Infomation.Length;
                };
                Task.process = null;
                await await Tasks.Task.WhenAny(completionSource.Task, SingleTask.ExceptionTask);
            }
            catch (Exception ex)
            {
                return ex;
            }
            finally
            {
                Task.GetProcess = null;
            }
            Task.process = 1.0;
            return null;
        }
        private async Task Finally()
        {
            Finish();
            if (WriteTask is not null) await WriteTask;
            Task.completionSource.TrySetResult();
        }
        public async Task<Exception?> ChunkDownload(TaskCompletionSource completionSource)
        {
            Console.WriteLine("开始多线程下载");
            AddDownloader();
            EventHandler eventHandler = (s, e) => OnOneComplete?.Invoke(this, ChunkTask.Threads.Count);
            try
            {
                ChunkTask.OnOneComplete += eventHandler;
                Console.WriteLine("设置GetProcess");
                Task.GetProcess = () => (double)ChunkTask.DownloadedBytes / Infomation.Length;
                await await Tasks.Task.WhenAny(completionSource.Task, ChunkTask.ExceptionTask);
            }
            catch (Exception ex)
            {
                return ex;
            }
            finally
            {
                Task.GetProcess = null;
                ChunkTask.OnOneComplete -= eventHandler;
            }
            Task.process = 1.0;
            return null;
        }
        private SubTask ChunkTask = null!;
        private SubTask SingleTask = null!;
        public ChunkDownloader AddDownloader() => new ChunkDownloader(this, ChunkTask);

        private readonly List<IDownloaderThread> downloaders = [];
        private (Source, SourceInfo)? __cache;
        private async Task<(Source, SourceInfo)?> GetNextSource()
        {
            if (__cache is not null) return __cache;
            return await Collection.NextNetSource();
        }
        private async Task<(Source, SourceInfo)?> GetNextRangedSource()
        {
            if (__cache is not null) return null;
            var source = await Collection.NextNetSource();
            if (source is null) return null;
            var s = ((Source s, SourceInfo i))source;
            if (s.s.IsRangeSupported is true) return s;
            else
            {
                __cache = s;
                return null;
            }
        }
        private void AddSource(Source source)
        {
            lock (Sources)
            {
                Sources.Add((source, 1.0));
                sum_cache += 1.0;
            }
        }
        private void SubSource(Source source)
        {
            lock (Sources)
            {
                foreach ((Source s, double val) _s in Sources)
                {
                    var s = _s;
                    if (s.s == source)
                    {
                        var i = Sources.IndexOf(s);
                        sum_cache -= s.val * 0.2;
                        s.val *= 0.8;
                        Sources[i] = s;
                        return;
                    }
                }
            }
        }
        private void RemoveSource(Source source)
        {
            lock (Sources)
            {
                foreach ((Source s, double val) s in Sources)
                {
                    if (s.s == source)
                    {
                        sum_cache -= s.val;
                        Sources.Remove(s);
                        return;
                    }
                }
            }
        }
        private readonly List<(Source, double)> Sources = [];
        private double sum_cache = 0;

        public CancellationTokenSource TokenSource { get; }
        private readonly SemaphoreSlim semaphore = new(0);
        private Task? WriteTask;
        private Queue<WriteCommand?> WriteQueue = new();
        public void Write(byte[] bytes, int start, int length, long position)
        {
            try
            {
                // Console.WriteLine($"写入数据 {position},{length}");
                if (TokenSource.IsCancellationRequested) return;
                // Console.WriteLine($"任务未取消，继续");

                // Console.WriteLine($"租借临时数组");
                byte[] temp = ArrayPool<byte>.Shared.Rent(length);
                // Console.WriteLine($"复制临时数组");
                Buffer.BlockCopy(bytes, start, temp, 0, length);
                // Console.WriteLine($"等待修改锁");
                lock (WriteQueue)
                {
                    // Console.WriteLine($"进入锁");
                    if (TokenSource.IsCancellationRequested)
                    {
                        ArrayPool<byte>.Shared.Return(temp);
                        return;
                    }
                    WriteQueue.Enqueue(new() { position = position, data = temp, length = length });
                }
                semaphore.Release();
            }
            catch (Exception ex)
            {
                Console.WriteLine("在写入中出现异常");
                Console.WriteLine(ex);
            }
        }
        public void SetException(Exception exception)
        {
            Console.WriteLine("出现致命异常");
            Console.WriteLine(exception);
            Task.completionSource.TrySetException(exception);
            TokenSource?.Cancel();
            ReleaseQueue();
            OnException?.Invoke(this, exception);
        }
        private event EventHandler<Exception>? OnException;
        public void Finish()
        {
            lock (WriteQueue) WriteQueue.Enqueue(null);
            semaphore.Release();
        }
        private void ReleaseQueue()
        {
            lock (WriteQueue)
                while (true)
                {
                    if (WriteQueue.Count <= 0) return;
                    WriteCommand? command;
                    command = WriteQueue.Dequeue();
                    if (command is null) continue;
                    var write = (WriteCommand)command;
                    ArrayPool<byte>.Shared.Return(write.data);
                }
        }
        private async Task WriteToStreamAsync()
        {
            Console.WriteLine("开始写入......");
            int failureCount = 0;
            try
            {
                Stream = Task.Target.GetStream();
            }
            catch (Exception ex)
            {
                SetException(ex);
                return;
            }
            using var _ = this.Stream;
            while (true)
            {
                try
                {
                    await semaphore.WaitAsync(TokenSource.Token);
                }
                catch (OperationCanceledException) { return; }
                WriteCommand? command;
                lock (WriteQueue)
                    command = WriteQueue.Dequeue();
                if (command is null) return;
                var write = (WriteCommand)command;
                try
                {
                    // Console.WriteLine($"开始写入数据{write.position},{write.length}");
                    Stream.Seek(write.position, SeekOrigin.Begin);
                    await Stream.WriteAsync(write.data, 0, write.length, TokenSource.Token);
                    // Console.WriteLine($"写入数据成功");
                }
                catch (Exception ex)
                {
                    Console.WriteLine("写入出现异常");
                    Console.WriteLine(ex);
                    failureCount++;
                    if (failureCount <= 5)
                    {
                        Console.WriteLine($"连续重试第 {failureCount} 次");
                        lock (WriteQueue)
                            WriteQueue.Enqueue(command);
                        semaphore.Release();
                        continue;
                    }
                    Console.WriteLine("重试次数过多，写入失败");
                    ArrayPool<byte>.Shared.Return(write.data);
                    SetException(ex);
                    return;
                }
                failureCount = 0;
                ArrayPool<byte>.Shared.Return(write.data);
            }
        }
        public void Dispose()
        {
            TokenSource.Dispose();
        }
        private readonly object locker = new();
        private int LeaveChunkCount;
        private long LeaveBytes;
        public Chunk? GetChunk()
        {
            if (LeaveChunkCount <= 0) return null;
            lock (locker)
            {
                if (LeaveChunkCount <= 0) return null;
                long BytesCount = LeaveBytes / LeaveChunkCount + (LeaveBytes % LeaveChunkCount > 0 ? 1 : 0);
                LeaveChunkCount--;
                long start = Infomation.Length - LeaveBytes;
                LeaveBytes -= BytesCount;
                long end = Infomation.Length - LeaveBytes;
                return new Chunk(this, start, end);
            }
        }
        public Chunk? AddChunk()
        {
            if (LeaveChunkCount <= 0) return null;
            lock (locker)
            {
                if (LeaveChunkCount <= 0) return null;
                LeaveChunkCount++;
                return GetChunk();
            }
        }
        public async Task<Source?> GetSource()
        {
            double sum = 0.0;
            var _t = __Addtask;
            if (_t is not null) await _t;
            lock (Sources)
            {
                foreach (var (_, val) in Sources)
                    sum += val;
                var random = Random.Shared.NextDouble() * sum;
                foreach (var (Source, val) in Sources)
                {
                    if (random <= val) return Source;
                    random -= val;
                }
                return null;
            }
        }
        private Task? __Addtask;
        private readonly object _addtask_locker = new();
        private void TryAddNextRangedSource()
        {
            static async Task AddNext(DownloadManager This)
            {
                var s = await This.GetNextRangedSource();
                if (s is null) return;
                var (source, info) = ((Source, SourceInfo))s;
                if ((This.Infomation.ETag is null || info.ETag is null || This.Infomation.ETag == info.ETag) &&
                    This.Infomation.Length == info.Length)
                    This.AddSource(source);
                lock (This._addtask_locker)
                    This.__Addtask = null;
            }
            if (this.__Addtask is not null) return;
            lock (this._addtask_locker)
            {
                if (this.__Addtask is not null) return;
                __Addtask = AddNext(this);
            }
        }
        public void ReportSourceRequestLE(Source source)
        {
            lock (Sources)
            {
                SubSource(source);
                if (sum_cache < 1)
                    TryAddNextRangedSource();
            }
        }
        public void ReportSourceNotAvalid(Source source)
        {

            lock (Sources)
            {
                RemoveSource(source);
                if (sum_cache < 1)
                    TryAddNextRangedSource();
            }
        }
        public async ValueTask ReportBytesReceived(long bytes)
        {
            
        }
    }
    private struct Chunk : IDisposable
    {
        public long Start;
        public long End;
        private long Position;
        public readonly long Pos => Position + bufferindex;
        public readonly long DownloadedBytes => Position - Start;
        public DownloadManager Manager;
        private readonly byte[] buffer;
        private const int bufferLenth = 1 << 20;
        private int bufferindex = 0;
        public Chunk(DownloadManager manager, long start, long end)
        {
            Manager = manager;
            Start = start;
            Position = start;
            End = end;
            buffer = ArrayPool<byte>.Shared.Rent(bufferLenth);
        }
        public void Reset()
        {
            Position = Start;
            bufferindex = 0;
        }
        public void Write(byte[] data, int start, int lenth)
        {
            while (bufferindex + lenth >= bufferLenth)
            {
                int leave = bufferLenth - bufferindex;
                Buffer.BlockCopy(data, start, buffer, bufferindex, leave);
                lenth -= leave;
                start += leave;
                bufferindex = 0;
                Manager.Write(buffer, 0, bufferLenth, Position);
                Position += bufferLenth;
            }
            if (lenth <= 0) return;
            Buffer.BlockCopy(data, start, buffer, bufferindex, lenth);
            bufferindex += lenth;
        }
        public void Dispose()
        {
            if (bufferindex > 0)
            {
                Manager.Write(buffer, 0, bufferindex, Position);
                Position += bufferindex;
            }
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
    private class SubTask
    {
        public event EventHandler? OnOneComplete;
        private readonly TaskCompletionSource TaskSource = new();
        private readonly TaskCompletionSource ExceptionSource = new();
        public Task Task => TaskSource.Task;
        public Task ExceptionTask => ExceptionSource.Task;
        public List<IDownloaderThread> Threads { get; }
        private readonly CancellationTokenSource tokenSource;
        public CancellationToken CancellationToken => tokenSource.Token;
        public SubTask(List<IDownloaderThread> threads, CancellationToken token)
        {
            Threads = threads;
            tokenSource = CancellationTokenSource.CreateLinkedTokenSource(token);
            var registration = CancellationToken.Register(() => this.ExceptionSource.TrySetCanceled());
            ExceptionSource.Task.ContinueWith(_ =>
            {
                registration.Dispose();
                lock (threads) if (threads.Count <= 0) TaskSource.TrySetResult();
            }, TaskContinuationOptions.ExecuteSynchronously);
            TaskSource.Task.ContinueWith(_ => tokenSource.Dispose(), TaskContinuationOptions.ExecuteSynchronously);
        }
        public void SetException(Exception exception)
        {
            try { tokenSource.Cancel(); } catch { }
            ExceptionSource.TrySetException(exception);
        }
        public void Register(IDownloaderThread thread)
        {
            if (tokenSource.IsCancellationRequested) throw new InvalidOperationException();
            lock (Threads)
            {
                if (TaskSource.Task.IsCompleted) throw new InvalidOperationException();
                Threads.Add(thread);
            }
        }
        public void Finish(IDownloaderThread thread)
        {
            lock (Threads)
            {
                Threads.Remove(thread);
                if (Threads.Count <= 0)
                {
                    TaskSource.TrySetResult();
                    ExceptionSource.TrySetResult();
                }
            }
            OnOneComplete?.Invoke(this, EventArgs.Empty);
        }
        private long FinishedBytes = 0;
        public void Finish(Chunk chunk, Action action)
        {
            lock (Threads)
            {
                FinishedBytes += chunk.End - chunk.Start;
                action.Invoke();
                Console.WriteLine($"块更新，进度提升：{chunk.End - chunk.Start}");
            }
        }
        public long DownloadedBytes
        {
            get
            {
                lock (Threads)
                {
                    long b = FinishedBytes;
                    Console.WriteLine($"块统计，共{Threads.Count}块");
                    foreach (var i in Threads)
                    {
                        var c = i.GetSnapshot();
                        Console.WriteLine($"块统计，{i.GetHashCode()}:{c is null}");
                        if (c is null) continue;
                        b += ((Chunk)c).DownloadedBytes;
                        Console.WriteLine($"块统计，进度累加：{b}");
                    }
                    return b;
                }
            }
        }
    }
    private class SingleDownloader : IDownloaderThread
    {
        private readonly DownloadManager Manager;
        public Task Task { get; }
        private readonly SubTask subTask;
        private Func<Chunk>? _getSnapshot;
        public Chunk? GetSnapshot() => _getSnapshot?.Invoke();
        public SingleDownloader(DownloadManager manager, SubTask sub)
        {
            Manager = manager;
            subTask = sub;
            Task = Download();
        }
        private async Task Download()
        {
            Console.WriteLine("释放所有权");
            await Tasks.Task.Yield();
            subTask.Register(this);
            try
            {
                Console.WriteLine($"单线程已开始");
                var Token = subTask.CancellationToken;
                using var Chunk = new Chunk(Manager, 0, Manager.Infomation.Length);
                _getSnapshot = () => Chunk;
                try
                {
                    while (true)
                    {
                        Console.WriteLine($"尝试获取源......");
                        var sor = await Manager.GetSource();
                        if (sor is null)
                        {
                            Console.WriteLine($"未能获取到可用源");
                            subTask.SetException(new NoSourceAvaliableException());
                            return;
                        }
                        Console.WriteLine($"获取到源");
                        try
                        {
                            Token.ThrowIfCancellationRequested();
                            Console.WriteLine($"发起请求");
                            await using var response = await sor.RequestAsync(null, null, Manager, Token);
                            int bytesRead;
                            Console.WriteLine($"开始写入");
                            const int bufferLenth = 8192;
                            byte[] buffer = ArrayPool<byte>.Shared.Rent(bufferLenth);
                            try
                            {
                                while ((bytesRead = await response.ReadAsync(buffer, 0, bufferLenth, Token)) > 0)
                                {
                                    Chunk.Write(buffer, 0, bytesRead);
                                    Token.ThrowIfCancellationRequested();
                                    await Manager.ReportBytesReceived(bytesRead);
                                }
                            }
                            finally
                            {
                                ArrayPool<byte>.Shared.Return(buffer);
                            }
                            subTask.Finish(Chunk, () => _getSnapshot = null);
                            Console.WriteLine($"写入任务完成");
                        }
                        catch (MyHttpRequestException ex)
                        {
                            Console.WriteLine($"遇到请求异常");
                            Console.WriteLine($"{ex}");
                            Manager.ReportSourceNotAvalid(sor);
                            continue;
                        }
                        break;
                    }
                }
                finally
                {
                    _getSnapshot = null;
                }
            }
            finally
            {
                subTask.Finish(this);
            }
        }
    }
    private class ChunkDownloader : IDownloaderThread
    {
        private readonly DownloadManager Manager;
        private readonly SubTask subTask;
        public Task Task { get; }
        private Func<Chunk>? _getSnapshot;
        public Chunk? GetSnapshot() => _getSnapshot?.Invoke();
        public ChunkDownloader(DownloadManager manager, SubTask sub)
        {
            Manager = manager;
            subTask = sub;
            Task = Download();
        }
        private async Task Download()
        {
            await Tasks.Task.Yield();
            subTask.Register(this);
            try
            {
                Console.WriteLine($"线程已开始：{this.GetHashCode()}");
                var Token = subTask.CancellationToken;
                int _c = 0;
                while (true)
                {
                    Token.ThrowIfCancellationRequested();
                    Console.WriteLine($"[{GetHashCode()}] 尝试领取分块");
                    var chunk = (_c++ == 0) ? Manager.AddChunk() : Manager.GetChunk();
                    if (chunk is null)
                    {
                        Console.WriteLine($"[{GetHashCode()}] 没有分块可领取，任务已完成");
                        break;
                    }
                    using var Chunk = (Chunk)chunk;
                    _getSnapshot = () => Chunk;
                    Console.WriteLine($"[{GetHashCode()}] 领取分块 {Chunk.Start}-{Chunk.End}");
                    try
                    {
                        while (true)
                        {
                            Token.ThrowIfCancellationRequested();
                            Console.WriteLine($"[{GetHashCode()}] 尝试获取源......");
                            var sor = await Manager.GetSource();
                            Token.ThrowIfCancellationRequested();
                            if (sor is null)
                            {
                                Console.WriteLine($"[{GetHashCode()}] 未能获取到可用源");
                                subTask.SetException(new NoSourceAvaliableException());
                                return;
                            }
                            Console.WriteLine($"[{GetHashCode()}] 获取到源");
                            // request = sor.GetRequestMessage();
                            try
                            {
                                Console.WriteLine($"[{GetHashCode()}] 发起请求");
                                await using var response = await sor.RequestAsync(Chunk.Start, Chunk.End, Manager, Token);
                                Token.ThrowIfCancellationRequested();
                                if (response.Length != Chunk.End - Chunk.Start) throw new MyHttpRequestException("服务器返回了错误数据");
                                Console.WriteLine($"[{GetHashCode()}] 数据长度匹配");
                                int bytesRead;
                                Console.WriteLine($"[{GetHashCode()}] 开始写入");
                                const int bufferLenth = 8192;
                                byte[] buffer = ArrayPool<byte>.Shared.Rent(bufferLenth);
                                try
                                {
                                    while ((bytesRead = await response.ReadAsync(buffer, 0, bufferLenth, Token)) > 0)
                                    {
                                        Chunk.Write(buffer, 0, bytesRead);
                                        Token.ThrowIfCancellationRequested();
                                        await Manager.ReportBytesReceived(bytesRead);
                                    }
                                }
                                finally
                                {
                                    ArrayPool<byte>.Shared.Return(buffer);
                                }
                                subTask.Finish(Chunk, () => _getSnapshot = null);
                                Console.WriteLine($"[{GetHashCode()}] 写入任务完成");
                            }
                            catch (MyHttpRequestException ex)
                            {
                                Console.WriteLine($"[{GetHashCode()}] 遇到请求异常");
                                Console.WriteLine($"[{GetHashCode()}] {ex}");
                                continue;//此处需要进行异常修复
                            }
                            break;
                        }
                    }
                    finally
                    {
                        _getSnapshot = null;
                    }
                }
            }
            finally
            {
                subTask.Finish(this);
            }
        }
    }
}