using System;
using System.Collections.Generic;
using System.Text;

namespace Downloader.Extensions
{
    internal static class MathHelper
    {
        private static Random _shared=new();
        extension(Random)
        {
            public static Random Shared => _shared;
        }
    }
}
