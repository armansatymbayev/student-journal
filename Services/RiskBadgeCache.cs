using System.Collections.Concurrent;

namespace StudentJournal.Services;

/// <summary>
/// Цифра «Зона риска» в боковом меню нужна на каждой странице, а считается по всем оценкам и отметкам,
/// поэтому результат хранится минуту. Любое изменение данных (POST) сбрасывает кэш сразу.
/// </summary>
public static class RiskBadgeCache
{
    private static readonly ConcurrentDictionary<string, (int Count, DateTime Until)> Items = new();

    public static async Task<int> GetAsync(string key, Func<Task<int>> load)
    {
        if (Items.TryGetValue(key, out var item) && item.Until > DateTime.UtcNow) return item.Count;
        var count = await load();
        Items[key] = (count, DateTime.UtcNow.AddMinutes(1));
        return count;
    }

    public static void Clear() => Items.Clear();
}
