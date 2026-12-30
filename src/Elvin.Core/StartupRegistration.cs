namespace Elvin.Core;

public interface IStartupEntry
{
    string? Read();
    void Write(string? command);
}

public enum StartupStatus { Disabled, Registered, OutdatedOrInvalid, Unavailable }

public sealed class StartupRegistration(IStartupEntry entry, string? executable, bool smokeTest = false)
{
    private readonly string? command = !smokeTest && !string.IsNullOrWhiteSpace(executable) && !executable.Contains('"') &&
        Path.IsPathFullyQualified(executable) && Path.GetFileName(executable).Equals("Elvin.App.exe", StringComparison.OrdinalIgnoreCase) && executable.Length + 2 <= 260
        ? $"\"{executable}\"" : null;

    public StartupStatus Status()
    {
        if (smokeTest)
            return StartupStatus.Unavailable;
        try
        {
            var value = entry.Read();
            return value == null ? StartupStatus.Disabled : value.Equals(command, StringComparison.OrdinalIgnoreCase)
                ? StartupStatus.Registered : StartupStatus.OutdatedOrInvalid;
        }
        catch (Exception error) when (AccessFailure(error)) { return StartupStatus.Unavailable; }
    }

    public bool Set(bool enabled)
    {
        var expected = enabled ? StartupStatus.Registered : StartupStatus.Disabled;
        var status = Status();
        if (smokeTest || status == StartupStatus.Unavailable || enabled && command == null)
            return false;
        if (status == expected)
            return true;
        try { entry.Write(enabled ? command : null); }
        catch (Exception error) when (AccessFailure(error)) { return false; }
        return Status() == expected;
    }

    private static bool AccessFailure(Exception error) => error is IOException or UnauthorizedAccessException or System.Security.SecurityException;
}
