using System.Text.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using XeF4Core.Loader;

namespace XeF4Core.MinecraftCore;



/// <summary>
/// Minecraft实例
/// </summary>
public class Minecraft : IDisposable
{
    /// <summary>
    /// 用于进行文件下载的默认下载器。
    /// </summary>
    public static Downloader? DefaultDownloader;

    #region 实例成员
    private bool _disposed = false;
    private void ThrowIfNotAvailable()
    {
        if (_disposed) throw new ObjectDisposedException(GetType().FullName);
        if (!IsAvailable) throw new InvalidOperationException("实例不可用！");
    }
    /// <summary>
    /// 版本名称
    /// </summary>
    public string VersionName
    {
        get
        {
            ThrowIfNotAvailable();
            return MinecraftJson.Id ?? Path.GetFileNameWithoutExtension(JsonPath.Name);
        }
        set
        {
            ThrowIfNotAvailable();
            MinecraftJson.Id = value;
            ChangeJson();
        }
    }
    /// <summary>
    /// Json文件路径
    /// </summary>
    public FileInfo JsonPath { get; private set; }
    /// <summary>
    /// Jar文件路径
    /// </summary>
    public FileInfo CorePath { get; private set; }
    /// <summary>
    /// 公共库路径，用于存储全局字典
    /// </summary>
    public DirectoryInfo PublicPath { get; set; }
    /// <summary>
    /// 私有库文件路径，用于调整版本隔离
    /// </summary>
    public DirectoryInfo PrivatePath { get; set; }
    /// <summary>
    /// 游戏版本文件夹
    /// </summary>
    public DirectoryInfo VersionPath { get; private set; }
    /// <summary>
    /// 版本Json信息
    /// </summary>
    public MinecraftJsonInfomation MinecraftJson
    {
        get
        {
            ThrowIfNotAvailable();
            if (_LastJsonChanged != JsonPath.LastWriteTime) RefreshJson();
            return _Json;
        }
    }
    private void ChangeJson()
    {
        File.WriteAllText(JsonPath.FullName, JsonSerializer.Serialize(MinecraftJson, JsonExtensions.MyJsonOptions));
        _LastJsonChanged = JsonPath.LastWriteTime;
    }
    private void RefreshJson()
    {
        using FileStream file = JsonPath.OpenRead();
        var json = JsonSerializer.Deserialize<MinecraftJsonInfomation>(file) ?? throw new JsonException($"无法解析位于 {JsonPath.FullName} 的Json！");
        _Json = json;
    }
    private MinecraftJsonInfomation _Json;
    private DateTime _LastJsonChanged;
    /// <summary>
    /// 游戏启动所需的Java
    /// </summary>
    public Java? Java { get; set; }
    /// <summary>
    /// 游戏版本
    /// </summary>
    public string Version { get => MinecraftJson.ClientVersion ?? MinecraftJson.Id ?? throw new JsonException($"无法解析位于 {JsonPath.FullName} 的Json！"); }
    /// <summary>
    /// 游戏发布号
    /// </summary>
    public BuildType BuildType { get; private set; }
    /// <summary>
    /// 返回该实例是否可用
    /// </summary>
    /// <returns></returns>
    public bool IsAvailable => JsonPath.Exists && Path.GetExtension(JsonPath.Name) is ".json" && !_disposed && Minecrafts.ContainsValue(this);
    private Minecraft(FileInfo jsonPath, string fullPath)
    {
        Minecrafts.Add(fullPath, this);
        VersionPath = jsonPath.Directory;
        JsonPath = jsonPath;
        CorePath = new FileInfo(Path.Combine(jsonPath.DirectoryName, Path.GetFileNameWithoutExtension(jsonPath.Name) + ".jar"));
        RefreshJson();
        if (MinecraftJson.ClientVersion is null)
        {
            MinecraftJson.ClientVersion = MinecraftJson.Id;
            ChangeJson();
        }
        _ = VersionName ?? throw new JsonException($"无法解析位于 {JsonPath.FullName} 的Json！");
        _ = _Json ?? throw new JsonException($"无法解析位于 {JsonPath.FullName} 的Json！");
        PublicPath = jsonPath.Directory;
        PrivatePath = jsonPath.Directory;
        BuildType = MinecraftJson.Type switch
        {
            "release" => BuildType.Release,
            "snapshot" => BuildType.Snapshot,
            "old_alpha" => BuildType.Alpha,
            "old_beta" => BuildType.Beta,
            _ => BuildType.Release
        };

    }
    private static Dictionary<string, Minecraft> Minecrafts = new();
    /// <summary>
    /// 销毁该Minecraft对象。
    /// </summary>
    public void Dispose()
    {
        Minecrafts.Remove(JsonPath.FullName);
        _disposed = true;
    }

