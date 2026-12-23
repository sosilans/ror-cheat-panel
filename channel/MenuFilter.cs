using System.Collections.Generic;

namespace RoRCheatPanel.Channel
{
    internal static class MenuFilter
    {
        private static readonly HashSet<string> Hidden = new HashSet<string>
        {
            "Ливень", "Item storm", "Tormenta",
            "Сундучный шторм", "Chest storm", "Tormenta de cofres",
            "Цитата", "Quote", "Cita",
            "Пинок 10% HP", "Kick 10% HP", "Patada 10% HP",
            "Пьяная камера", "Drunk camera", "Cámara borracha",
            "Выдать все видимые", "Give all visible", "Dar todos los visibles"
        };

        // Unity GUI can run Layout, Repaint and input within the same frame.
        // Suppression must not change between calls for the same button.
        public static bool Drop(string text)
        {
            return !string.IsNullOrEmpty(text) && Hidden.Contains(text);
        }
    }
}