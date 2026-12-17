namespace SuperX.Demo;

/// <summary>Colored console output. Thread-safe, because notifications can arrive concurrently.</summary>
internal static class Out
{
    private static readonly Lock Gate = new();

    public static void Title(string text)
    {
        Write(ConsoleColor.White, new string('=', 72));
        Write(ConsoleColor.White, $"  {text}");
        Write(ConsoleColor.White, new string('=', 72));
    }

    public static void Step(int number, string title)
    {
        Console.WriteLine();
        Write(ConsoleColor.Yellow, $"-- Step {number}: {title} ".PadRight(72, '-'));
    }

    public static void Info(string text) => Write(ConsoleColor.Gray, $"   {text}");

    public static void Ok(string text) => Write(ConsoleColor.Green, $" ✔ {text}");

    public static void Rejected(string text) => Write(ConsoleColor.Red, $" ✘ {text}");

    public static void Mail(string to, string subject, string body)
    {
        Write(ConsoleColor.Cyan, $"   ✉  to {to}: {subject}");
        Write(ConsoleColor.DarkCyan, $"      {body}");
    }

    public static void Attachment(string fileName, int bytes) =>
        Write(ConsoleColor.DarkCyan, $"      attached: {fileName} ({bytes / 1024.0:0.#} KB)");

    private static void Write(ConsoleColor color, string text)
    {
        lock (Gate)
        {
            var previous = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.WriteLine(text);
            Console.ForegroundColor = previous;
        }
    }
}
