using System.Text;
using System.Text.Json;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

var baseDir = Directory.GetCurrentDirectory();
var storage = new DictionaryStorage(
    Path.Combine(baseDir, "Data"),
    Path.Combine(baseDir, "Export"));

new App(storage).Run();

public class TranslationDictionary
{
    private Dictionary<string, List<string>> _entries =
        new(StringComparer.OrdinalIgnoreCase);

    public string SourceLanguage { get; set; } = "";
    public string TargetLanguage { get; set; } = "";

    public Dictionary<string, List<string>> Entries
    {
        get => _entries;
        set => _entries = new(value, StringComparer.OrdinalIgnoreCase);
    }

    public string Title => $"{SourceLanguage}-{TargetLanguage}";

    public (bool Ok, string Message) AddEntry(string word, string translation)
    {
        if (!_entries.TryGetValue(word, out var list))
        {
            _entries[word] = new List<string> { translation };
            return (true, "Слово та переклад додано.");
        }

        if (list.Contains(translation, StringComparer.OrdinalIgnoreCase))
            return (false, "Такий варіант перекладу вже існує.");

        list.Add(translation);
        return (true, "Новий варіант перекладу додано до існуючого слова.");
    }

    public (bool Ok, string Message) ReplaceWord(string oldWord, string newWord)
    {
        if (!_entries.TryGetValue(oldWord, out var list))
            return (false, "Слово не знайдено.");

        bool sameWord = string.Equals(oldWord, newWord, StringComparison.OrdinalIgnoreCase);
        if (!sameWord && _entries.ContainsKey(newWord))
            return (false, "Слово з такою назвою вже є у словнику.");

        _entries.Remove(oldWord);
        _entries[newWord] = list;
        return (true, "Слово замінено.");
    }

