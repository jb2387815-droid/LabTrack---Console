using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace LabTrack;

internal static class Input
{

    public static string Ask(string question)
    {
        Console.Write(question);
        return (Console.ReadLine() ?? "").Trim();
    }

    public static int? AskNumber(string question, int min = 1)
    {
        while (true)
        {
            string text = Ask(question);
            if (text.Length == 0) return null;
            if (int.TryParse(text, out int number) && number >= min) return number;
            Console.WriteLine("  Please type a whole number of " + min + " or more (or press Enter to cancel).");
        }
    }

    public static string AskPassword(string question)
    {
        Console.Write(question);
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";

        var text = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(true);
            if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); return text.ToString(); }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (text.Length == 0) continue;
                text.Length--;
                Console.Write("\b \b");
            }
            else if (!char.IsControl(key.KeyChar))
            {
                text.Append(key.KeyChar);
                Console.Write('*');
            }
        }
    }

    public static DateTime? AskDateTime(string question)
    {
        while (true)
        {
            string text = Ask(question);
            if (text.Length == 0) return null;
            if (DateTime.TryParseExact(text, "yyyy-MM-dd H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date)) return date;
            Console.WriteLine("  Please type the date and time like 2026-11-20 08:30 (or press Enter to cancel).");
        }
    }

    public static int? AskIndex(string question, int count)
    {
        while (true)
        {
            int? number = AskNumber(question);
            if (number == null) return null;
            if (number.Value <= count) return number.Value - 1;
            Console.WriteLine("  That number is not in the list.");
        }
    }

    public static T Pick<T>(string question, List<T> items, Func<T, string> label) where T : class
    {
        for (int i = 0; i < items.Count; i++)
            Console.WriteLine($"  {i + 1}. {label(items[i])}");

        int? index = AskIndex(question, items.Count);
        return index == null ? null : items[index.Value];
    }

    public static void RunMenu(string title, Action showHeader, List<(string label, Action action)> items, string backLabel = "Back")
    {
        while (true)
        {
            Title(title);
            showHeader?.Invoke();

            Console.WriteLine();
            for (int i = 0; i < items.Count; i++)
                Console.WriteLine($"  {i + 1}. {items[i].label}");
            Console.WriteLine($"  0. {backLabel}\n");

            string choice = Ask("Choose: ");
            if (choice == "0") return;

            if (int.TryParse(choice, out int number) && number >= 1 && number <= items.Count) items[number - 1].action();
            else { Console.WriteLine("Please type a number from the menu."); Pause(); }
        }
    }

    public static bool Confirm(string question) => Ask(question + " (y/n): ").ToLower().StartsWith("y");

    public static void Pause()
    {
        Console.Write("\nPress Enter to continue...");
        Console.ReadLine();
    }

    public static void Title(string text)
    {
        try
        {
            Console.Clear();

            if (CanEraseScrollback) Console.Write("\u001b[2J\u001b[3J\u001b[H");
        }
        catch (IOException) { }
        Console.WriteLine("==============================================");
        Console.WriteLine("  " + text);
        Console.WriteLine("==============================================\n");
    }

    private static readonly bool CanEraseScrollback = TurnOnEscapeCodes();

    [DllImport("kernel32.dll")] private static extern IntPtr GetStdHandle(int handle);
    [DllImport("kernel32.dll")] private static extern bool GetConsoleMode(IntPtr handle, out uint mode);
    [DllImport("kernel32.dll")] private static extern bool SetConsoleMode(IntPtr handle, uint mode);

    private static bool TurnOnEscapeCodes()
    {
        if (Console.IsOutputRedirected) return false;
        if (!OperatingSystem.IsWindows()) return true;

        IntPtr output = GetStdHandle(-11);
        return GetConsoleMode(output, out uint mode) && SetConsoleMode(output, mode | 0x0004);
    }

    public static void PrintTable(string[] headers, List<string[]> rows)
    {
        var widths = headers.Select(h => h.Length).ToArray();
        foreach (var row in rows)
            for (int i = 0; i < row.Length; i++)
                widths[i] = Math.Max(widths[i], row[i].Length);

        void PrintRow(string[] cells) =>
            Console.WriteLine("  " + string.Join("  ", cells.Select((c, i) => c.PadRight(widths[i]))));

        PrintRow(headers);
        Console.WriteLine("  " + string.Join("  ", widths.Select(w => new string('-', w))));
        foreach (var row in rows) PrintRow(row);
    }

    public static void PrintGroups(SectionClaim section)
    {
        var rows = new List<string[]>();
        var groups = section.ArrangedGroups();

        for (int g = 0; g < groups.Count; g++)
            for (int m = 0; m < groups[g].Count; m++)
                rows.Add(new[] { m == 0 ? (g + 1).ToString() : "", groups[g][m] });

        PrintTable(new[] { "Group No.", "Members" }, rows);
    }
}
