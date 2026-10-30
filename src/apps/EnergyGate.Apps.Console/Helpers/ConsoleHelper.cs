using System.Text.RegularExpressions;

namespace EnergyGate.Apps.Console.Client.Helpers;

/// <summary>Выводит консольные сообщения с поддержкой цветовых вставок.</summary>
public static class ConsoleHelper
{
    static object _locker = new object();

    // usage: WriteLine("This is my [message] with inline [color] changes.", ConsoleColor.Yellow);
    public static void WriteLine(string message, ConsoleColor color = ConsoleColor.Yellow)
    {
        lock (_locker)
        {
            var pieces = Regex.Split(message, @"(\[[^\]]*\])");

            foreach (var piece in pieces)
            {
                if (piece.StartsWith("[") && piece.EndsWith("]"))
                {
                    System.Console.ForegroundColor = color;
                    System.Console.Write(piece.ToArray(), 1, piece.Length - 2);
                    System.Console.ForegroundColor = ConsoleColor.White;
                }
                else
                    System.Console.Write(piece);                    
            }

            System.Console.WriteLine();
        }
    }
    public static void WriteLineError(string message)
    {
        lock (_locker)
        {
            System.Console.ForegroundColor = ConsoleColor.Red;
            System.Console.WriteLine(message);
            System.Console.ForegroundColor = ConsoleColor.White;
        }
    }
}
