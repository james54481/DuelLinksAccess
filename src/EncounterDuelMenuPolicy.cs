using System;

namespace DuelLinksAccess
{
    internal static class EncounterDuelMenuPolicy
    {
        internal static bool IsMenu(string screen) => screen == "ScenarioUIDuelAuto";

        internal static bool IsNamedDeck(string name, string label)
            => name == "HomeDeckPanel(Clone)" && !string.IsNullOrWhiteSpace(label)
                && !string.Equals(label.Trim(), "Home Deck Panel", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(label.Trim(), "HomeDeckPanel(Clone)", StringComparison.OrdinalIgnoreCase);

        internal static bool Omit(string screen, string name, string label, bool hasNamedDeck)
        {
            if (!IsMenu(screen)) return false;
            if (name == "DeckIconBg") return hasNamedDeck;
            // Preserve the Neuron control and its native action.
            return false;
        }

        internal static string ButtonKey(string screen, string name, string label = null)
        {
            if (!IsMenu(screen)) return null;
            return name switch
            {
                "BackButton" => "screen_back",
                "DeckIconBg" => "home_deck_edit",
                "NeuronCode(Clone)" when string.IsNullOrWhiteSpace(label)
                    || string.Equals(label.Trim(), "Neuron Code", StringComparison.OrdinalIgnoreCase)
                    => "home_neuron_code",
                _ => null
            };
        }
    }
}
