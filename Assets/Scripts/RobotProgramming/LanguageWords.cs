using System;

public static class LanguageWords
{
    public static bool Is(string word, string russian, string english)
        => string.Equals(word, russian, StringComparison.OrdinalIgnoreCase)
        || string.Equals(word, english, StringComparison.OrdinalIgnoreCase);
}
