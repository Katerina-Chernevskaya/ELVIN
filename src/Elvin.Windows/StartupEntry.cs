using Elvin.Core;
using Microsoft.Win32;

namespace Elvin.Windows;

public sealed class StartupEntry : IStartupEntry
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "ELVIN";

    public string? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        var value = key?.GetValue(Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        return value == null ? null : value as string ?? string.Empty;
    }

    public void Write(string? command)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        if (command == null)
            key.DeleteValue(Name, false);
        else
            key.SetValue(Name, command, RegistryValueKind.String);
    }
}