    /// <summary>
    /// 创建<see cref="XeF4Core.MinecraftCore.MinecraftRunner"/>
    /// </summary>
    /// <returns></returns>
    public MinecraftRunner CreateRunner()
    {
        ThrowIfNotAvailable();
        return MinecraftRunner.CreateRunner(this);
    }

    /// <summary>
    /// 判断一个版本是否是愚人节版本
    /// </summary>
    /// <returns></returns>
    public bool IsAprilFool() => IsAprilFool(this);
    /// <summary>
    /// 文件校验补全任务
    /// </summary>
    public LoaderBase? FileCheckTask { get; private set; }

    /// <summary>
    /// 进行文件校验补全
    /// </summary>
    /// <returns></returns>
    /// <exception cref="JsonException"></exception>
    public LoaderBase FileChecks() => FileChecks(DefaultDownloader ?? throw new NullReferenceException("请使用FileChecks(Downloader)函数"));
    
    /// <summary>
    /// 进行文件校验补全
    /// </summary>
    /// <returns></returns>
    /// <exception cref="JsonException"></exception>
    public LoaderBase FileChecks(Downloader downloader)
    {
        ThrowIfNotAvailable();
        var Task = FileCheckTask;
        if (Task is not null && Task.State is LoaderState.Running) return Task;
        List<(string Url, string Path)> tasks = [];
        if (MinecraftJson.Downloads?.Client is not null)
        {
            Artifact client = MinecraftJson.Downloads.Client;
            string Sha1 = client.Sha1 ?? throw new JsonException("读取Json失败！");
            string url = client.Url ?? throw new JsonException("读取Json失败！");
            if (!CorePath.Exists || Minecraft.ComputeFileSha1(CorePath) != Sha1)
            {
                CorePath.Delete();
                Core.Log($"开始下载游戏本体：{url} => {CorePath.FullName}");
                tasks.Add((url, CorePath.FullName));
            }
        }
        if (MinecraftJson.Libraries is not null)
            foreach (var lib in MinecraftJson.Libraries)
            {
                if (lib == null) continue;
                if (!Rule.IsRulesEnable(lib.Rules)) continue;
                string LocalPath = GetLocalLibraryPath(lib, PublicPath.FullName);
                if (!Directory.Exists(Path.GetDirectoryName(LocalPath))) Directory.CreateDirectory(Path.GetDirectoryName(LocalPath));
                //检查
                bool needsDownload = !File.Exists(LocalPath);
                if (!needsDownload && lib.Downloads?.Artifact?.Sha1 != null)
                {
                    try
                    {
                        string actualSha1 = ComputeFileSha1(LocalPath);
                        needsDownload = actualSha1 != lib.Downloads.Artifact.Sha1;
                    }
                    catch
                    {
                        needsDownload = true; // 读不了就当需要重下
                    }

                }
                if (needsDownload)
                {
                    if (File.Exists(LocalPath))
                        File.Delete(LocalPath);
                    //不给我下就跳过
                    if (lib.Downloads?.Artifact?.Url is not null)
                    {
                        tasks.Add((lib.Downloads.Artifact.Url, LocalPath));
                    }
                }
            }
        FileCheckTask = new LoaderDownload(downloader, "下载原版支持库文件", tasks);
        async void After()
        {
            if (FileCheckTask is null) return;
            await FileCheckTask;
            if (FileCheckTask.State is LoaderState.Completed) FileCheckTask = null;
        }
        After();
        return FileCheckTask;
    }
    /// <summary>
    /// 资源校验补全任务
    /// </summary>
    public LoaderBase? AssetsCheckTask { get; private set; }
    /// <summary>
    /// 进行资源文件补全
    /// </summary>
    /// <returns></returns>
    /// <exception cref="NullReferenceException"></exception>
    public LoaderBase AssetsChecks() => AssetsChecks(DefaultDownloader ?? throw new NullReferenceException("请使用AssetsChecks(Downloader)函数"));
    /// <summary>
    /// 进行资源文件补全
    /// </summary>
    /// <param name="downloader"></param>
    /// <returns></returns>
    /// <exception cref="JsonException"></exception>
    public LoaderBase AssetsChecks(Downloader downloader)
    {
        ThrowIfNotAvailable();
        LoaderCollection assetsCheck = new("下载原版资源文件");
        if (MinecraftJson.AssetIndex is not null)
        {
            //1、解析映射
            AssetIndex assetIndex = MinecraftJson.AssetIndex; // 来自 version.json
            string? indexUrl = assetIndex.Url;
            string? indexSha1 = assetIndex.Sha1;

            string indexPath = Path.Combine(PublicPath.FullName, "assets", "indexes", $"{assetIndex.Id}.json");
            Core.Log($"开始下载资源索引文件：{indexUrl} => {indexPath}");
            LoaderDownload task = null;
            if (indexPath is not null&& indexUrl is not null&&(!File.Exists(indexPath) || Minecraft.ComputeFileSha1(indexPath) != indexSha1))
            {
                task = new LoaderDownload(downloader, "下载资源索引文件", [(indexUrl, indexPath)]);
                assetsCheck.AddTask(task);
                assetsCheck.SetProcessWeight(task, 4);
            }
            async Task CheckAssets()
            {
                if(task is not null)
                {
                    if (task.Exception is not null) throw task.Exception;
                }
                Core.Log($"下载资源索引文件完成");
                using var fStream = File.OpenRead(indexPath);
                var Index = JsonSerializer.Deserialize<MinecraftAssetsIndex>(fStream);
                if (Index is null) return;
                var objectPath = Path.Combine(PublicPath.FullName, "assets", "objects");
                if (!Directory.Exists(objectPath)) Directory.CreateDirectory(objectPath);
                foreach (var assetIndex in Index.Objects)
                {
                    var Hash = assetIndex.Value.Hash;
                    string subDir = Hash[..2];
                    string localPath = Path.Combine(PublicPath.FullName, "assets", "objects", subDir, Hash);
                    if (!File.Exists(localPath) || new FileInfo(localPath).Length != assetIndex.Value.Size)
                    {
                        // 下载：https://resources.download.minecraft.net/<hash前两位>/<hash>
                        string url = $"https://resources.download.minecraft.net/{subDir}/{Hash}";
                        Core.Log($"下载资源文件：{url} => {localPath}");
                        //assetsCheck.downloads.Add(downloader.Download(url, localPath));
                    }
                }
            }
            if (indexUrl is not null && indexSha1 is not null)
            {
                CheckAssets().Wait();
                return assetsCheck;
            }
            else throw new JsonException($"未能解析以下两者之一的值：{nameof(MinecraftJson.AssetIndex.Url)}/{nameof(MinecraftJson.AssetIndex.Sha1)}");
        }
        else throw new JsonException($"未能解析以下值：{nameof(MinecraftJson.AssetIndex)}");
    }

