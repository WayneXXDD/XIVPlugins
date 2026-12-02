using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Dalamud.Game;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Memory;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;

namespace Veda
{
    // Only the helpers used by PortraitFixer are included.
    internal static class Functions
    {
        private static readonly Dictionary<(ClientLanguage, string), string[]> LocalizedLabels = new();

        public static SeString BuildSeString(string pluginName, string message, ushort color = ColorType.Normal)
        {
            var builder = new SeStringBuilder().AddText("[" + pluginName + "] ");
            if (color != ColorType.Normal) builder.AddUiForeground(color);
            builder.AddText(message);
            if (color != ColorType.Normal) builder.AddUiForegroundOff();
            return builder.Build();
        }

        public static void OpenWebsite(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return;
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }

        public static unsafe List<string> GetAddonEntries(string addonName, IGameGui gameGui)
        {
            if (addonName != "ContextMenu") return null;
            var addon = (AtkUnitBase*)gameGui.GetAddonByName(addonName).Address;
            // ContextMenu has eight header values, followed by one label per menu item.
            // Read the displayed values so custom entries retain their actual callback indices.
            const int headerCount = 8;
            if (addon == null || !addon->IsReady || addon->AtkValues == null || addon->AtkValuesCount < headerCount)
                return null;
            if (addon->AtkValues[0].Type != AtkValueType.UInt) return null;
            var count = addon->AtkValues[0].UInt;
            if (count == 0 || count > 32 || count + headerCount > addon->AtkValuesCount)
                return null;

            var entries = new List<string>((int)count);
            for (int i = 0; i < count; ++i)
            {
                var value = addon->AtkValues[headerCount + i];
                if (value.Type is not (AtkValueType.String or AtkValueType.ManagedString or AtkValueType.ConstString)
                    || value.String.Value == null)
                    return null;
                entries.Add(MemoryHelper.ReadSeStringNullTerminated((nint)value.String.Value).TextValue);
            }
            return entries;
        }

        public static int GetLocalizedAddonEntry(string englishLabel, List<string> entries, IDataManager data)
        {
            if (entries == null) return -1;
            var key = (data.Language, englishLabel);
            if (!LocalizedLabels.TryGetValue(key, out var labels))
            {
                // Resolve English text to row IDs, then use the same rows in the active client language.
                // Keep every exact match; no guessed row ID or fixed menu index is used.
                var englishSheet = data.GetExcelSheet<Addon>(ClientLanguage.English);
                var localSheet = data.GetExcelSheet<Addon>();
                labels = englishSheet
                    .Where(row => row.Text.ExtractText() == englishLabel)
                    .Select(row => localSheet.GetRow(row.RowId).Text.ExtractText())
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
                if (labels.Length == 0) return -1;
                LocalizedLabels[key] = labels;
            }
            return entries.FindIndex(entry => labels.Contains(entry, StringComparer.Ordinal));
        }
    }
}
