using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace XeF4Core.WPF.ImageSources;

public abstract class ImageSourceContent : DependencyObject
{
    protected internal abstract Stream GetContent();
}
