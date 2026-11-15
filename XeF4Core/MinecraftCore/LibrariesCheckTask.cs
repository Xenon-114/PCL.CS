using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using XeF4Core.Loader;

namespace XeF4Core.MinecraftCore;
/// <summary>
/// 库补全任务
/// </summary>
public class LibrariesCheckTask : LoaderBase
{
    /// <inheritdoc/>
    public override double Process => throw new System.NotImplementedException();
    /// <inheritdoc/>
    protected override Task ExecuteAsync(CancellationToken token)
    {
        throw new System.NotImplementedException();
    }
}