#if NET48
using System;

namespace System
{
    /// <summary>
    /// .NET Framework 4.8 没有 System.MathF（.NET Core 2.1 才加）。
    /// v1.6.8：这里补一个只在 net48 编译进来的同名垫片，源码里 9 处 MathF.Round 一个字都不用改；
    /// net8 编译时本文件整体不参与（#if NET48 为假），不会和 BCL 的 MathF 打架。
    /// 语义与 BCL 一致：都是 banker's rounding（MidpointRounding.ToEven）。
    /// </summary>
    internal static class MathF
    {
        public static float Round(float x) { return (float)Math.Round((double)x); }
        public static float Round(float x, int digits) { return (float)Math.Round((double)x, digits); }
        public static float Round(float x, MidpointRounding mode) { return (float)Math.Round((double)x, mode); }
    }
}
#endif