    /// <summary>
    /// 删除该实例
    /// </summary>
    public void Delete()
    {
        ThrowIfNotAvailable();
        VersionPath.Delete(true);
        Dispose();
    }

    #endregion

    #region 静态方法
    /// <summary>
    /// 从一个指定文件夹创建Minecraft
    /// </summary>
    /// <param name="jsonPath"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentNullException"></exception>
    /// <exception cref="Exception"></exception>
    public static Minecraft FromJsonPath(string jsonPath)
    {
        if (jsonPath is null) throw new ArgumentNullException(nameof(jsonPath));

        jsonPath = FileExtensions.GetCanonicalPath(jsonPath);
        var Info = new FileInfo(jsonPath);
        if (Minecrafts.TryGetValue(jsonPath, out var MC))
        {
            if (!MC.IsAvailable)
            {
                MC.Dispose();
                throw new Exception("创建指定实例失败");
            }
            else return MC;
        }
        else
        {
            if (!Info.Exists || Path.GetExtension(jsonPath) is not ".json") throw new Exception("创建指定实例失败");
        }
        var mc = new Minecraft(Info, jsonPath);
        return mc;
    }
    /// <summary>
    /// 获取文件SHA-1，用于MC标准文件校验
    /// </summary>
    /// <param name="filePath"></param>
    /// <returns></returns>
    public static string ComputeFileSha1(string filePath)
    {
        using var sha1 = SHA1.Create();
        using var stream = File.OpenRead(filePath);
        byte[] hashBytes = sha1.ComputeHash(stream);
        return hashBytes.ToHex().ToLowerInvariant();
    }
    /// <summary>
    /// 获取文件SHA-1，用于MC标准文件校验
    /// </summary>
    /// <param name="filePath"></param>
    /// <returns></returns>
    public static string ComputeFileSha1(FileInfo filePath)
    {
        using var sha1 = SHA1.Create();
        using var stream = filePath.OpenRead();
        byte[] hashBytes = sha1.ComputeHash(stream);
        return hashBytes.ToHex().ToLowerInvariant();
    }
    /// <summary>
    /// 获得指定库文件的绝对路径
    /// </summary>
    /// <param name="lib"></param>
    /// <param name="minecraftRoot"></param>
    /// <returns></returns>
    /// <exception cref="NullReferenceException"></exception>
    public static string GetLocalLibraryPath(Library lib, string minecraftRoot)
    {
        // 1. 优先取 downloads.artifact.path（如果有）
        if (lib.Downloads?.Artifact?.Path != null)
        {
            return Path.Combine(minecraftRoot, "libraries", lib.Downloads.Artifact.Path);
        }

        // 2. 回退：手动按 Maven 规则生成路径
        return BuildMavenPath(lib.Name ?? throw new NullReferenceException());
    }
    private static string BuildMavenPath(string mavenCoordinate)
    {
        // 格式：groupId:artifactId:version[:classifier]
        var parts = mavenCoordinate.Split(':');
        string groupId = parts[0];
        string artifactId = parts[1];
        string version = parts[2];
        string? classifier = parts.Length > 3 ? parts[3] : null;

        string groupPath = groupId.Replace('.', Path.DirectorySeparatorChar);
        string fileName = $"{artifactId}-{version}";
        if (!string.IsNullOrEmpty(classifier))
            fileName += $"-{classifier}";
        fileName += ".jar";

        return Path.Combine(groupPath, artifactId, version, fileName);
    }
    /// <summary>
    /// 判断一个版本是否是愚人节版本
    /// </summary>
    /// <param name="mc"></param>
    /// <returns></returns>
    public static bool IsAprilFool(Minecraft mc)
    {
        if (!DateTimeOffset.TryParse(mc.MinecraftJson.ReleaseTime, out var result)) return false;
        DateTimeOffset Date = result;
        if (Date.Month is 4 && Date.Day is 1) return true;
        else return false;
    }
    #endregion