    public (bool Ok, string Message) ReplaceTranslation(string word, string oldTr, string newTr)
    {
        if (!_entries.TryGetValue(word, out var list))
            return (false, "Слово не знайдено.");

        int index = list.FindIndex(t => string.Equals(t, oldTr, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            return (false, "Такого варіанта перекладу немає.");

        bool sameTr = string.Equals(oldTr, newTr, StringComparison.OrdinalIgnoreCase);
        if (!sameTr && list.Contains(newTr, StringComparer.OrdinalIgnoreCase))
            return (false, "Такий варіант перекладу вже існує.");

        list[index] = newTr;
        return (true, "Переклад замінено.");
    }

    public (bool Ok, string Message) RemoveWord(string word) =>
        _entries.Remove(word)
            ? (true, "Слово разом з усіма перекладами видалено.")
            : (false, "Слово не знайдено.");

    public (bool Ok, string Message) RemoveTranslation(string word, string translation)
    {
        if (!_entries.TryGetValue(word, out var list))
            return (false, "Слово не знайдено.");

        int index = list.FindIndex(t => string.Equals(t, translation, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            return (false, "Такого варіанта перекладу немає.");

        if (list.Count == 1)
            return (false, "Не можна видалити останній варіант перекладу. " +
                           "Щоб прибрати його, видаліть слово повністю.");

        list.RemoveAt(index);
        return (true, "Переклад видалено.");
    }

    public List<string>? FindTranslations(string word) =>
        _entries.TryGetValue(word, out var list) ? list : null;

    public List<string> FindSimilar(string fragment) =>
        _entries.Keys
            .Where(k => k.Contains(fragment, StringComparison.OrdinalIgnoreCase))
            .OrderBy(k => k, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
}

public class DictionaryStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly string _dataDir;
    private readonly string _exportDir;

    public DictionaryStorage(string dataDir, string exportDir)
    {
        _dataDir = dataDir;
        _exportDir = exportDir;
        Directory.CreateDirectory(_dataDir);
        Directory.CreateDirectory(_exportDir);
    }

    private static string SafeName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name.Trim();
    }

    private string PathFor(TranslationDictionary d) =>
        Path.Combine(_dataDir, SafeName(d.Title) + ".json");

    public bool Exists(string source, string target) =>
        File.Exists(PathFor(new TranslationDictionary { SourceLanguage = source, TargetLanguage = target }));

    public void Save(TranslationDictionary dict) =>
        File.WriteAllText(PathFor(dict), JsonSerializer.Serialize(dict, JsonOptions), Encoding.UTF8);

    public List<TranslationDictionary> LoadAll()
    {
        var result = new List<TranslationDictionary>();
        foreach (var file in Directory.GetFiles(_dataDir, "*.json").OrderBy(f => f))
        {
            try
            {
                var d = JsonSerializer.Deserialize<TranslationDictionary>(
                    File.ReadAllText(file, Encoding.UTF8), JsonOptions);
                if (d != null) result.Add(d);
            }
            catch (JsonException)
            {
                Console.WriteLine($"Увага: файл {Path.GetFileName(file)} пошкоджено і його пропущено.");
            }
        }
        return result;
    }

    public string Export(TranslationDictionary dict, string word, List<string> translations)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Словник: {dict.Title}");
        sb.AppendLine($"Слово: {word}");
        sb.AppendLine("Переклади:");
        for (int i = 0; i < translations.Count; i++)
            sb.AppendLine($"  {i + 1}. {translations[i]}");

        string path = Path.Combine(_exportDir, SafeName($"{word}_{dict.Title}") + ".txt");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }
}

public class App
{
    private readonly DictionaryStorage _storage;

    public App(DictionaryStorage storage) => _storage = storage;

    public void Run()
    {
        while (true)
        {
            Console.Clear();
            Console.WriteLine("=== СЛОВНИКИ ===");
            Console.WriteLine("1. Створити словник");
            Console.WriteLine("2. Працювати зі словником");
            Console.WriteLine("0. Вихід");

            switch (ReadChoice())
            {
                case "1": CreateDictionary(); break;
                case "2": SelectDictionary(); break;
                case "0": return;
                default: Pause("Невідомий пункт меню."); break;
            }
        }
    }

    private void CreateDictionary()
    {
        Console.Clear();
        Console.WriteLine("=== Створення словника === (порожній ввід — скасувати)");

        var source = Ask("Мова слів (наприклад, Англійська): ");
        if (source == null) return;
        var target = Ask("Мова перекладів (наприклад, Російська): ");
        if (target == null) return;

        if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
        {
            Pause("Мови мають відрізнятися.");
            return;
        }

        if (_storage.Exists(source, target))
        {
            Pause("Словник такого типу вже існує.");
            return;
        }

        var dict = new TranslationDictionary { SourceLanguage = source, TargetLanguage = target };
        _storage.Save(dict);
        Pause($"Словник «{dict.Title}» створено.");
    }

    private void SelectDictionary()
    {
        while (true)
        {
            var all = _storage.LoadAll();
            Console.Clear();
            Console.WriteLine("=== Вибір словника ===");

            if (all.Count == 0)
            {
                Pause("Словників ще немає. Спочатку створіть словник.");
                return;
            }

            for (int i = 0; i < all.Count; i++)
                Console.WriteLine($"{i + 1}. {all[i].Title} ({all[i].Entries.Count} слів)");
            Console.WriteLine("0. Назад");

            var choice = ReadChoice();
            if (choice == "0") return;

            if (int.TryParse(choice, out int n) && n >= 1 && n <= all.Count)
                DictionaryMenu(all[n - 1]);
            else
                Pause("Невірний вибір.");
        }
    }

    private void DictionaryMenu(TranslationDictionary dict)
    {
        while (true)
        {
            Console.Clear();
            Console.WriteLine($"=== Словник: {dict.Title} ===");
            Console.WriteLine("1. Додати слово / переклад");
            Console.WriteLine("2. Замінити слово");
            Console.WriteLine("3. Замінити переклад");
            Console.WriteLine("4. Видалити слово");
            Console.WriteLine("5. Видалити переклад");
            Console.WriteLine("6. Знайти переклад");
            Console.WriteLine("7. Експортувати слово та переклади у файл");
            Console.WriteLine("0. Назад");

            switch (ReadChoice())
            {
                case "1": AddEntry(dict); break;
                case "2": ReplaceWord(dict); break;
                case "3": ReplaceTranslation(dict); break;
                case "4": RemoveWord(dict); break;
                case "5": RemoveTranslation(dict); break;
                case "6": Search(dict); break;
                case "7": Export(dict); break;
                case "0": return;
                default: Pause("Невідомий пункт меню."); break;
            }
        }
    }

    private void AddEntry(TranslationDictionary dict)
    {
        Console.Clear();
        Console.WriteLine("=== Додавання === (порожній ввід — скасувати/завершити)");

        var word = Ask("Слово або фраза: ");
        if (word == null) return;

        int added = 0;
        while (true)
        {
            string prompt = added == 0
                ? "Переклад: "
                : "Ще один варіант перекладу (порожній ввід — завершити): ";
            var tr = Ask(prompt);

            if (tr == null)
            {
                if (added == 0)
                {
                    Pause("Потрібен хоча б один переклад. Нічого не додано.");
                    return;
                }
                break;
            }

            var (ok, msg) = dict.AddEntry(word, tr);
            Console.WriteLine(msg);
            if (ok) added++;
        }

        _storage.Save(dict);
        Pause($"Збережено. Додано варіантів перекладу: {added}.");
    }

    private void ReplaceWord(TranslationDictionary dict)
    {
        Console.Clear();
        Console.WriteLine("=== Заміна слова ===");
        var old = Ask("Яке слово замінити: ");
        if (old == null) return;
        var neu = Ask("Нове слово: ");
        if (neu == null) return;

        Finish(dict, dict.ReplaceWord(old, neu));
    }

    private void ReplaceTranslation(TranslationDictionary dict)
    {
        Console.Clear();
        Console.WriteLine("=== Заміна перекладу ===");
        var word = Ask("Слово: ");
        if (word == null) return;
        if (!ShowTranslations(dict, word)) return;

        var old = Ask("Який переклад замінити: ");
        if (old == null) return;
        var neu = Ask("Новий переклад: ");
        if (neu == null) return;

        Finish(dict, dict.ReplaceTranslation(word, old, neu));
    }

    private void RemoveWord(TranslationDictionary dict)
    {
        Console.Clear();
        Console.WriteLine("=== Видалення слова ===");
        var word = Ask("Слово: ");
        if (word == null) return;
        if (!ShowTranslations(dict, word)) return;

        var confirm = Ask("Видалити слово разом з усіма перекладами? (т/н): ");
        if (confirm == null || !IsYes(confirm))
        {
            Pause("Скасовано.");
            return;
        }

        Finish(dict, dict.RemoveWord(word));
    }

    private void RemoveTranslation(TranslationDictionary dict)
    {
        Console.Clear();
        Console.WriteLine("=== Видалення перекладу ===");
        var word = Ask("Слово: ");
        if (word == null) return;
        if (!ShowTranslations(dict, word)) return;

        var tr = Ask("Який переклад видалити: ");
        if (tr == null) return;

        Finish(dict, dict.RemoveTranslation(word, tr));
    }

    private void Search(TranslationDictionary dict)
    {
        Console.Clear();
        Console.WriteLine("=== Пошук перекладу ===");
        var word = Ask("Слово або фраза: ");
        if (word == null) return;

        var translations = dict.FindTranslations(word);
        if (translations != null)
        {
            Console.WriteLine($"\nПереклади слова «{word}»:");
            PrintList(translations);
            Pause();
            return;
        }

        var similar = dict.FindSimilar(word);
        if (similar.Count == 0)
        {
            Pause("Нічого не знайдено.");
            return;
        }

        Console.WriteLine("\nТочного збігу немає. Схожі слова та фрази:");
        PrintList(similar);
        Pause();
    }

    private void Export(TranslationDictionary dict)
    {
        Console.Clear();
        Console.WriteLine("=== Експорт ===");
        var word = Ask("Слово або фраза: ");
        if (word == null) return;

        var translations = dict.FindTranslations(word);
        if (translations == null)
        {
            Pause("Слово не знайдено.");
            return;
        }

        try
        {
            var path = _storage.Export(dict, word, translations);
            Pause($"Експортовано у файл:\n{path}");
        }
        catch (IOException ex)
        {
            Pause($"Не вдалося записати файл: {ex.Message}");
        }
    }

    private void Finish(TranslationDictionary dict, (bool Ok, string Message) result)
    {
        if (result.Ok) _storage.Save(dict);
        Pause(result.Message);
    }

    private bool ShowTranslations(TranslationDictionary dict, string word)
    {
        var list = dict.FindTranslations(word);
        if (list == null)
        {
            Pause("Слово не знайдено.");
            return false;
        }
        Console.WriteLine("Поточні переклади:");
        PrintList(list);
        return true;
    }

    private static void PrintList(IEnumerable<string> items)
    {
        int i = 1;
        foreach (var item in items)
            Console.WriteLine($"  {i++}. {item}");
    }

    private static bool IsYes(string s) =>
        s.Equals("т", StringComparison.OrdinalIgnoreCase) ||
        s.Equals("так", StringComparison.OrdinalIgnoreCase) ||
        s.Equals("y", StringComparison.OrdinalIgnoreCase) ||
        s.Equals("yes", StringComparison.OrdinalIgnoreCase);

    private static string ReadChoice()
    {
        Console.Write("\nВаш вибір: ");
        return (Console.ReadLine() ?? "").Trim();
    }

    private static string? Ask(string prompt)
    {
        Console.Write(prompt);
        var s = (Console.ReadLine() ?? "").Trim();
        return s.Length == 0 ? null : s;
    }

    private static void Pause(string? message = null)
    {
        if (message != null) Console.WriteLine("\n" + message);
        Console.WriteLine("\nНатисніть Enter, щоб продовжити...");
        Console.ReadLine();
    }
}