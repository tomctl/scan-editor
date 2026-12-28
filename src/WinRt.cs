// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Windows APIs (text recognition, PDF) at run time, because the built-in compiler does not know them directly
using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

public static class WinRt
{
    public static Type TypeOf(string n)
    {
        return Type.GetType("Windows." + n + ", Windows, ContentType=WindowsRuntime", true);
    }

    static readonly MethodInfo[] asTask = Assembly
        .Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")
        .GetType("System.WindowsRuntimeSystemExtensions")
        .GetMethods()
        .Where(m => m.Name == "AsTask" && m.GetParameters().Length == 1)
        .ToArray();

    // result = null: operation without a return value
    public static object WaitFor(object task, Type result)
    {
        var m = asTask.First(x =>
            x.GetParameters()[0].ParameterType.Name == (result == null ? "IAsyncAction" : "IAsyncOperation`1")
        );
        if (result != null)
            m = m.MakeGenericMethod(result);
        var t = (Task)m.Invoke(null, new[] { task });
        t.Wait();
        return result == null ? null : t.GetType().GetProperty("Result").GetValue(t, null);
    }

    public static object Call(Type t, string n, object o, params object[] a)
    {
        return t.GetMethods().First(m => m.Name == n && m.GetParameters().Length == a.Length).Invoke(o, a);
    }

    public static IDisposable FilePath(string path, bool write)
    {
        return (IDisposable)WaitFor(
            Call(
                TypeOf("Storage.Streams.FileRandomAccessStream"),
                "OpenAsync",
                null,
                System.IO.Path.GetFullPath(path),
                Enum.ToObject(TypeOf("Storage.FileAccessMode"), write ? 1 : 0)
            ),
            TypeOf("Storage.Streams.IRandomAccessStream")
        );
    }
}
