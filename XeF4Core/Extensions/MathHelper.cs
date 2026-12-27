using System;
using System.Runtime.CompilerServices;

namespace XeF4Core;

public static class MathHelper
{
    private static readonly object _random_locker = new();
    private static Random? _Shared_Back = null;
    extension(Random)
    {
        /// <summary>
        /// 公共静态实例
        /// </summary>
        public static Random Shared
        {
            get
            {
                if (_Shared_Back is not null) return _Shared_Back;
                lock (_random_locker)
                    return _Shared_Back ??= new Random();
            }
        }
    }
    extension(Math)
    {
        /// <summary>
        /// 值约束
        /// </summary>
        /// <param name="value">值</param>
        /// <param name="minValue">下界</param>
        /// <param name="MaxValue">上界</param>
        /// <returns></returns>
        public static int Clamp(int value, int minValue, int MaxValue)
        {
            if (value < minValue) return minValue;
            if (value > MaxValue) return MaxValue;
            return value;
        }

        /// <summary>
        /// 值约束
        /// </summary>
        /// <param name="value">值</param>
        /// <param name="minValue">下界</param>
        /// <param name="MaxValue">上界</param>
        /// <returns></returns>
        public static double Clamp(double value, double minValue, double MaxValue)
        {
            if (value < minValue) return minValue;
            if (value > MaxValue) return MaxValue;
            return value;
        }

        /// <summary>
        /// 值约束
        /// </summary>
        /// <param name="value">值</param>
        /// <param name="minValue">下界</param>
        /// <param name="MaxValue">上界</param>
        /// <returns></returns>
        public static decimal Clamp(decimal value, decimal minValue, decimal MaxValue)
        {
            if (value < minValue) return minValue;
            if (value > MaxValue) return MaxValue;
            return value;
        }

        /// <summary>
        /// 值约束
        /// </summary>
        /// <param name="value">值</param>
        /// <param name="minValue">下界</param>
        /// <param name="MaxValue">上界</param>
        /// <returns></returns>
        public static long Clamp(long value, long minValue, long MaxValue)
        {
            if (value < minValue) return minValue;
            if (value > MaxValue) return MaxValue;
            return value;
        }
    }
}