    #region 下载
    /// <summary>
    /// 下载任务
    /// </summary>
    public ITask? Downloading { get; private set; }
    /// <summary>
    /// 表示当前实例是否在下载
    /// </summary>
    public bool IsDownloading => Downloading is not null;
    /// <summary>
    /// 取消下载
    /// </summary>
    public void DownloadCancel()
    {
        Cancellation?.Cancel();
    }
    private CancellationTokenSource Cancellation { get; set; } = new();
    /// <summary>
    /// 下载一个版本
    /// </summary>
    /// <param name="version">版本</param>
    /// <param name="Name">名称</param>
    /// <param name="downloader">所使用的下载器</param>
    /// <param name="directory">目标文件夹</param>
    /// <returns></returns>
    public static MinecraftDownloadTask Download(MinecraftVersion version, string Name, Downloader downloader, DirectoryInfo directory) =>
        Download(version, Name, downloader, directory, directory);
    /// <summary>
    /// 下载一个版本
    /// </summary>
    /// <param name="version">版本</param>
    /// <param name="downloader">所使用的下载器</param>
    /// <param name="directory">目标文件夹</param>
    /// <param name="PublicPath">目标实例的公共目录</param>
    /// <returns></returns>
    public static MinecraftDownloadTask Download(MinecraftVersion version, Downloader downloader, DirectoryInfo directory, DirectoryInfo PublicPath) =>
        Download(version, version.Id ?? throw new ArgumentNullException(nameof(version.Id)), downloader, directory, PublicPath);
    /// <summary>
    /// 下载一个版本
    /// </summary>
    /// <param name="version">版本</param>
    /// <param name="downloader">所使用的下载器</param>
    /// <param name="directory">目标文件夹</param>
    /// <returns></returns>
    public static MinecraftDownloadTask Download(MinecraftVersion version, Downloader downloader, DirectoryInfo directory) =>
        Download(version, version.Id ?? throw new ArgumentNullException(nameof(version.Id)), downloader, directory, directory);

