using Xunit;

namespace DuelLinksAccess.Tests
{
    public sealed class EncounterDuelMenuPolicyTests
    {
        [Theory]
        [InlineData("ScenarioUIDuelAuto", "BackButton", "screen_back")]
        [InlineData("ScenarioUIDuelAuto", "DeckIconBg", "home_deck_edit")]
        [InlineData("Single", "BackButton", null)]
        [InlineData("ScenarioUIDuelAuto", "DuelButton", null)]
        public void OverridesAreScoped(string screen, string name, string expected)
            => Assert.Equal(expected, EncounterDuelMenuPolicy.ButtonKey(screen, name));

        [Theory]
        [InlineData("ScenarioUIDuelAuto", "DeckIconBg", "Deck Icon Bg", true, true)]
        [InlineData("ScenarioUIDuelAuto", "DeckIconBg", "Deck Icon Bg", false, false)]
        [InlineData("Home", "DeckIconBg", "Deck Icon Bg", true, false)]
        [InlineData("ScenarioUIDuelAuto", "NeuronCode(Clone)", "Neuron Code", false, false)]
        [InlineData("ScenarioUIDuelAuto", "NeuronCode(Clone)", "Neuron 代碼", false, false)]
        [InlineData("Single", "NeuronCode(Clone)", "Neuron Code", false, false)]
        [InlineData("ScenarioUIDuelAuto", "HomeDeckPanel(Clone)", "遊我牌組", true, false)]
        public void OmitsOnlyVerifiedDuplicate(string screen, string name, string label,
            bool named, bool expected) => Assert.Equal(expected, EncounterDuelMenuPolicy.Omit(screen, name, label, named));

        [Theory]
        [InlineData("ScenarioUIDuelAuto", "Neuron Code", "home_neuron_code")]
        [InlineData("ScenarioUIDuelAuto", "Neuron 代碼", null)]
        [InlineData("Single", "Neuron Code", null)]
        public void NeuronRelabelsOnlyTheEncounterFallback(string screen, string label, string expected)
            => Assert.Equal(expected, EncounterDuelMenuPolicy.ButtonKey(screen, "NeuronCode(Clone)", label));

        [Theory]
        [InlineData("遊我牌組", true)]
        [InlineData("Home Deck Panel", false)]
        [InlineData("", false)]
        public void DedupRequiresNamedDeck(string label, bool expected)
            => Assert.Equal(expected, EncounterDuelMenuPolicy.IsNamedDeck("HomeDeckPanel(Clone)", label));
    }
}
