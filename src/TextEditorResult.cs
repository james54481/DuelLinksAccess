using System;
using System.Text;

namespace DuelLinksAccess
{
    internal static class TextEditorResult
    {
        internal static bool TryRead(string line, out string text)
        {
            text = null;
            if (line == null || !line.StartsWith("OK:", StringComparison.Ordinal)) return false;
            try { text = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(line.Substring(3))); return true; }
            catch (FormatException) { return false; }
            catch (DecoderFallbackException) { return false; }
        }
    }
}
