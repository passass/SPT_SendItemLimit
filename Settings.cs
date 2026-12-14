using System.Reflection;
using SPTarkov.Server.Core.Utils;

namespace SendItemLimit;


public sealed record Settings(
    int SendItemMaxLimit = 50
);

public static class SettingsLoader
{
    public static string? ReadFile(string fileName = "settings.json")
    {
        try
        {
            string? pluginFolder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string settingsPath = Path.Combine(pluginFolder ?? "", fileName);
            return File.ReadAllText(settingsPath);
        }
        catch (Exception)
        {
            return null;
        }
    }
    public static Settings LoadSettings(JsonUtil jsonUtil, Settings fallback, string fileName = "settings.json")
    {
        var jsonString = ReadFile(fileName);
        if (jsonString is null)
            return fallback;

        try
        {
            var result = jsonUtil.Deserialize<Settings>(jsonString);
            return result ?? fallback;
        }
        catch (Exception)
        {
            return fallback;
        }
    }
}