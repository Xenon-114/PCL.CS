using System.Diagnostics.CodeAnalysis;

namespace System;

public static class NIntEx
{
    extension(nint This)
    {
        public static nint Zero => IntPtr.Zero;
        public int ToInt32() => (int)This;
        public long ToInt64() => This;
        public unsafe void* ToPointer() => (void*)This;
        public string ToString(IFormatProvider? provider) => ((long)This).ToString(provider);
        public string ToString([StringSyntax(StringSyntaxAttribute.NumericFormat)] string format, IFormatProvider provider) => ((long)This).ToString(format, provider);

    }
}