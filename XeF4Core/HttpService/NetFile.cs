using System.IO;
using XeF4Core.HttpService.DownloadSource;

namespace XeF4Core.HttpService;

public class NetFile : DownloadTarget
{
    public string FilePath;
    public NetFile(string file, Source[] urls) : base(urls)
    {
        FilePath = file;
    }
    private Stream? stream;
    public override Stream GetStream()
    {
        return stream ??= File.OpenWrite(FilePath);
    }
    public override void Finish()
    {
        stream?.Dispose();
    }
}