    /// <summary>
    /// 下载一个版本
    /// </summary>
    /// <param name="version">版本</param>
    /// <param name="Name">名称</param>
    /// <param name="downloader">所使用的下载器</param>
    /// <param name="directory">目标文件夹</param>
    /// <param name="PublicPath">目标实例的公共目录</param>
    /// <returns></returns>
    public static MinecraftDownloadTask Download(MinecraftVersion version, string Name, Downloader downloader, DirectoryInfo directory, DirectoryInfo PublicPath)
    {
        string JsonPath = Path.Combine(directory.FullName, $"{Name}.json");

        if (File.Exists(JsonPath)) File.Delete(JsonPath);
        if (Minecrafts.TryGetValue(JsonPath, out var __result)) __result.Dispose();

        MinecraftDownloadTask task = new("下载MC");

        var dwnldtask1 = new LoaderDownload(downloader,[(version.Url ?? throw new ArgumentException($"{nameof(version)}中的参数不合法！"), JsonPath)]);

        task.AddTask(dwnldtask1);
        TaskCompletionSource<Minecraft> result = new();
        LoaderTask InstallMinecraft = new(Install,"安装MC");
        async Task Install(CancellationToken token,LoaderTask.LoaderTaskInfo info)
        {
            {
                MinecraftJsonInfomation jsonInfomation = JsonSerializer.Deserialize<MinecraftJsonInfomation>(File.ReadAllText(JsonPath)) ?? new();
                jsonInfomation.ClientVersion = jsonInfomation.Id;
                jsonInfomation.Id = Name;
                File.WriteAllText(JsonPath, JsonSerializer.Serialize(jsonInfomation));
            }
            var mc = FromJsonPath(JsonPath);
            mc.PublicPath = PublicPath;
            result.SetResult(mc);
        }
        task.AddTask(InstallMinecraft, dwnldtask1);
        LoaderTask checkTaskFile = new LoaderTask(FileDownload, "下载原版库文件");
        Minecraft? mc = null;
        async Task FileDownload(CancellationToken token,LoaderTask.LoaderTaskInfo info)
        {
            await dwnldtask1;
            //1、预先修改Json文件
            {
                MinecraftJsonInfomation jsonInfomation = JsonSerializer.Deserialize<MinecraftJsonInfomation>(File.ReadAllText(JsonPath)) ?? new();
                jsonInfomation.ClientVersion = jsonInfomation.Id;
                jsonInfomation.Id = Name;
                File.WriteAllText(JsonPath, JsonSerializer.Serialize(jsonInfomation));
            }
            mc = FromJsonPath(JsonPath);
            mc.PublicPath = PublicPath;
            while (true)
                try
                {
                    var checkTask = mc.FileChecks(downloader);
                    await checkTask;
                    return;
                }
                catch(Exception ex)
                {
                    if (mc.Cancellation.IsCancellationRequested) return;
                    throw ex;
                }
        }

        CheckTask checkTaskAssets = new();
        async Task AssetsDownload()
        {
            await FileTask;
            //此时mc已由上面的函数完成
            if (mc is null)
            {
                task.Finishing.SetException(new NullReferenceException());
                return;
            }
            int FailCounter = 0;
            if (mc.Cancellation.IsCancellationRequested) return;
            while (true)
                try
                {
                    var checkTask = mc.AssetsChecks(downloader);
                    checkTaskAssets.GetProgress = () => checkTask.Progress;
                    await checkTask;
                    break;
                }
                catch
                {
                    if (mc.Cancellation.IsCancellationRequested) return;
                    FailCounter++;
                    if (FailCounter > 20) break;
                    await Task.Delay(600);
                }
            task.Finishing.SetResult(null);
        }
        checkTaskAssets.Task = AssetsDownload();
        task._tasks.Add(checkTaskFile);
        task._tasks.Add(checkTaskAssets);
        return task;
    }
    private class CheckTask : IMyTask
    {
        public double Progress { get => GetProgress?.Invoke() ?? 0; }
        public Func<double>? GetProgress;
        public string? Name { get; set; }

        public Task? Task;
        public TaskAwaiter GetAwaiter() => Task?.GetAwaiter() ?? throw new NullReferenceException();
        public void Wait() => Task?.Wait();
        public Task WaitAsync() => Task ?? throw new NullReferenceException();
    }

    #endregion

}


/// <summary>
/// 启动器拓展
/// </summary>
public interface IMinecraftRunnerExtra
{
    /// <summary>
    /// 拓展实例提供的宏替换。后加入的会替换前面的。
    /// </summary>
    public KeyValuePair<string, string>[]? MacroReplacement { get; }
    /// <summary>
    /// 拓展实例提供的Jvm参数。小心重复参数。
    /// </summary>
    public string[]? JvmArgsAdd { get; }
    /// <summary>
    /// 拓展实例提供的游戏参数。小心重复参数。
    /// </summary>
    public string[]? GameArgsAdd { get; }
    /// <summary>
    /// 拓展中的特性。可标明启用或不启用。
    /// </summary>
    public KeyValuePair<string, bool>[]? Features { get; }
}