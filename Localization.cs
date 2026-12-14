using System;
using System.Collections.Generic;
using EFT;

namespace SendItemLimit;

public static class Localization
{
    private const string FallbackCulture = "en";

    private static readonly Dictionary<string, Dictionary<string, string>> Translations = new()
    {
        ["en"] = new()
        {
            ["LimitExceeded"] = "Send item limit exceeded!",
            ["LimitDetails"] = "Limit: {0} slots | Used: {1} slots | Over by: {2} slots",
            ["LimitHint"] = "Claim items from your mail or send fewer items per message.",
            ["NotificationFailed"] = "Failed to send notification.",
        },
        ["ru"] = new()
        {
            ["LimitExceeded"] = "Превышен лимит отправки предметов!",
            ["LimitDetails"] = "Лимит: {0} слотов | Использовано: {1} слотов | Превышение: {2} слотов",
            ["LimitHint"] = "Заберите предметы из почты или отправляйте меньше предметов за раз.",
            ["NotificationFailed"] = "Не удалось отправить уведомление.",
        },
    };

    public static IReadOnlyDictionary<string, Dictionary<string, string>> All => Translations;
    public static IReadOnlyCollection<string> AvailableCultures => Translations.Keys;

    public static string Get(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var culture = LocalizationManager.Instance.Culture;

        if (Translations.TryGetValue(culture, out var dict)
            && dict.TryGetValue(key, out var value))
            return value;

        if (Translations.TryGetValue(FallbackCulture, out var fallback)
            && fallback.TryGetValue(key, out var fallbackValue))
            return fallbackValue;

        return key;
    }

    public static string Get(string key, params object?[] args)
    {
        return string.Format(Get(key), args);
    }

    public static void Register(string culture, string key, string value)
    {
        if (!Translations.TryGetValue(culture, out var dict))
        {
            dict = new();
            Translations[culture] = dict;
        }
        dict[key] = value;
    }
}